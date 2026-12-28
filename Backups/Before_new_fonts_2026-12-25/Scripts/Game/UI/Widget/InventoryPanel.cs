using System.Collections.Generic;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Inventory (train rail button 1): the train's cargo hold with its weight / overload bar on the left,
    /// the station Universal Storage and the trackside salvage pickup on the right.
    /// </summary>
    public sealed class InventoryPanel : WidgetPanel
    {
        public override WidgetPanelId Id => WidgetPanelId.Inventory;
        public override string Title => "Inventory";

        protected override void Refresh(GameContext ctx, TrainState train)
        {
            RefreshCargoHold(ctx, train);
            RefreshStorage(ctx, train);
        }

        private void RefreshCargoHold(GameContext ctx, TrainState train)
        {
            if (left == null) return;
            TrainStats stats = ctx.Fleet.GetStats(train);
            float normalCap = Mathf.Max(0f, stats.CargoCapacity);
            float ratio = ctx.Balance != null ? ctx.Balance.overloadBufferRatio : 0.10f;
            float maxOverload = InventoryManager.GetMaxOverloadWeight(normalCap, ratio);
            float delivW = ctx.Inventory.GetTrainDeliveriesWeight(train);
            float matW = ctx.Inventory.GetTrainMaterialsWeight(train);
            float totalW = delivW + matW;
            bool overloaded = totalW > normalCap + 1e-3f;

            left.SetHeader($"{train.name} — Cargo Hold");

            string dock;
            if (train.docked)
            {
                StationDef st = ctx.Fleet.GetCurrentStation(train);
                dock = $"Docked at {UiFormat.Short(st != null ? st.DisplayName : "station")} — transfers open.";
            }
            else
            {
                dock = train.storeMaterialsNextStop
                    ? "In transit — materials unload at the next stop."
                    : "In transit — transfers open at stations.";
            }
            left.SetInfo(overloaded
                ? $"{dock}\nOVERLOADED {totalW:0.#} / {normalCap:0} (max {maxOverload:0.#})"
                : $"{dock}\nWeight {totalW:0.#} / {normalCap:0} • deliveries {delivW:0.#} • materials {matW:0.#}");

            // Bar: deliveries, materials, overload — normal capacity ends at the marker.
            left.ShowBar(true);
            if (left.Bar != null)
            {
                float denom = Mathf.Max(0.1f, maxOverload);
                float normalEnd = normalCap > 0.01f ? Mathf.Clamp01(normalCap / denom) : 0.9f;
                float d = Mathf.Clamp(delivW / denom, 0f, normalEnd);
                float m = Mathf.Clamp(matW / denom, 0f, normalEnd - d);
                // When overloaded, deliveries + materials already reach the marker, so overload starts there.
                float o = overloaded ? Mathf.Max(0f, Mathf.Clamp01(totalW / denom) - normalEnd) : 0f;
                left.Bar.SetSegments(d, m, o);
                left.Bar.SetMarker(0, normalEnd);
                left.Bar.SetText(overloaded ? "Overloaded!" : $"{totalW:0.#} / {normalCap:0}");
            }

            left.BeginRows();
            if (train.cargo != null)
            {
                for (int i = 0; i < train.cargo.Count; i++)
                {
                    ResourceStack s = train.cargo[i];
                    if (s.amount <= 0L) continue;
                    ResourceDef def = ctx.Inventory.GetResourceDef(s.resourceId);
                    bool isMat = def == null || def.Category == ResourceCategory.UpgradeMaterial;
                    float wt = s.amount * (def != null ? def.WeightPerUnit : 1f);
                    string resId = s.resourceId;
                    long amount = s.amount;

                    UiListRow row = left.AddRow()
                        .SetIcon(def != null ? def.Icon : null)
                        .SetText($"{(def != null ? def.DisplayName : resId)} x{amount}",
                            $"{wt:0.#} wt • {(isMat ? "material" : "delivery")}");
                    if (isMat)
                        row.SetButtonA(train.docked ? "Store" : "At stop", () =>
                        {
                            ctx.Fleet.TryStoreCargoItem(train.id, resId, amount, out string msg);
                            Toast(msg);
                            RefreshNow();
                        }, train.docked);
                }
            }
            left.EndRows("Cargo hold is empty.");

            if (train.docked)
                left.SetFooter(0, matW > 0.01f ? "Store all materials" : "No materials aboard", StoreAll, matW > 0.01f, UiButtonStyle.Main);
            else
                left.SetFooter(0, train.storeMaterialsNextStop ? "Queued for next stop ✓" : "Store at next stop", StoreAll,
                    matW > 0.01f || train.storeMaterialsNextStop, UiButtonStyle.Secondary);

            left.SetFooter(1, train.autoStoreMaterialsAtStop ? "Auto-store: ON" : "Auto-store: OFF", () =>
            {
                ctx.Fleet.SetAutoStoreMaterials(train.id, !train.autoStoreMaterialsAtStop);
                Toast(train.autoStoreMaterialsAtStop
                    ? "Auto-store ON: materials unload to Universal Storage at every stop."
                    : "Auto-store OFF: materials stay on the train until you store them.");
                RefreshNow();
            }, true, train.autoStoreMaterialsAtStop ? UiButtonStyle.Primary : UiButtonStyle.Secondary);
            left.HideFootersFrom(2);

            void StoreAll()
            {
                ctx.Fleet.TryStoreAllMaterialsOrQueue(train.id, out string msg);
                Toast(msg);
                RefreshNow();
            }
        }

        private void RefreshStorage(GameContext ctx, TrainState train)
        {
            if (right == null) return;
            right.SetHeader("Universal Storage");
            right.ShowBar(false);

            ActiveGroundPickup pickup = ctx.Encounters != null ? ctx.Encounters.CurrentPickup : default;
            right.SetInfo(pickup.IsActive
                ? $"Trackside: {pickup.Amount}x {pickup.Resource.DisplayName} — {pickup.RemainingSeconds:0}s left!"
                : "Shared by every station. Load items onto a docked train.");

            right.BeginRows();
            IReadOnlyList<ResourceStack> stacks = ctx.Inventory.UniversalStacks;
            for (int i = 0; i < stacks.Count; i++)
            {
                ResourceStack s = stacks[i];
                if (s.amount <= 0L) continue;
                ResourceDef def = ctx.Inventory.GetResourceDef(s.resourceId);
                string resId = s.resourceId;
                right.AddRow()
                    .SetIcon(def != null ? def.Icon : null)
                    .SetText($"{(def != null ? def.DisplayName : resId)} x{s.amount}",
                        $"{(def != null ? def.WeightPerUnit : 1f):0.#} wt each")
                    .SetButtonA(train.docked ? "Load 1" : "Dock first", () =>
                    {
                        ctx.Fleet.TryWithdrawCargoItem(train.id, resId, 1L, out string msg);
                        Toast(msg);
                        RefreshNow();
                    }, train.docked, UiButtonStyle.Secondary);
            }
            right.EndRows("Storage is empty. Store materials at a station.");

            right.SetFooter(0, pickup.IsActive ? $"Grab {pickup.Resource.DisplayName}" : "No trackside salvage", () =>
            {
                if (ctx.Encounters != null && !ctx.Encounters.TryCollectGroundPickup(train.id, out string msg))
                    Toast(msg);
                RefreshNow();
            }, pickup.IsActive, UiButtonStyle.Main);
            right.HideFootersFrom(1);
        }
    }
}
