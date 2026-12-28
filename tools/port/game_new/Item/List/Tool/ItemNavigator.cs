#nullable enable
using Mvk.Engine.Item;
using Mvk.Engine.Navigator;
using Mvk.Engine.Realms;

namespace Mvk.Game.Item.List.Tool
{
    /// <summary>
    /// [ПОВЕДЕНИЕ] Навигатор (перенос ItemNavigator Mvk2 после dfbd814): пока он в руке, справа сверху видна
    /// миникарта. Метаданные предмета — израсходованные минуты заряда (NavigatorManager.MaxPower); разряженный
    /// навигатор берёт батарейку из инвентаря, каждая замена изнашивает его на единицу.
    /// </summary>
    public sealed class ItemNavigator : ItemBase
    {
        public override void SetToolTipLang(string toolTip)
        {
            base.SetToolTipLang(toolTip);
            _toolTip = _toolTip + ChatStyle.Br + L.T("Power") + " {0} / " + NavigatorManager.MaxPower;
        }

        public override string GetToolTip(ItemStack stack)
            => string.Format(_toolTip, NavigatorManager.MaxPower - stack.Met);
    }
}
