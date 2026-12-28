// Перенос из Mvk2 (original/src/Mvk2/Gui) без изменения логики; код оригинала без аннотаций nullable
#nullable disable
using Mvk.Game.Entity.Inventory;
using Mvk.Game.Client.Renderer;
using Mvk.Engine.Games;
using Mvk.Engine.Gui.Huds;
using Mvk.Engine.Item;
using Mvk.Engine.Renderer;
using Mvk.Engine.Renderer.Mesh;
using Mvk.Core.Util;
using Mvk.Engine.Util;

namespace Mvk.Game.Client.Gui
{
    /// <summary>
    /// Индикация для Малювек 
    /// </summary> 
    public class HudMvk : HudDebug // HudBase HubDebug
    {
        private readonly RenderMvk _renderMvk;
        /// <summary>
        /// Инвентарь игрока малювек 2
        /// </summary>
        private readonly InventoryPlayerMvk _inventoryPlayer;

        /// <summary>
        /// Сетка фона инвентаря
        /// </summary>
        private readonly MeshGuiColor _meshInventoryBg;
        /// <summary>
        /// Сетка выбранного слота
        /// </summary>
        private readonly MeshGuiColor _meshInventorySelect;
        /// <summary>
        /// Рендер слотов
        /// </summary>
        private readonly RenderSlots _renderSlots;
        /// <summary>
        /// [ПОВЕДЕНИЕ] Откат оружия над слотами
        /// </summary>
        private readonly HudGunCooldown _gunCooldown;
        /// <summary>
        /// [ПОВЕДЕНИЕ] Полоски здоровья и выносливости
        /// </summary>
        private readonly HudVitals _vitals;
        /// <summary>
        /// [ПОВЕДЕНИЕ] Миникарта навигатора
        /// </summary>
        private readonly HudMinimap _minimap;
        /// <summary>
        /// Список буфера для построения сеток
        /// </summary>
        private readonly ListFlout _listBuffer = new ListFlout();


        /// <summary>
        /// Колличество корманов 
        /// </summary>
        private byte _limitPocket;

        public HudMvk(GameBase game, RenderMvk renderMvk) : base(game)
        {
            _renderMvk = renderMvk;
            _meshInventoryBg = new MeshGuiColor(renderMvk);
            _meshInventorySelect = new MeshGuiColor(renderMvk);
            _renderSlots = new RenderSlots(renderMvk);

            //_font = _renderMvk.FontMain;
            _limitPocket = InventoryPlayerMvk.PocketCount;

            _inventoryPlayer = _game.Player.Inventory as InventoryPlayerMvk;
            _gunCooldown = new HudGunCooldown(_game, _inventoryPlayer, new MeshGuiColor(renderMvk));
            _vitals = new HudVitals(_game, new MeshGuiColor(renderMvk));
            _minimap = new HudMinimap(_game, renderMvk);

            // Изменён лимит карманов
            _inventoryPlayer.LimitPocketChanged += (sender, e) => _RenderInventoryBg();
            // Слота задан
            _inventoryPlayer.SlotSetted += (sender, e) => _RenderInventory();
            // Изменён предмет внешности
            _inventoryPlayer.OutsideChanged += (sender, e) => _RenderInventory();
        }

        /// <summary>
        /// Изменён размер окна
        /// </summary>
        public override void OnResized(int width, int height)
        {
            base.OnResized(width, height);
            _RenderInventoryBg();
            _RenderInventory();
        }

        #region Render

        /// <summary>
        /// Рендер фона инвенторя
        /// </summary>
        protected virtual void _RenderInventoryBg()
        {
            _limitPocket = _inventoryPlayer.LimitPocket;
            int wc = _game.View.Width / 2;
            int w = 222 * _game.View.Si;
            int h = 50 * _game.View.Si;
            int x = wc - w;
            int y = _game.View.Height - h - 8 * _game.View.Si;

            _listBuffer.Clear();

            // Элементы правой руки
            _listBuffer.AddRange(RenderFigure.Rectangle(x, y, wc + w, y + h,
                0, 0, .8671875f, .09765625f));

            // Блокировка слотов
            for (int i = _limitPocket; i < InventoryPlayerMvk.PocketCount; i++)
            {
                // 36 * 50
                int x2 = x + (i * 36 + 6) * _game.View.Si;
                _listBuffer.AddRange(RenderFigure.Rectangle(x2, y, x2 + 36 * _game.View.Si, y + h,
                    .25f, .125f, .3203125f, .22265625f));
            }

            // Левая рука 48 * 50
            _listBuffer.AddRange(RenderFigure.Rectangle(x - 56 * _game.View.Si, y, x - 8 * _game.View.Si, y + h,
                0, .125f, .09375f, .22265625f));

            // Заполняем сетку фона
            _meshInventoryBg.Reload(_listBuffer.GetBufferAll(), _listBuffer.Count);

            // Сетка выбранного слота правой руки
            x += _game.View.Si;
            _meshInventorySelect.Reload(RenderFigure.Rectangle(x, y, x + 46 * _game.View.Si, y + 47 * _game.View.Si,
                .125f, .125f, .21484375f, .216796875f));
        }

        /// <summary>
        /// Рендер текст и урон инвенторя
        /// </summary>
        protected virtual void _RenderInventory()
        {
            // Перед рендером
            _renderSlots.BeforeRender();

            int x = _game.View.Width / 2 / _game.View.Si - 222;
            int y = _game.View.Height / _game.View.Si - 53;

            // Левая рука
            ItemStack itemStack = _inventoryPlayer.GetCurrentLeftItem();
            _RenderItemStack(itemStack, x - 50, y);

            // Список правой руки
            for (int i = 0; i < _limitPocket; i++)
            {
                itemStack = _inventoryPlayer.GetStackInSlot(i);
                _RenderItemStack(itemStack, x + 6 + i * 36, y);
            }
            // После рендера
            _renderSlots.AfterRender();
        }

        /// <summary>
        /// Рендер одной ячейки слота, текста количества и полоску урона
        /// </summary>
        private void _RenderItemStack(ItemStack itemStack, int x, int y)
        {
            if (itemStack != null)
            {
                _renderSlots.TextRenderCheck(itemStack, x, y);
                _renderSlots.DamageRender(itemStack, x, y);
                _renderSlots.MetRender(itemStack, x, y);
            }
        }

        #endregion

        /// <summary>
        /// Метод для прорисовки кадра
        /// </summary>
        /// <param name="timeIndex">коэффициент времени от прошлого TPS клиента в диапазоне 0 .. 1</param>
        public override void Draw(float timeIndex)
        {
            base.Draw(timeIndex);

            Render.DepthOff();
            // Фон
            _renderMvk.ShaderBindGuiColor();
            _renderMvk.BindTextureHud();
            _meshInventoryBg.Draw();
            // [ПОВЕДЕНИЕ] Полоски здоровья и выносливости над слотами (выживание)
            if (_vitals.Build(_game.DeltaTimeFrame))
            {
                _renderMvk.FontMain.BindTexture();
                _vitals.Draw();
                _renderMvk.BindTextureHud();
            }

            // Заносим в шейдор
            Render.ShsEntity.BindUniformBeginGui();
            // Всё 2d закончено, рисуем 3д элементы в Gui
            Render.DepthOn();

            // Предметы
            int size = 36 * _game.View.Si;
            int x = _game.View.Width / 2 - 222 * _game.View.Si + 24 * _game.View.Si;
            int y = _game.View.Height - 58 * _game.View.Si + 23 * _game.View.Si;
            ItemStack itemStack;
            // Перечень правой руки
            for (int i = 0; i < _limitPocket; i++)
            {
                // Прорисовка предмета в стаке если есть
                itemStack = _inventoryPlayer.GetStackInSlot(i);
                if (itemStack != null)
                {
                    Host.WorldRender.Entities.GetItemGuiRender(itemStack.Item.IndexItem).MeshDraw(x + i * size, y);
                }
            }
            // Левая рука
            itemStack = _inventoryPlayer.GetCurrentLeftItem();
            if (itemStack != null)
            {
                Host.WorldRender.Entities.GetItemGuiRender(itemStack.Item.IndexItem).MeshDraw(x - 56 * _game.View.Si, y);
            }

            Render.DepthOff();

            _renderSlots.Draw(0, 0);

            // [ПОВЕДЕНИЕ] Откат оружия: тёмный сектор над значком
            if (_gunCooldown.Build(timeIndex, x, y, size, x - 56 * _game.View.Si, 16 * _game.View.Si, _limitPocket))
            {
                _renderMvk.ShaderBindGuiColor();
                _renderMvk.FontMain.BindTexture();
                _gunCooldown.Draw();
                _renderMvk.BindTextureHud();
            }

            // Выбранный
            int index = _game.Player.Inventory.GetCurrentIndex();
            _renderMvk.ShaderBindGuiColor(index * size, 0);
            _renderMvk.BindTextureHud();
            _meshInventorySelect.Draw();
            // [ПОВЕДЕНИЕ] Две руки: при зажатом Shift или кнопке левой руки колесо листает левую руку: подсвечены слот
            // левой руки и слот кармана, откуда она взяла предмет
            if ((_game.Key.KeyShift || _game.Player.IsLeftHandDown()) && _game.Player.IsTwoHands())
            {
                _renderMvk.ShaderBindGuiColor(-57 * _game.View.Si, 0);
                _meshInventorySelect.Draw();
                int leftSlot = _game.Player.LeftScrollSlot;
                if (leftSlot >= 0 && leftSlot < _limitPocket && leftSlot != index)
                {
                    _renderMvk.ShaderBindGuiColor(leftSlot * size, 0);
                    _meshInventorySelect.Draw();
                }
            }
            _renderMvk.ShaderBindGuiColor(0, 0);
            // [ПОВЕДЕНИЕ] Миникарта, пока навигатор в руке
            if (_minimap.Update())
            {
                Render.DepthOff();
                _minimap.Draw();
                _renderMvk.BindTextureHud();
            }
            Render.DepthOn();
        }

        public override void Dispose()
        {
            base.Dispose();
            _meshInventoryBg?.Dispose();
            _meshInventorySelect?.Dispose();
            _gunCooldown?.Dispose();
            _vitals?.Dispose();
            _minimap?.Dispose();
            _renderSlots.Dispose();
        }
    }
}
