#nullable disable
using Mvk.Engine.Gui.Screens;

namespace Mvk.Game.Client.Gui.Screens
{
    /// <summary>
    /// [ПОВЕДЕНИЕ] Экран «Вы погибли» для Малювек (из оригинала Vge d35bc91): крупный шрифт
    /// </summary>
    public class ScreenYouDiedMvk : ScreenYouDied
    {
        public ScreenYouDiedMvk(WindowMvk window, string text) : base(window, text)
        {
            _title.SetFont(window.GetRender().FontLarge);
            _buttonRespawn.SetFont(window.GetRender().FontLarge);
            _buttonExit.SetFont(window.GetRender().FontLarge);
        }
    }
}
