using System.Collections.Generic;
using TrainIdle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    public enum InventoryTab { Trains, Materials }

    /// <summary>
    /// Inventory (train rail), in two tabs. Trains and Wagons: every locomotive and wagon the player owns in one list, with
    /// buttons to filter and sort it. Materials: the train's cargo hold with its weight / overload bar on the left, the
    /// station Universal Storage on the right.
    /// </summary>
    public sealed class InventoryPanel : WidgetPanel
    {
        public override WidgetPanelId Id => WidgetPanelId.Inventory;
        public override string Title => "Inventory";

        [Header("Tabs")]
        [SerializeField] private UiButton[] tabButtons = new UiButton[0];
        [SerializeField] private PanelColumn trainsColumn;
        [Tooltip("All, Locomotives, Passenger, Cargo, Special.")]
        [SerializeField] private UiButton[] filterButtons = new UiButton[0];
        [Tooltip("Says what the list is sorted by; a click goes to the next one.")]
        [SerializeField] private UiButton sortButton;
        [Tooltip("Left of it: turns the order around.")]
        [SerializeField] private Button orderButton;
        [SerializeField] private Image orderSign;
        [SerializeField] private Sprite upSign;
        [SerializeField] private Sprite downSign;

        private static readonly string[] TabNames = { "Trains and Wagons", "Materials" };

        private InventoryTab tab = InventoryTab.Trains;
        private StockFilter filter = StockFilter.All;
        private StockSort sort = StockSort.Train;
        private bool descending;
        private bool orderWired;

        public bool HasTabs => trainsColumn != null;
        public InventoryTab Tab => tab;

        public bool HasSortButton => sortButton != null && orderButton != null;
        public UiButton SortButton => sortButton;
        public Button OrderButton => orderButton;
        public StockSort Sort => sort;
        public bool Descending => descending;

        public void ConfigureTabs(UiButton[] tabs, PanelColumn trains, UiButton[] filters)
        {
            tabButtons = tabs; trainsColumn = trains; filterButtons = filters;
        }

        public void ConfigureSort(UiButton sorting, Button order, Image sign, Sprite up, Sprite down)
        {
            sortButton = sorting; orderButton = order; orderSign = sign; upSign = up; downSign = down;
        }

        /// <summary>Train, Tier, Level, Name, and Train again. The arrow stays as it is.</summary>
        public void NextSort()
        {
            sort = (StockSort)(((int)sort + 1) % System.Enum.GetValues(typeof(StockSort)).Length);
            if (IsOpen) RefreshNow();
        }

        public void TurnOrder()
        {
            descending = !descending;
            if (IsOpen) RefreshNow();
        }

        public override string TourTab
        {
            get => HasTabs ? TabNames[(int)tab] : null;
            set { int i = System.Array.IndexOf(TabNames, value); if (i >= 0) ShowTab((InventoryTab)i); }
        }

        /// <summary>Goes to a tab; the window opens on it if it is closed.</summary>
        public void ShowTab(InventoryTab which)
        {
            tab = which;
            if (IsOpen) { RefreshNow(); FitNow(); }
        }

        protected override void Refresh(GameContext ctx, TrainState train)
        {
            if (HasTabs)
            {
                for (int i = 0; i < tabButtons.Length && i < TabNames.Length; i++)
                {
                    InventoryTab t = (InventoryTab)i;
                    Choice(tabButtons[i], TabNames[i], t == tab, () => ShowTab(t));
                }
                bool trains = tab == InventoryTab.Trains;
                Show(trainsColumn, trains);
                Show(left, !trains);
                Show(right, !trains);
                if (trains) { RefreshStock(ctx); return; }
            }
            RefreshCargoHold(ctx, train);
            RefreshStorage(ctx, train);
        }

        private static void Show(PanelColumn column, bool on)
        {
            if (column != null && column.gameObject.activeSelf != on) column.gameObject.SetActive(on);
        }

        /// <summary>One of a row of buttons where one is pressed in.</summary>
        private static void Choice(UiButton button, string label, bool chosen, System.Action pick)
        {
            if (button != null) button.Set(label, pick, true, chosen ? UiButtonStyle.Accent : UiButtonStyle.Secondary).SetChosen(chosen);
        }

        // ------------------------------------------------------------------ Trains and Wagons

        private void RefreshStock(GameContext ctx)
        {
            List<StockItem> all = OwnedStock.Collect(ctx.Fleet);
            int locos = OwnedStock.Count(all, StockFilter.Locomotives);
            trainsColumn.SetHeader($"{locos} {(locos == 1 ? "locomotive" : "locomotives")} and {all.Count - locos} {(all.Count - locos == 1 ? "wagon" : "wagons")}");
            trainsColumn.SetInfo(null);

            for (int i = 0; i < filterButtons.Length; i++)
            {
                StockFilter f = (StockFilter)i;
                Choice(filterButtons[i], $"{f} {OwnedStock.Count(all, f)}", f == filter, () => { filter = f; RefreshNow(); });
            }
            if (sortButton != null) sortButton.Set(sort.ToString(), NextSort, true, UiButtonStyle.Secondary);
            if (orderButton != null && !orderWired)
            {
                orderWired = true;
                orderButton.onClick.AddListener(TurnOrder);
            }
            Sprite sign = descending ? downSign : upSign;
            if (orderSign != null && sign != null && orderSign.sprite != sign) orderSign.sprite = sign;

            trainsColumn.BeginRows();
            foreach (StockItem item in OwnedStock.Pick(all, filter, sort, descending)) StockRow(ctx, item);
            trainsColumn.EndRows("You own none of these yet. The Shop builds them.");
        }

        private void StockRow(GameContext ctx, StockItem item)
        {
            FleetManager fleet = ctx.Fleet;
            int trainId = item.Train.id;
            Sprite icon;
            int cap;
            string sub;
            if (item.IsLocomotive)
            {
                LocomotiveDef l = item.Locomotive;
                icon = l.Icon != null ? l.Icon : l.SideViewSprite;
                cap = fleet.GetLocomotiveMaxLevel(item.Train);
                sub = $"Locomotive · Tier {item.Tier} {UiFormat.Words(l.Role.ToString())}\nPulls {item.Train.wagons.Count}/{fleet.GetStats(item.Train).WagonSlots} wagons";
            }
            else
            {
                WagonDef w = item.Wagon;
                icon = w.Icon != null ? w.Icon : w.SideViewSprite;
                cap = fleet.GetWagonMaxLevel(w);
                sub = $"{w.Category} wagon · Tier {item.Tier}";
                if (w.Capacity > 0f) sub += w.Category == WagonCategory.Cargo ? $" · {w.Capacity:0} cargo" : $" · {w.Capacity:0} seats";
                string effects = UiFormat.WagonEffects(w, item.Level);
                if (!string.IsNullOrEmpty(effects)) sub += $"\n{effects}";
            }
            trainsColumn.AddRow().SetKey("stock")
                .SetIcon(icon)
                .SetText($"{item.Name}  Lv.{item.Level}/{cap}  ·  {item.Train.name}", sub)
                .SetButtonA("Open train", () =>
                {
                    fleet.SelectTrain(trainId);
                    Hud?.OpenPanel(WidgetPanelId.Train);
                }, true, UiButtonStyle.Accent);
        }

        // ------------------------------------------------------------------ Materials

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

                    UiListRow row = left.AddRow().SetKey(isMat ? "material" : "delivery")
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

            right.SetInfo(null);

            right.BeginRows();
            IReadOnlyList<ResourceStack> stacks = ctx.Inventory.UniversalStacks;
            for (int i = 0; i < stacks.Count; i++)
            {
                ResourceStack s = stacks[i];
                if (s.amount <= 0L) continue;
                ResourceDef def = ctx.Inventory.GetResourceDef(s.resourceId);
                string resId = s.resourceId;
                right.AddRow().SetKey("storage")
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

            right.HideFootersFrom(0);
        }
    }
}
