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
        /// [ПОВЕДЕНИЕ] Атрибуты игрока (сила, ловкость, интеллект, харизма) столбиком под персонажем, мелким
        /// шрифтом (у оригинала с 86b97442 там же четыре полоски с уровнями)
        /// </summary>
        private readonly Label[] _labelAttributes = new Label[AttributesBase.Count];
        /// <summary>
        /// Версия атрибутов, по которой собран текст
        /// </summary>
        private int _attributesVersion = -1;

        public ScreenInventory(WindowMvk window) : base(window, 262)
        {
            _biasY = 27;
            for (int i = 0; i < _labelAttributes.Length; i++)
            {
                _labelAttributes[i] = new Label(window, window.GetRender().FontSmall, 136, 8, "");
                _labelAttributes[i].SetTextAlight(EnumAlight.Left, EnumAlightVert.Middle);
            }
            _windowMvk.Game.TrancivePacket(new PacketC0EClickWindow((byte)EnumActionClickWindow.OpenInventory));
        }

        protected override void _OnInitialize()
        {
            base._OnInitialize();
            for (int i = 0; i < _labelAttributes.Length; i++) _AddControls(_labelAttributes[i]);
        }

        protected override void _OnResized()
        {
            base._OnResized();
            for (int i = 0; i < _labelAttributes.Length; i++)
            {
                _labelAttributes[i].SetPosition(PosX + 51, PosY + _biasY + 147 + i * 8);
            }
        }

        public override void Draw(float timeIndex)
        {
            AttributesBase attributes = _player.Attributes;
            if (_attributesVersion != attributes.Version)
            {
                _attributesVersion = attributes.Version;
                for (int i = 0; i < _labelAttributes.Length; i++)
                {
                    _labelAttributes[i].SetText(attributes.ToText((EnumAttribute)i));
                }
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
