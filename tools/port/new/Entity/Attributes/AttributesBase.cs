#nullable enable
using System.Runtime.CompilerServices;
using Mvk.Engine.Entity.Player;
using Mvk.Core.Nbt;
using Mvk.Engine.Network.Packets.Server;
using Mvk.Engine.Realms;

namespace Mvk.Engine.Entity.Attributes
{
    /// <summary>
    /// [ПОВЕДЕНИЕ] Атрибуты игрока: сила, ловкость, интеллект (перенос AttributesBase Vge после dfbd814).
    /// Опыт копит сервер, клиент получает его пакетом S0A. В отличие от оригинала атрибуты только усиливают:
    /// на уровне 0 все коэффициенты равны 1 (как было в игре), к уровню 100 растут шагами по 10 уровней.
    /// В оригинале новичок ломал блоки в 1,5 раза дольше, а урон силы падал с уровнем (см. known-issues).
    /// </summary>
    public sealed class AttributesBase
    {
        /// <summary>
        /// Число атрибутов
        /// </summary>
        public const int Count = 3;

        /// <summary>
        /// Сила, ловкость, интеллект
        /// </summary>
        private readonly AttributeProgress[] _attributes = new AttributeProgress[]
        {
            new AttributeProgress(2.5f),
            new AttributeProgress(1.5f),
            new AttributeProgress(1f)
        };

        /// <summary>
        /// Ключи перевода: название, сообщение игроку, сообщение всем
        /// </summary>
        private static readonly string[] _local = new string[] { "Strength{0}", "Agility{0}", "Intelligence{0}" };
        private static readonly string[] _localLevel = new string[]
            { "StrengthIncreased{0}", "AgilityIncreased{0}", "IntelligenceIncreased{0}" };
        private static readonly string[] _localStage = new string[]
            { "Player{0}StrengthIncreased{1}", "Player{0}AgilityIncreased{1}", "Player{0}IntelligenceIncreased{1}" };

        /// <summary>
        /// Изменился опыт любого атрибута (на клиенте: пришёл пакет)
        /// </summary>
        public int Version { get; private set; }

        /// <summary>
        /// Атрибут по индексу (EnumAttribute)
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public AttributeProgress Get(EnumAttribute attribute) => _attributes[(int)attribute];

        #region Усиления

        /// <summary>
        /// Множитель прочности блока при добыче: 1 на уровне 0, 0,5 на уровне 100
        /// </summary>
        public float GetStrengthDig() => 1f - _attributes[0].Step * .05f;

        /// <summary>
        /// Множитель урона в ближнем бою: 1 на уровне 0, 1,3 на уровне 100
        /// </summary>
        public float GetStrengthDamage() => 1f + _attributes[0].Step * .03f;

        /// <summary>
        /// Множитель паузы между действиями руки: 1 на уровне 0, 0,6 на уровне 100
        /// </summary>
        public float GetAgilityPause() => 1f - _attributes[1].Step * .04f;

        /// <summary>
        /// Множитель скорости движения вперёд: 1 на уровне 0, 1,1 на уровне 100
        /// </summary>
        public float GetAgilityForward() => 1f + _attributes[1].Step * .01f;

        /// <summary>
        /// Множитель времени работы заряда навигатора: 1 на уровне 0, 2 на уровне 100
        /// </summary>
        public float GetIntelligenceCharge() => 1f + _attributes[2].Step * .1f;

        #endregion

        #region Опыт

        /// <summary>
        /// Добавить опыт атрибуту (только сервер). В творческом режиме опыт не копится
        /// </summary>
        public void Add(PlayerServer player, EnumAttribute attribute, int points = 1)
        {
            if (player.CreativeMode || player.IsSpectator() || points <= 0) return;
            int index = (int)attribute;
            AttributeProgress progress = _attributes[index];
            int total = progress.Total;
            ResultAtProgress result = progress.Add(points);
            if (progress.Total == total) return;
            Version++;
            if (result == ResultAtProgress.Stage)
            {
                player.GetWorldServer().Tracker.SendToAllMessage(
                    L.T(_localStage[index], player.GetName(), progress.LevelInt));
            }
            else if (result == ResultAtProgress.Level)
            {
                player.SendMessage(L.T(_localLevel[index], progress.LevelInt));
            }
            player.SendPacket(new PacketS0APlayerAttributes(index, progress.Total));
        }

        /// <summary>
        /// Пакет со всеми атрибутами для входа в игру
        /// </summary>
        public PacketS0APlayerAttributes ToPacket()
        {
            int[] totals = new int[Count];
            for (int i = 0; i < Count; i++) totals[i] = _attributes[i].Total;
            return new PacketS0APlayerAttributes(totals);
        }

        /// <summary>
        /// Получили пакет с сервера
        /// </summary>
        public void ReceivedPacket(PacketS0APlayerAttributes packet)
        {
            if (packet.Index < 0)
            {
                for (int i = 0; i < Count && i < packet.Totals.Length; i++) _attributes[i].SetTotal(packet.Totals[i]);
            }
            else if (packet.Index < Count && packet.Totals.Length > 0)
            {
                _attributes[packet.Index].SetTotal(packet.Totals[0]);
            }
            Version++;
        }

        /// <summary>
        /// Строка атрибута для окна инвентаря: «Сила 12%  250/1000»
        /// </summary>
        public string ToText(EnumAttribute attribute)
        {
            AttributeProgress progress = _attributes[(int)attribute];
            string s = L.T(_local[(int)attribute], progress.LevelInt);
            progress.LevelPoints(out int done, out int need);
            return need > 0 ? s + "  " + done + "/" + need : s;
        }

        /// <summary>
        /// Короткая строка всех атрибутов для заголовка окна инвентаря: «Сила 3%  Ловкость 12%  Интеллект 0%»
        /// </summary>
        public string ToShortText()
            => L.T(_local[0], _attributes[0].LevelInt) + "   " + L.T(_local[1], _attributes[1].LevelInt)
                + "   " + L.T(_local[2], _attributes[2].LevelInt);

        /// <summary>
        /// Подсказка со всеми атрибутами
        /// </summary>
        public string GetToolTip()
            => ToText(EnumAttribute.Strength) + ChatStyle.Br + ToText(EnumAttribute.Agility) + ChatStyle.Br
                + ToText(EnumAttribute.Intelligence);

        #endregion

        #region NBT

        public void WriteToNBT(TagCompound nbt)
        {
            TagCompound tag = new TagCompound();
            tag.SetInt("Strength", _attributes[0].Total);
            tag.SetInt("Agility", _attributes[1].Total);
            tag.SetInt("Intelligence", _attributes[2].Total);
            nbt.SetTag("Attributes", tag);
        }

        public void ReadFromNBT(TagCompound nbt)
        {
            TagCompound tag = nbt.GetCompoundTag("Attributes");
            _attributes[0].SetTotal(tag.GetInt("Strength"));
            _attributes[1].SetTotal(tag.GetInt("Agility"));
            _attributes[2].SetTotal(tag.GetInt("Intelligence"));
            Version++;
        }

        #endregion
    }

    /// <summary>
    /// Атрибут игрока
    /// </summary>
    public enum EnumAttribute
    {
        /// <summary>
        /// Сила: удары и добыча
        /// </summary>
        Strength = 0,
        /// <summary>
        /// Ловкость: бег, прыжки, плавание
        /// </summary>
        Agility = 1,
        /// <summary>
        /// Интеллект: навигатор и его заряд
        /// </summary>
        Intelligence = 2
    }
}
