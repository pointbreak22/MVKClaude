using System;
using Mvk.Engine.Gui.Controls;
using Mvk.Engine.Realms;
using Mvk.Engine.Renderer.Font;
using Mvk.Engine.Renderer.Mesh;
using Mvk.Engine.Util;

namespace Mvk.Engine.Gui.Screens
{
    /// <summary>
    /// [ПОВЕДЕНИЕ] Экран «Вы погибли» (из оригинала Vge d35bc91): красное затемнение, заголовок, причина смерти,
    /// кнопки «Возродиться» и «Выход из игры». Заголовок оригинала рисуется шрифтом с масштабом 4, у порта
    /// масштаба шрифта нет — заголовок крупным шрифтом окна.
    /// </summary>
    public class ScreenYouDied : ScreenBase
    {
        protected readonly Label _title;
        protected readonly Label _label;
        protected readonly ButtonWide _buttonRespawn;
        protected readonly ButtonWide _buttonExit;
        /// <summary>
        /// Сетка фона затемнения
        /// </summary>
        protected readonly MeshGuiColor _meshBgDarken;

        public ScreenYouDied(WindowMain window, string text) : base(window)
        {
            FontBase font = window.Render.FontMain;
            _meshBgDarken = new MeshGuiColor(gl);
            _title = new Label(window, font, 512, 40, ChatStyle.Bolb + L.T("YouDied") + ChatStyle.Reset);
            _title.SetTextAlight(EnumAlight.Center, EnumAlightVert.Middle);
            _label = new Label(window, font, 512, 32, ChatStyle.White + text + ChatStyle.Reset);
            _label.SetTextAlight(EnumAlight.Center, EnumAlightVert.Middle);
            _label.ColorChat();
            _buttonRespawn = new ButtonWide(window, font, 340, L.T("Respawn"));
            _buttonRespawn.Click += _ButtonRespawn_Click;
            _buttonExit = new ButtonWide(window, font, 340, L.T("ExitGame"));
            _buttonExit.Click += _ButtonExit_Click;
        }

        private void _ButtonRespawn_Click(object sender, EventArgs e)
        {
            if (window.Game != null)
            {
                window.Game.Player.Respawn();
                window.ScreenClose();
            }
        }

        private void _ButtonExit_Click(object sender, EventArgs e) => window.GameStoping();

        protected override void _OnInitialize()
        {
            base._OnInitialize();
            _AddControls(_title);
            _AddControls(_label);
            _AddControls(_buttonRespawn);
            _AddControls(_buttonExit);
        }

        protected override void _OnResized()
        {
            int w = Width / 2;
            int h = Height / 2;
            _title.SetPosition(w - _title.Width / 2, h - 120);
            _label.SetPosition(w - _label.Width / 2, h - 56);
            _buttonRespawn.SetPosition(w - _buttonRespawn.Width / 2, h + 16);
            _buttonExit.SetPosition(w - _buttonExit.Width / 2, h + 72);
            _isRenderAdd = true;
        }

        protected override void _RenderingAdd()
        {
            _isRenderAdd = false;
            _meshBgDarken.Reload(RenderFigure.RectangleSolid(0, 0, window.View.Width, window.View.Height,
                .4f, .1f, .1f, .5f));
        }

        protected override void _DrawAdd()
        {
            window.Render.FontMain.BindTexture();
            _meshBgDarken.Draw();
        }

        public override void Dispose()
        {
            base.Dispose();
            _meshBgDarken?.Dispose();
        }
    }
}
