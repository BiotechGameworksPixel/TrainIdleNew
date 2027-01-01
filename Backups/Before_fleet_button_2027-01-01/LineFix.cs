using System;
using TrainIdle.Data;

namespace TrainIdle.Game.UI
{
    /// <summary>The button that helps with a line's most urgent problem. The Fleet manager and the list in the Profile share it.</summary>
    public static class LineFix
    {
        /// <summary>False when there is nothing the player can do about the flags.</summary>
        public static bool TryGet(WidgetHudController hud, GameContext ctx, TrainState line, TrainAttention flags, out string label, out Action fix)
        {
            FleetManager fleet = ctx.Fleet;
            label = null;
            fix = null;
            if ((flags & (TrainAttention.RunningHot | TrainAttention.TooSlow)) != 0)
            {
                label = (flags & TrainAttention.RunningHot) != 0 ? "Slow down" : "Speed up";
                fix = () => { fleet.SetSpeedLever(line.id, 0f); fleet.SetBrake(line.id, 0f); };
            }
            else if ((flags & TrainAttention.NoRoute) != 0)
            {
                label = "Route";
                fix = () => { fleet.SelectTrain(line.id); hud?.OpenRoutePlanner(); };
            }
            else if ((flags & (TrainAttention.Overloaded | TrainAttention.HoldClogged)) != 0)
            {
                label = "Hold";
                fix = () =>
                {
                    fleet.SelectTrain(line.id);
                    hud?.GetPanel<InventoryPanel>()?.ShowTab(InventoryTab.Materials);
                    hud?.OpenPanel(WidgetPanelId.Inventory);
                };
            }
            else if ((flags & TrainAttention.FreeWagonSlot) != 0)
            {
                label = "Wagon";
                fix = () => { fleet.SelectTrain(line.id); hud?.OpenShop(ShopPanel.TabForFreeSlot(fleet, line)); };
            }
            else if ((flags & TrainAttention.LineTooLong) != 0)
            {
                label = "Route";
                fix = () => { fleet.SelectTrain(line.id); hud?.OpenRoutePlanner(); };
            }
            return fix != null;
        }
    }
}
