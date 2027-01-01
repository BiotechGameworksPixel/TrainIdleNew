using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    public enum ShopTab { Locomotives, Passenger, Cargo, Special }

    /// <summary>
    /// Shop (left rail): one tab per kind of thing, each with two rows of <see cref="ShopCard"/>s that go on to the side. Locomotives start a new train line
    /// or are swapped in front of the selected train; wagons go to the selected train (set and tier rules apply). A card has
    /// what the player needs to choose, its tooltip what is special about the model.
    /// </summary>
    public sealed class ShopPanel : WidgetPanel
    {
        public override WidgetPanelId Id => WidgetPanelId.Shop;
        public override string Title => "Shop";

        [Header("Tabs and cards")]
        [Tooltip("Locomotives, Passenger, Cargo, Special.")]
        [SerializeField] private UiButton[] tabButtons = new UiButton[0];
        [SerializeField] private ScrollRect cardScroll;
        [Tooltip("The cards are made in here. Its Grid Layout Group has their size and spacing.")]
        [SerializeField] private RectTransform cardsContent;
        [SerializeField] private ShopCard cardPrefab;

        private static readonly string[] TabNames = { "Locomotives", "Passenger", "Cargo", "Special" };

        private readonly List<ShopCard> pool = new List<ShopCard>();
        private ShopTab tab = ShopTab.Locomotives;
        private int usedCards;

        public ShopTab Tab => tab;
        public bool HasTabs => cardPrefab != null && cardsContent != null && tabButtons.Length >= TabNames.Length;

        public void ConfigureCards(UiButton[] tabs, ScrollRect scroll, RectTransform content, ShopCard card)
        {
            tabButtons = tabs; cardScroll = scroll; cardsContent = content; cardPrefab = card;
        }

        public override string TourTab
        {
            get => TabNames[(int)tab];
            set { int i = System.Array.IndexOf(TabNames, value); if (i >= 0) ShowTab((ShopTab)i); }
        }

        /// <summary>Goes to a tab; the window opens on it if it is closed.</summary>
        public void ShowTab(ShopTab which)
        {
            if (tab != which && cardScroll != null)
            {
                cardScroll.StopMovement();
                cardScroll.horizontalNormalizedPosition = 0f;
            }
            tab = which;
            if (IsOpen) { RefreshNow(); FitNow(); }
        }

        public static ShopTab TabFor(GameDefinition item) =>
            !(item is WagonDef w) ? ShopTab.Locomotives
            : w.Category == WagonCategory.Passenger ? ShopTab.Passenger
            : w.Category == WagonCategory.Cargo ? ShopTab.Cargo : ShopTab.Special;

        /// <summary>The tab with wagons this train has room for.</summary>
        public static ShopTab TabForFreeSlot(FleetManager fleet, TrainState train)
        {
            TrainStats stats = fleet.GetStats(train);
            return stats.UsesCategorySlots && fleet.CountWagons(train, WagonCategory.Passenger) >= stats.PassengerSlots
                   && fleet.CountWagons(train, WagonCategory.Cargo) < stats.CargoSlots ? ShopTab.Cargo : ShopTab.Passenger;
        }

        protected override void Refresh(GameContext ctx, TrainState train)
        {
            if (!HasTabs || left == null) return;
            for (int i = 0; i < TabNames.Length; i++)
            {
                ShopTab t = (ShopTab)i;
                bool open = t == tab;
                tabButtons[i].Set(TabNames[i], () => ShowTab(t), true, open ? UiButtonStyle.Accent : UiButtonStyle.Secondary).SetChosen(open);
            }

            left.ShowBar(false);
            left.SetInfo(null);
            usedCards = 0;
            if (tab == ShopTab.Locomotives) RefreshLocomotives(ctx, train);
            else RefreshWagons(ctx, train);
            for (int i = usedCards; i < pool.Count; i++)
                if (pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false);

            left.BeginRows(); // no rows here: only the column's hint
            left.EndRows(usedCards > 0 ? null : "Nothing here yet. Research opens more.");
            left.HideFootersFrom(0);
        }

        private ShopCard NextCard()
        {
            if (usedCards == pool.Count)
            {
                ShopCard made = Instantiate(cardPrefab, cardsContent, false);
                made.name = $"Card_{pool.Count}";
                pool.Add(made);
            }
            ShopCard card = pool[usedCards++];
            if (!card.gameObject.activeSelf) card.gameObject.SetActive(true);
            return card;
        }

        // ------------------------------------------------------------------ Wagons

        private void RefreshWagons(GameContext ctx, TrainState train)
        {
            TrainStats stats = ctx.Fleet.GetStats(train);
            int used = train.wagons.Count, slots = stats.WagonSlots;
            if (stats.UsesCategorySlots && tab != ShopTab.Special)
            {
                used = ctx.Fleet.CountWagons(train, tab == ShopTab.Cargo ? WagonCategory.Cargo : WagonCategory.Passenger);
                slots = tab == ShopTab.Cargo ? stats.CargoSlots : stats.PassengerSlots;
            }
            left.SetHeader($"{used}/{slots} slots  ·  {train.name}"); // a long name is cut, not the count

            List<WagonDef> wagons = new List<WagonDef>();
            if (ctx.Definitions != null)
                foreach (WagonDef w in ctx.Definitions.All<WagonDef>())
                    if (TabFor(w) == tab && ShowInShop(ctx, w)) wagons.Add(w);
            wagons.Sort((a, b) => Compare(a.Set, a.CraftMoney, b.Set, b.CraftMoney));
            BigNumber now = ctx.Fleet.EstimateLine(train).IncomePerMinute;

            foreach (WagonDef def in wagons)
            {
                WagonDef wagon = def;
                bool unresearched = ctx.Tech != null && !ctx.Tech.IsItemUnlocked(def);
                string block = ctx.Fleet.GetWagonAttachBlockReason(train, def);
                bool matsOk = ctx.Inventory == null || ctx.Inventory.CanAffordMaterials(def.CraftMaterials, out _);
                BigNumber price = new BigNumber(def.CraftMoney);
                bool canBuy = block == null && matsOk && ctx.Wallet.CanAfford(price);

                ShopCard card = NextCard().SetKey(unresearched ? "research" : "wagon");
                string change = block == null && FleetManager.HasLine(train) ? UiFormat.Change(now, With(ctx, train, def)) : null;
                string effects = UiFormat.WagonEffects(def, 0);
                // A wagon says what it brings, or what is in the way. What is special about it: the tooltip, but a special wagon is nothing else.
                bool special = def.Category == WagonCategory.Special;
                string note = Note(unresearched ? null : Short(block) ?? (special && change == UiFormat.NoChange ? null : Stat.Change(change)),
                    Cost(ctx, def.CraftMaterials));
                string shortStats = special ? Stat.Effects(def, 0) : UiFormat.Lines(Stat.Room(UiFormat.Room(def, def.Capacity)), Stat.Plain(UiFormat.Quality(def)));

                card
                    .SetIcon(def.Icon != null ? def.Icon : def.SideViewSprite)
                    .SetTier(TierOf(def.Set))
                    .SetText(def.DisplayName, shortStats, note, UiFormat.Lines(special ? null : effects, CostDetails(ctx, def.CraftMaterials)))
                    .SetBuy(unresearched ? "Research ▸" : $"${price}", () =>
                    {
                        if (unresearched) { Hud?.OpenResearchFor(wagon); return; }
                        Toast(ctx.Fleet.TryBuyWagon(train.id, wagon, out string r) ? $"Attached {wagon.DisplayName} to {train.name}." : r);
                        RefreshNow();
                    }, canBuy || unresearched, unresearched ? UiButtonStyle.Accent : UiButtonStyle.Buy)
                    .SetOther(null)
                    .SetDimmed(unresearched || block != null);
            }
        }

        // ------------------------------------------------------------------ Locomotives

        private void RefreshLocomotives(GameContext ctx, TrainState train)
        {
            StationDef buildAt = ctx.Fleet.GetCurrentStation(train);
            if (buildAt == null && ctx.Balance != null) buildAt = ctx.Balance.starterRouteFrom;
            left.SetHeader($"{ctx.Fleet.Trains.Count}/{ctx.Fleet.MaxTrains} train lines");

            List<LocomotiveDef> locos = new List<LocomotiveDef>();
            if (ctx.Definitions != null)
                foreach (LocomotiveDef l in ctx.Definitions.All<LocomotiveDef>())
                    if (ShowInShop(ctx, l)) locos.Add(l);
            locos.Sort((a, b) => Compare(a.Set, a.CraftMoney, b.Set, b.CraftMoney));
            BigNumber now = ctx.Fleet.EstimateLine(train).IncomePerMinute;

            foreach (LocomotiveDef def in locos)
            {
                LocomotiveDef loco = def;
                bool unresearched = ctx.Tech != null && !ctx.Tech.IsItemUnlocked(def);
                bool affordable = ctx.Fleet.CanAffordLocomotive(def, out _);
                bool lineLimit = !unresearched && ctx.Fleet.Trains.Count >= ctx.Fleet.MaxTrains;
                bool pullsThis = train.locomotiveId == def.Id;
                // One in the Inventory is used first: it costs nothing. Without a free line a bought one goes there.
                SpareLocomotive spare = ctx.Fleet.FindSpare(def);
                bool startsSpare = spare != null && !lineLimit;
                string buyBlock = startsSpare ? null : ctx.Fleet.GetBuildBlockReason(def);
                string swapBlock = spare != null ? ctx.Fleet.GetUseSpareBlockReason(train, spare)
                    : unresearched ? "locked" : ctx.Fleet.GetReplaceLocomotiveBlockReason(train, def);

                int slots = def.UsesCategorySlots ? def.PassengerSlots + def.CargoSlots : def.WagonSlots;

                string swap = null, swapDetails = null;
                if (swapBlock == null)
                {
                    int dropped = ctx.Fleet.GetWagonsDroppedByLocomotive(train, def).Count;
                    string change = FleetManager.HasLine(train) && train.wagons.Count > 0
                        ? UiFormat.Change(now, ctx.Fleet.EstimateLine(ctx.Fleet.SketchWithLocomotive(train, def, spare)).IncomePerMinute) : null;
                    if (change != null) swap = $"{(spare != null ? "Swap in spare" : "Swap")}: {Stat.Change(change)}";
                    swapDetails = UiFormat.Lines($"Swap: pulls {train.name}, the old one goes to the Inventory",
                        dropped > 0 ? $"So do {dropped} wagon{(dropped > 1 ? "s" : "")} that won't fit" : null);
                }

                string state = unresearched ? null : Short(buyBlock) ?? (pullsThis ? $"Pulls {train.name} now" : swap);
                string note = Note(state, !startsSpare ? Cost(ctx, def.CraftMaterials) : swap != null && state == swap ? null : "In your Inventory");
                string details = UiFormat.Lines(def.Description, swapDetails, lineLimit ? "No free train line: a bought one goes to the Inventory" : null,
                    startsSpare ? null : CostDetails(ctx, def.CraftMaterials));
                string swapKey = "swap " + def.Id;

                NextCard().SetKey(unresearched ? "research" : pullsThis ? "card" : "swap")
                    .SetIcon(def.Icon != null ? def.Icon : def.SideViewSprite)
                    .SetTier(TierOf(def.Set))
                    .SetText(def.DisplayName, $"{Stat.Speed($"Speed {def.BaseSpeed:0}")}\n{Stat.Room($"{slots} wagons")}", note, details)
                    .SetBuy(unresearched ? "Research ▸" : startsSpare ? "New line" : $"${ctx.Fleet.GetBuildPrice(def)}", () =>
                    {
                        if (unresearched) { Hud?.OpenResearchFor(loco); return; }
                        string at = buildAt != null ? buildAt.Id : null, r;
                        bool ok = false;
                        if (startsSpare) ok = ctx.Fleet.TryStartLine(spare, at, out r, out _);
                        else if (lineLimit) ctx.Fleet.TryBuySpare(loco, out r);
                        else ok = ctx.Fleet.TryCraftLocomotive(loco, at, out r, out _);
                        Toast(r);
                        if (ok) Hud?.OpenRoutePlanner(); // give the new line a route next
                        else RefreshNow();
                    }, (buyBlock == null && (affordable || startsSpare)) || unresearched, unresearched || startsSpare ? UiButtonStyle.Accent : UiButtonStyle.Buy)
                    .SetOther(unresearched || pullsThis ? null : IsAsking(swapKey) ? "Sure?" : "Swap", () =>
                    {
                        if (!Sure(swapKey)) return;
                        string r;
                        if (spare != null) ctx.Fleet.TryUseSpare(train.id, spare, out r);
                        else ctx.Fleet.TryReplaceLocomotive(train.id, loco, out r);
                        Toast(r);
                        RefreshNow();
                    }, swapBlock == null && (affordable || spare != null), IsAsking(swapKey) ? UiButtonStyle.Danger : UiButtonStyle.Secondary)
                    .SetDimmed(unresearched || (buyBlock != null && swapBlock != null));
            }
        }

        // ------------------------------------------------------------------ Helpers

        /// <summary>What the line would earn with one more wagon of this model.</summary>
        private static BigNumber With(GameContext ctx, TrainState train, WagonDef wagon)
        {
            TrainState t = FleetManager.Sketch(train);
            t.wagons.Add(new WagonState { defId = wagon.Id });
            return ctx.Fleet.EstimateLine(t).IncomePerMinute;
        }

        /// <summary>A card has room for two lines. A reason that needs both has them to itself.</summary>
        private const int OneNoteLine = 30;

        private static string Note(string first, string cost) =>
            first != null && !Stat.HasMarks(first) && first.Length > OneNoteLine ? first : UiFormat.Lines(first, cost);

        /// <summary>"Takes", then picture and number of each material on one line: the part of the price that isn't money. Red is what you don't have.</summary>
        private static string Cost(GameContext ctx, IReadOnlyList<ResourceAmount> list)
        {
            if (list == null) return null;
            List<string> parts = new List<string>();
            foreach (ResourceAmount m in list)
            {
                if (m.resource == null || m.amount <= 0) continue;
                string icon = Stat.Icon(m.resource), what = UiFormat.Count(m.amount);
                if (icon.Length == 0) what += $" {m.resource.DisplayName}";
                parts.Add(Have(ctx, m) < m.amount ? icon + Stat.Bad(what) : Stat.Of(m.resource, what));
            }
            return parts.Count > 0 ? Stat.After("Takes", string.Join("  ", parts)) : null;
        }

        /// <summary>The same with names for the tooltip: "Takes 2 Scrap Steel, 1 Brass Gears (have 0)".</summary>
        private static string CostDetails(GameContext ctx, IReadOnlyList<ResourceAmount> list)
        {
            if (list == null) return null;
            List<string> parts = new List<string>();
            foreach (ResourceAmount m in list)
                if (m.resource != null && m.amount > 0)
                    parts.Add($"{UiFormat.Count(m.amount)} {m.resource.DisplayName}{(Have(ctx, m) < m.amount ? $" (have {UiFormat.Count(Have(ctx, m))})" : "")}");
            return parts.Count > 0 ? $"Takes {string.Join(", ", parts)}" : null;
        }

        private static long Have(GameContext ctx, ResourceAmount m) => ctx?.Inventory != null ? ctx.Inventory.GetAmount(m.resource) : m.amount;

        /// <summary>"Needs a Tier 1 locomotive (Iron Mare is Tier 0)." → "Needs a Tier 1 locomotive".</summary>
        public static string Short(string reason)
        {
            if (reason == null) return null;
            int more = reason.IndexOf(" (", System.StringComparison.Ordinal);
            return (more > 0 ? reason.Substring(0, more) : reason).TrimEnd('.');
        }

        private static int TierOf(TrainSetDef set) => set != null ? set.Tier : 0;

        private static int Compare(TrainSetDef setA, double priceA, TrainSetDef setB, double priceB)
        {
            int byTier = TierOf(setA).CompareTo(TierOf(setB));
            return byTier != 0 ? byTier : priceA.CompareTo(priceB);
        }

        /// <summary>Craftable models, plus the next ones you could research (so the Shop isn't the whole tree).</summary>
        private static bool ShowInShop(GameContext ctx, GameDefinition def)
        {
            TechTreeManager tech = ctx.Tech;
            if (tech == null || tech.IsItemUnlocked(def)) return true;
            TechSlot slot = tech.FindSlotForItem(def, out TechTreeDef tree);
            if (slot == null) return false;
            TechSlotState state = tech.GetSlotState(tree, slot);
            return state == TechSlotState.Available || state == TechSlotState.Researching;
        }
    }
}
