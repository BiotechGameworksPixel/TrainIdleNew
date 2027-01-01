using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    public enum InventoryTab { Trains, Materials }

    /// <summary>
    /// Inventory (train rail), in two tabs. Trains and Wagons: the locomotives and wagons that are on no train, with buttons to
    /// filter and sort them, put them on the train on the strip, or sell them. Materials: the train's cargo hold with its weight / overload bar on the left, the
    /// station Universal Storage on the right.
    /// </summary>
    public sealed class InventoryPanel : WidgetPanel
    {
        public override WidgetPanelId Id => WidgetPanelId.Inventory;
        public override string Title => "Inventory";

        [Tooltip("Colours of a spare's level: leveled up, highest level. Level 0 looks like the name.")]
        [SerializeField] private Color levelUp = new Color32(0x1F, 0x4F, 0xA3, 0xFF);
        [SerializeField] private Color levelMax = new Color32(0x94, 0x62, 0x00, 0xFF);

        private string LevelText(int level, int cap)
        {
            string text = $"Lv.{level}/{cap}";
            return level <= 0 ? text : $"<color=#{ColorUtility.ToHtmlStringRGB(level >= cap ? levelMax : levelUp)}>{text}</color>";
        }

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
        private StockSort sort = StockSort.Tier;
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

        /// <summary>Tier, Level, Name, and Tier again. The arrow stays as it is.</summary>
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
                if (trains) { RefreshStock(ctx, train); return; }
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

        private void RefreshStock(GameContext ctx, TrainState train)
        {
            List<StockItem> all = OwnedStock.Collect(ctx.Fleet);
            trainsColumn.SetHeader($"Not in use  ·  for {train.name}");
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
            foreach (StockItem item in OwnedStock.Pick(all, filter, sort, descending)) StockRow(ctx, train, item);
            trainsColumn.EndRows("Nothing spare. What you take off a train comes here.");
        }

        private void StockRow(GameContext ctx, TrainState train, StockItem item)
        {
            FleetManager fleet = ctx.Fleet;
            Sprite icon;
            int cap;
            string details, block;
            BigNumber price;
            if (item.IsLocomotive)
            {
                LocomotiveDef l = item.Locomotive;
                icon = l.Icon != null ? l.Icon : l.SideViewSprite;
                cap = fleet.GetLocomotiveMaxLevel(l);
                price = fleet.GetSellValue(item.SpareLocomotive);
                block = fleet.GetUseSpareBlockReason(train, item.SpareLocomotive);
                int left = block == null ? fleet.GetWagonsDroppedByLocomotive(train, l).Count : 0;
                details = UiFormat.Lines(l.Description, left > 0 ? $"{left} wagon{(left > 1 ? "s" : "")} of {train.name} won't fit and would come here" : null);
            }
            else
            {
                WagonDef w = item.Wagon;
                icon = w.Icon != null ? w.Icon : w.SideViewSprite;
                cap = fleet.GetWagonMaxLevel(w);
                price = fleet.GetWagonSellRefund(w);
                block = fleet.GetWagonFitBlockReason(train, w);
                details = UiFormat.WagonEffects(w, item.Level);
            }
            object self = item.IsLocomotive ? (object)item.SpareLocomotive : item.SpareWagon;
            string sell = "sell " + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(self);
            trainsColumn.AddRow().SetKey("stock")
                .SetIcon(icon)
                .SetText($"{item.Name}  {LevelText(item.Level, cap)}", UiFormat.Lines($"Tier {item.Tier}", ShopPanel.Short(block)))
                .SetTooltip(details)
                .SetButtonA("Use", () =>
                {
                    string r;
                    if (item.IsLocomotive) fleet.TryUseSpare(train.id, item.SpareLocomotive, out r);
                    else if (fleet.TryUseSpare(train.id, item.SpareWagon, out r)) r = $"{item.Name} is on {train.name}.";
                    Toast(r);
                    RefreshNow();
                }, block == null, UiButtonStyle.Main)
                .SetButtonB(IsAsking(sell) ? "Sure?" : $"Sell ${price}", () =>
                {
                    if (!Sure(sell)) return;
                    if (item.IsLocomotive) fleet.TrySellSpare(item.SpareLocomotive);
                    else fleet.TrySellSpare(item.SpareWagon);
                    RefreshNow();
                }, true, UiButtonStyle.Danger);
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

            left.SetHeader($"On {train.name}");

            left.SetInfo(null);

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
                left.Bar.SetText($"{(overloaded ? "Overloaded! " : "")}{totalW:0.#} / {normalCap:0}");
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
                    string resId = s.resourceId;
                    long amount = s.amount;

                    UiListRow row = left.AddRow().SetKey(isMat ? "material" : "delivery")
                        .SetIcon(def != null ? def.Icon : null)
                        .SetText(Stat.Tint(def, $"{(def != null ? def.DisplayName : resId)} x{amount}"),
                            isMat ? null : "For the towns");
                    if (isMat)
                        row.SetButtonA(train.docked ? "Store" : null, () =>
                        {
                            ctx.Fleet.TryStoreCargoItem(train.id, resId, amount, out string msg);
                            Toast(msg);
                            RefreshNow();
                        }, train.docked);
                }
            }
            left.EndRows("Nothing on board.");

            if (train.docked)
                left.SetFooter(0, "Store all", StoreAll, matW > 0.01f, UiButtonStyle.Main);
            else
                left.SetFooter(0, train.storeMaterialsNextStop ? "Next stop ✓" : "Store at next stop", StoreAll,
                    matW > 0.01f || train.storeMaterialsNextStop, UiButtonStyle.Secondary);

            left.SetFooter(1, train.autoStoreMaterialsAtStop ? "Auto-store: ON" : "Auto-store: OFF", () =>
            {
                ctx.Fleet.SetAutoStoreMaterials(train.id, !train.autoStoreMaterialsAtStop);
                Toast(train.autoStoreMaterialsAtStop
                    ? "Materials are stored at every stop."
                    : "Materials stay on the train.");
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
            right.SetHeader("Storage");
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
                    .SetText(Stat.Tint(def, def != null ? def.DisplayName : resId), Stat.Tint(def, $"x{UiFormat.Count(s.amount)}"))
                    .SetButtonA(train.docked ? "Load 1" : null, () =>
                    {
                        ctx.Fleet.TryWithdrawCargoItem(train.id, resId, 1L, out string msg);
                        Toast(msg);
                        RefreshNow();
                    }, true, UiButtonStyle.Secondary);
            }
            right.EndRows("Storage is empty.");

            right.HideFootersFrom(0);
        }
    }
}
