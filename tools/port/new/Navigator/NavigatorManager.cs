#nullable enable
using Mvk.Core.Nbt;
using Mvk.Engine.Entity.Attributes;
using Mvk.Engine.Entity.Inventory;
using Mvk.Engine.Entity.Player;
using Mvk.Engine.Item;
using Mvk.Engine.Network.Packets.Server;

namespace Mvk.Engine.Navigator
{
    /// <summary>
    /// [ПОВЕДЕНИЕ] Навигатор игрока (перенос NavigatorManager Vge после dfbd814): точки на карте, заряд предмета
    /// навигатора в руке. Свой у каждого игрока и на сервере, и на клиенте; точки хранит и сохраняет сервер.
    /// Заряд — метаданные предмета: сколько минут работы израсходовано (0..MaxPower). Отличия от оригинала:
    /// разряженный навигатор сам берёт батарейку из инвентаря (в оригинале батарейку клали на навигатор),
    /// интеллект продлевает минуту работы, места смерти и возрождения сервер отмечает сам.
    /// </summary>
    public sealed class NavigatorManager
    {
        /// <summary>
        /// Заряд в минутах работы
        /// </summary>
        public const int MaxPower = 60;
        /// <summary>
        /// Число точек
        /// </summary>
        public const int PointMax = 8;
        /// <summary>
        /// Тактов в минуте работы навигатора
        /// </summary>
        private const int _ticksMinute = 1200;
        /// <summary>
        /// Опыт интеллекта за минуту работы и за батарейку
        /// </summary>
        private const int _intelligenceMinute = 10, _intelligenceBattery = 40;

        /// <summary>
        /// Имеется ли навигатор в руке
        /// </summary>
        public bool IsNavigatorInHand { get; private set; }
        /// <summary>
        /// Заряд навигатора в руке кончился
        /// </summary>
        public bool NoPower { get; private set; }
        /// <summary>
        /// Нет сигнала (клиент, глубоко под землёй)
        /// </summary>
        public bool NoConnect { get; private set; } = true;
        /// <summary>
        /// Оставшийся заряд навигатора в руке, минут
        /// </summary>
        public int Power { get; private set; }
        /// <summary>
        /// Все точки, номер точки = номер вида
        /// </summary>
        public readonly NavigatorPoint[] Points = new NavigatorPoint[PointMax];
        /// <summary>
        /// Точки менялись (клиент: пришёл пакет)
        /// </summary>
        public int Version { get; private set; }

        private readonly InventoryBase _inventory;
        /// <summary>
        /// Номера предметов навигатора и батарейки
        /// </summary>
        private readonly int _indexNavigator, _indexBattery;
        /// <summary>
        /// Такты работы текущей минуты (сервер)
        /// </summary>
        private int _ticks;

        public NavigatorManager(InventoryBase inventory, int indexNavigator, int indexBattery)
        {
            _inventory = inventory;
            _indexNavigator = indexNavigator;
            _indexBattery = indexBattery;
            for (int i = 0; i < PointMax; i++) Points[i] = new NavigatorPoint(i);
        }

        /// <summary>
        /// Перепроверить навигатор в руках: правая рука важнее, иначе тот, где заряда больше
        /// </summary>
        public void CheckNavigator()
        {
            ItemStack? stack = _Hand();
            IsNavigatorInHand = stack != null;
            Power = stack != null ? MaxPower - stack.Met : 0;
            NoPower = Power <= 0;
        }

        /// <summary>
        /// Задать связь, для клиента
        /// </summary>
        public void SetNoConnect(bool noConnect) => NoConnect = noConnect;

        /// <summary>
        /// Навигатор в руке с зарядом, null — нет
        /// </summary>
        private ItemStack? _Hand()
        {
            ItemStack? right = _inventory.GetCurrentRightItem();
            ItemStack? left = _inventory.GetCurrentLeftItem();
            if (right != null && right.Item.IndexItem != _indexNavigator) right = null;
            if (left != null && left.Item.IndexItem != _indexNavigator) left = null;
            if (right == null) return left;
            if (left == null) return right;
            return left.Met < right.Met ? left : right;
        }

        #region Server

        /// <summary>
        /// Такт сервера: расход заряда навигатора в руке и замена батарейки
        /// </summary>
        public void UpdateServer(PlayerServer player)
        {
            CheckNavigator();
            if (!IsNavigatorInHand || player.CreativeMode || player.IsSpectator()) return;
            if (NoPower)
            {
                _Recharge(player);
                return;
            }
            if (++_ticks < (int)(_ticksMinute * player.Attributes.GetIntelligenceCharge())) return;
            _ticks = 0;
            ItemStack? stack = _Hand();
            if (stack == null) return;
            stack.SetMet((byte)(stack.Met + 1));
            _SetSlot(stack);
            player.Attributes.Add(player, EnumAttribute.Intelligence, _intelligenceMinute);
            CheckNavigator();
        }

        /// <summary>
        /// Разряженный навигатор берёт батарейку из инвентаря; каждая замена изнашивает навигатор
        /// </summary>
        private void _Recharge(PlayerServer player)
        {
            ItemStack? navigator = _Hand();
            if (navigator == null) return;
            ItemStack[] all = _inventory.GetAll();
            for (int i = 0; i < all.Length; i++)
            {
                ItemStack battery = all[i];
                if (battery == null || battery.Item.IndexItem != _indexBattery || battery.Amount == 0) continue;
                battery.ReduceAmount(1);
                _inventory.SetInventorySlotContents(i, battery.Amount == 0 ? null! : battery);
                navigator.SetMet(0);
                if (navigator.Item.MaxDamage > 0 && navigator.Wear(1))
                {
                    // Навигатор износился
                    _SetSlot(navigator, true);
                }
                else
                {
                    _SetSlot(navigator);
                }
                player.Attributes.Add(player, EnumAttribute.Intelligence, _intelligenceBattery);
                _ticks = 0;
                CheckNavigator();
                return;
            }
        }

        /// <summary>
        /// Отправить изменённый стак навигатора клиенту (поиск слота по ссылке)
        /// </summary>
        private void _SetSlot(ItemStack stack, bool remove = false)
        {
            ItemStack[] all = _inventory.GetAll();
            for (int i = 0; i < all.Length; i++)
            {
                if (ReferenceEquals(all[i], stack))
                {
                    _inventory.SetInventorySlotContents(i, remove ? null! : stack);
                    return;
                }
            }
        }

        /// <summary>
        /// Поставить точку (сервер) и сообщить клиенту
        /// </summary>
        public void SetPoint(PlayerServer player, NavigatorType type, int x, int z, string name = "")
        {
            Points[(int)type].SetPoint(x, z, name);
            player.SendPacket(new PacketS2CNavigatorManager(Points[(int)type]));
        }

        /// <summary>
        /// Убрать точку (сервер) и сообщить клиенту
        /// </summary>
        public void RemovePoint(PlayerServer player, int index)
        {
            if (index < 0 || index >= PointMax) return;
            Points[index].Remove();
            player.SendPacket(new PacketS2CNavigatorManager((byte)index));
        }

        /// <summary>
        /// Пакет со всеми точками для входа в игру
        /// </summary>
        public PacketS2CNavigatorManager ToPacket() => new PacketS2CNavigatorManager(Points);

        #endregion

        /// <summary>
        /// Получили пакет с сервера
        /// </summary>
        public void ReceivedPacket(PacketS2CNavigatorManager packet)
        {
            if (packet.Action == PacketS2CNavigatorManager.EnumAction.Remove)
            {
                if (packet.Index < PointMax) Points[packet.Index].Remove();
            }
            else
            {
                if (packet.Action == PacketS2CNavigatorManager.EnumAction.All)
                {
                    for (int i = 0; i < PointMax; i++) Points[i].Remove();
                }
                foreach (PacketS2CNavigatorManager.Point point in packet.Points)
                {
                    if (point.Index < PointMax) Points[point.Index].SetPoint(point.X, point.Z, point.Name);
                }
            }
            Version++;
        }

        #region NBT

        public void WriteToNBT(TagCompound nbt)
        {
            TagList tagList = new TagList();
            foreach (NavigatorPoint point in Points)
            {
                if (point.IsEmpty) continue;
                TagCompound tagPoint = new TagCompound();
                tagPoint.SetByte("Index", point.TypeIndex);
                tagPoint.SetInt("X", point.X);
                tagPoint.SetInt("Z", point.Z);
                if (point.Name != "") tagPoint.SetString("Name", point.Name);
                tagList.AppendTag(tagPoint);
            }
            nbt.SetTag("Navigators", tagList);
        }

        public void ReadFromNBT(TagCompound nbt)
        {
            foreach (NavigatorPoint point in Points) point.Remove();
            TagList tagList = nbt.GetTagList("Navigators", 10);
            int count = tagList.TagCount();
            for (int i = 0; i < count; i++)
            {
                TagCompound tagPoint = tagList.GetCompoundTagAt(i);
                byte index = tagPoint.GetByte("Index");
                if (index >= PointMax) continue;
                Points[index].SetPoint(tagPoint.GetInt("X"), tagPoint.GetInt("Z"),
                    tagPoint.HasKey("Name") ? tagPoint.GetString("Name") : "");
            }
        }

        #endregion
    }
}
