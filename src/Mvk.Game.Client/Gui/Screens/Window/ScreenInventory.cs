// Перенос из Mvk2 (original/src/Mvk2) без изменения логики; код оригинала без аннотаций nullable
#nullable disable
using Mvk.Game.Client;
using Mvk.Game.Packets;
using System.Runtime.CompilerServices;
using Mvk.Engine.Network.Packets.Client;
using Mvk.Engine.Actions;
using Mvk.Engine.Entity.Attributes;
using Mvk.Engine.Gui.Controls;

namespace Mvk.Game.Client.Gui.Screens
{
    /// <summary>
    /// Окно инвентаря для игры Малювеки 2
    /// </summary>
    public class ScreenInventory : ScreenStorage
    {
        /// <summary>
        /// [ПОВЕДЕНИЕ] Атрибуты игрока (сила, ловкость, интеллект) в заголовке окна
        /// </summary>
        private readonly Label _labelAttributes;
        /// <summary>
        /// Версия атрибутов, по которой собран текст
        /// </summary>
        private int _attributesVersion = -1;

        public ScreenInventory(WindowMvk window) : base(window, 262)
        {
            _biasY = 27;
            _labelAttributes = new Label(window, window.Render.FontMain, 280, 16, "");
            _labelAttributes.SetTextAlight(EnumAlight.Right, EnumAlightVert.Top);
            _windowMvk.Game.TrancivePacket(new PacketC0EClickWindow((byte)EnumActionClickWindow.OpenInventory));
        }

        protected override void _OnInitialize()
        {
            base._OnInitialize();
            _AddControls(_labelAttributes);
        }

        protected override void _OnResized()
        {
            base._OnResized();
            _labelAttributes.SetPosition(PosX + WidthWindow - 28 - 280, PosY + 9);
        }

        public override void Draw(float timeIndex)
        {
            AttributesBase attributes = _player.Attributes;
            if (_attributesVersion != attributes.Version)
            {
                _attributesVersion = attributes.Version;
                _labelAttributes.SetText(attributes.ToShortText());
            }
            base.Draw(timeIndex);
        }


        /// <summary>
        /// Название заголовка
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        protected override string _GetTitle() => L.T("Inventory");

        public override void OnKeyDown(Keys keys)
        {
            base.OnKeyDown(keys);

            if (keys == Keys.E)
            {
                _Close();
            }
        }

        /// <summary>
        /// Запустить текстуру фона
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        protected override void _BindTextureBg() => _windowMvk.GetRender().BindTextureInventory();
    }
}
