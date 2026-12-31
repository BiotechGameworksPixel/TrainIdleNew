using TrainIdle.Data;
using static TrainIdle.Data.OccurrenceKind;

namespace TrainIdle.EditorTools
{
    public static partial class OccurrenceEvents
    {
        private static readonly Entry[] Table =
        {
            // ---- Trade-offs for everybody, a brand-new railway too

            new Entry
            {
                Id = "market_or_commuters", Name = "One free platform", Kind = TradeOff, Icon = OccurrenceIcon.Travel,
                Story = "Traders and commuters both want your spare platform.",
                A = Answer("Commuters", "The commuters cheer. The crates pile up outside.", 30f, Fares(1.2f), FreightPay(0.85f)),
                B = Answer("Traders", "Crates roll in all day. The commuters squeeze in elsewhere.", 30f, FreightPay(1.2f), Fares(0.85f)),
            },
            new Entry
            {
                Id = "standing_room", Name = "Standing room only", Kind = TradeOff, Icon = OccurrenceIcon.People,
                Story = "There are more people than seats today.",
                A = Answer("Pack them in", "Everyone gets aboard. Nobody can turn a page of the newspaper.", 30f, Seats(1.25f), Comfort(0.86f)),
                B = Answer("Keep it cosy", "Fewer tickets, but those aboard stretch their legs.", 30f, Comfort(1.22f), Seats(0.87f)),
            },
            new Entry
            {
                Id = "tea_and_timetables", Name = "Tea and timetables", Kind = TradeOff, Icon = OccurrenceIcon.Train,
                Story = "The drivers want to go fast. The tea ladies don't.",
                A = Answer("Go fast", "New record! There is tea on the ceiling.", 30f, Speed(1.12f), Comfort(0.85f)),
                B = Answer("Save the tea", "A smooth, slow ride. Not a drop is lost.", 30f, Comfort(1.25f), Speed(0.92f)),
            },
            new Entry
            {
                Id = "bricks_for_the_school", Name = "School bricks", Kind = TradeOff, Icon = OccurrenceIcon.Works,
                Story = "The towns are building schools and ask for cheap freight.",
                A = Answer("Haul cheaply", "Walls go up everywhere. The children are less thrilled.", 40f, TownGrowth(1.35f), FreightPay(0.88f)),
                B = Answer("Full price", "Good money. The schools get one classroom less.", 40f, FreightPay(1.15f), TownGrowth(0.75f)),
            },
            new Entry
            {
                Id = "merchant_in_a_hurry", Name = "A busy merchant", Kind = TradeOff, Icon = OccurrenceIcon.Money,
                Story = "A merchant pays cash now for cheap freight later.",
                A = Answer("Take the cash", "Coins on the table, cheap crates on the train.", 40f, FreightPay(0.85f)).Now(money: 4f),
                B = Answer("Wait", "Prices climb. The waiting crates take up space.", 40f, FreightPay(1.27f), CargoRoom(0.9f)),
            },
            new Entry
            {
                Id = "platform_buffet", Name = "The platform buffet", Kind = TradeOff, Icon = OccurrenceIcon.People,
                Story = "A cook wants to sell hot pies at your stations.",
                A = Answer("Sell the pies", "Happy, slow, slightly sticky passengers.", 30f, Fares(1.2f), StationTime(1.8f)),
                B = Answer("Haul the pies", "Good freight. The whole train smells of gravy.", 30f, FreightPay(1.18f), Comfort(0.9f)),
            },
            new Entry
            {
                Id = "one_more_crate", Name = "One more crate", Kind = TradeOff, Icon = OccurrenceIcon.Freight,
                Story = "The loaders want to fit in one more crate. The drivers don't.",
                A = Answer("Load it all", "The wagons groan, the hills feel steeper.", 30f, CargoRoom(1.25f), Speed(0.92f)),
                B = Answer("Travel light", "Half-empty wagons fly along behind the engine.", 30f, Speed(1.12f), CargoRoom(0.85f)),
            },
            new Entry
            {
                Id = "soot_or_shine", Name = "Soot or shine", Kind = TradeOff, Icon = OccurrenceIcon.Money,
                Story = "A dealer pays you to burn sooty coal. The cleaners want polish.",
                A = Answer("Burn the coal", "Money in the till, soot on every collar.", 30f, Comfort(0.85f)).Now(money: 3f),
                B = Answer("Buy the polish", "The coaches gleam. People comb their hair in the doors.", 30f, Comfort(1.25f)).Now(money: -2f),
            },
            new Entry
            {
                Id = "school_outing", Name = "The school outing", Kind = TradeOff, Icon = OccurrenceIcon.Travel,
                Story = "A whole school wants to ride along. Boarding will take ages.",
                A = Answer("Take them all", "Every seat is full. One child is counted twice.", 30f, Seats(1.2f), StationTime(1.8f)),
                B = Answer("One class", "A peaceful ride. The other classes tell the mayor.", 30f, Comfort(1.18f), TownGrowth(0.8f)),
            },
            new Entry
            {
                Id = "parcels_or_pianos", Name = "Parcels or pianos", Kind = TradeOff, Icon = OccurrenceIcon.Freight,
                Story = "The post office rents wagon space. A piano maker needs it too.",
                A = Answer("Rent it out", "Paid up front. The mail sits in the best spot.", 30f, CargoRoom(0.85f)).Now(money: 3f),
                B = Answer("Load pianos", "Lots of space, but pianos take time to unload.", 30f, CargoRoom(1.2f), StationTime(1.6f)),
            },
            new Entry
            {
                Id = "village_fair", Name = "The village fair", Kind = TradeOff, Icon = OccurrenceIcon.Star,
                Story = "Village fairs want to cross your tracks all day.",
                A = Answer("Let them in", "The towns bloom. Your drivers win a goldfish.", 40f, TownGrowth(1.4f), Speed(0.94f)),
                B = Answer("Keep going", "Full steam ahead. The fairs stay small.", 40f, Speed(1.08f), TownGrowth(0.7f)),
            },
            new Entry
            {
                Id = "scrap_by_the_line", Name = "Scrap by the line", Kind = TradeOff, Icon = OccurrenceIcon.Works,
                Story = "Old rails lie along your lines. Who picks them up?",
                A = Answer("Gather it", "The sheds fill up. So do the crews' lunch breaks.", 30f, StationTime(1.4f)).Now(materials: 20f),
                B = Answer("Sell it", "Paid in cash. The clanging goes on all day.", 30f, Comfort(0.92f)).Now(money: 3f),
            },
            new Entry
            {
                Id = "rival_bus", Name = "The rival bus", Kind = TradeOff, Icon = OccurrenceIcon.Travel,
                Story = "A bus company is after your passengers.",
                A = Answer("Win them back", "The bus has wooden benches. You win.", 30f, Comfort(1.25f), Fares(0.9f)),
                B = Answer("More freight", "A few seats fewer, and happy freight customers.", 30f, FreightPay(1.17f), Seats(0.9f)),
            },
            new Entry
            {
                Id = "creaky_bridge", Name = "The creaky bridge", Kind = TradeOff, Icon = OccurrenceIcon.Repair,
                Story = "An old bridge slows your trains down.",
                A = Answer("Repair it", "The bridge stops creaking. The trains stop crawling.", 60f, Speed(1.13f)).Now(money: -4f),
                B = Answer("Light freight", "The board pays up. The bridge creaks on.", 30f, CargoRoom(0.85f)).Now(money: 4f),
            },

            // ---- Trade-offs for a railway that has grown a little (long lines, standing orders)

            new Entry
            {
                Id = "more_steam", Name = "More steam!", Kind = TradeOff, Icon = OccurrenceIcon.Train,
                ManagerLevel = 3,
                Story = "The drivers want more pressure. The mechanics look pale.",
                A = Answer("Go for it", "Whoosh! Something small fell off. Probably fine.", 30f, Speed(1.12f), Wear(1.4f)),
                B = Answer("Play it safe", "Calm engines, calm mechanics.", 40f, Wear(0.6f), Speed(0.96f)),
            },
            new Entry
            {
                Id = "night_shift", Name = "The night shift", Kind = TradeOff, Icon = OccurrenceIcon.Train,
                ManagerLevel = 3,
                Story = "Night repairs are quick, but noisy for the passengers.",
                A = Answer("Work all night", "Short rests for the engines, none for the guests.", 30f, RestTime(0.5f), Comfort(0.9f)),
                B = Answer("Quiet, please", "Everyone sleeps well. The engines sleep longest.", 30f, Comfort(1.2f), RestTime(1.4f)),
            },
            new Entry
            {
                Id = "crew_picnic", Name = "The crew picnic", Kind = TradeOff, Icon = OccurrenceIcon.People,
                ManagerLevel = 3,
                Story = "The repair crews ask for a long picnic.",
                A = Answer("Picnic time", "Charming conductors, unhurried repairs.", 30f, Fares(1.12f), RestTime(1.6f)),
                B = Answer("Pay overtime", "The engines are ready early. The wages add up.", 30f, RestTime(0.4f), Income(0.96f)),
            },
            new Entry
            {
                Id = "eager_apprentices", Name = "Eager apprentices", Kind = TradeOff, Icon = OccurrenceIcon.Repair,
                ManagerLevel = 3,
                Story = "The apprentices want to tighten every bolt you own.",
                A = Answer("Let them", "Every bolt is tight. Some are very tight.", 30f, Wear(0.7f), Speed(0.95f)).Now(condition: 0.3f),
                B = Answer("Extra jobs", "Good money, tired engines.", 30f, Income(1.06f)).Now(condition: -0.15f),
            },
            new Entry
            {
                Id = "orders_or_bargains", Name = "Orders or bargains", Kind = TradeOff, Icon = OccurrenceIcon.Money,
                ManagerLevel = 4,
                Story = "The town clerks and the market both want to come first.",
                A = Answer("Clerks first", "Every order is perfect, stamped and a bit late.", 40f, StandingOrders(2f), Speed(0.96f)),
                B = Answer("Market first", "Quick sales. The clerks write stern letters.", 40f, Income(1.08f), StandingOrders(0.5f)),
            },

            // ---- Trade-offs between kinds of wagons

            new Entry
            {
                Id = "stone_or_porcelain", Name = "Stone or porcelain", Kind = TradeOff, Icon = OccurrenceIcon.Freight,
                Needs = new[] { WagonKind.HeavyFlatbed, WagonKind.Fullback, WagonKind.CarefulVan, WagonKind.Vault },
                Story = "A quarry needs heavy hauling. A porcelain maker needs a gentle ride.",
                A = Answer("Haul the stone", "Dust everywhere, even in the coaches.", 30f, FreightPay(1.2f, WagonKind.HeavyFlatbed, WagonKind.Fullback), Comfort(0.88f)),
                B = Answer("Haul porcelain", "Not one cup broken. Not one record either.", 30f, FreightPay(1.4f, WagonKind.CarefulVan, WagonKind.Vault), Speed(0.94f)),
            },
            new Entry
            {
                Id = "dry_summer", Name = "A dry summer", Kind = TradeOff, Icon = OccurrenceIcon.Freight,
                Needs = new[] { WagonKind.LiquidTanker },
                Story = "The wells are low, and the shops want their crates.",
                A = Answer("Tankers first", "The gardens turn green. The shops can wait.", 40f, FreightPay(1.3f, WagonKind.LiquidTanker), FreightPay(0.85f, WagonKind.Standard, WagonKind.Versatile)),
                B = Answer("Crates first", "Full shelves, thirsty flower beds.", 40f, FreightPay(1.25f, WagonKind.Standard, WagonKind.Versatile), TownGrowth(0.75f)),
            },
            new Entry
            {
                Id = "owls_and_larks", Name = "Owls and larks", Kind = TradeOff, Icon = OccurrenceIcon.Travel,
                Needs = new[] { WagonKind.Sleeper },
                Story = "Sleepers want silence. Commuters want trains at dawn.",
                A = Answer("Quiet nights", "Lights out, blinds down, not a sound.", 30f, Fares(1.2f, WagonKind.Sleeper), Fares(0.85f, WagonKind.Coach, WagonKind.MaxCapacity)),
                B = Answer("Early trains", "Up at dawn! The sleepers send a complaint.", 30f, Fares(1.2f, WagonKind.Coach, WagonKind.MaxCapacity), Fares(0.8f, WagonKind.Sleeper)),
            },
            new Entry
            {
                Id = "the_duchess", Name = "The duchess travels", Kind = TradeOff, Icon = OccurrenceIcon.Star,
                Needs = new[] { WagonKind.Luxury },
                Story = "A duchess wants your parlors, and lots of space around them.",
                A = Answer("Welcome her", "Her Grace tips well. Her hats need their own seats.", 30f, LuxuryWagonPay(1.3f), Seats(0.92f)),
                B = Answer("Say no", "Cheers from the coaches, a cold stare from the parlor.", 30f, Fares(1.2f, WagonKind.Coach, WagonKind.MaxCapacity), LuxuryWagonPay(0.8f)),
            },
            new Entry
            {
                Id = "camera_club", Name = "The camera club", Kind = TradeOff, Icon = OccurrenceIcon.Travel,
                Needs = new[] { WagonKind.Tourist },
                Story = "The camera club wants longer stops for group pictures.",
                A = Answer("Say cheese", "Lovely pictures. Someone blinked, so once more.", 30f, Fares(1.2f, WagonKind.Tourist), StationTime(1.6f)),
                B = Answer("No time", "The view goes by in a pretty blur.", 30f, Speed(1.12f), Fares(0.8f, WagonKind.Tourist)),
            },

            // ---- One answer is simply better: read the numbers

            new Entry
            {
                Id = "miracle_tonic", Name = "Miracle boiler tonic", Kind = ClearAnswer, Icon = OccurrenceIcon.Money,
                Story = "Someone sells boiler tonic that makes engines fly. They say.",
                A = Answer("Buy the tonic", "It was peppermint tea. The engines smell nice.", 30f, Speed(1.03f)).Now(money: -6f),
                B = Answer("No, thanks", "He leaves in a hurry and forgets his toolbox.", 0f).Now(materials: 8f),
            },
            new Entry
            {
                Id = "lost_purse", Name = "The lost purse", Kind = ClearAnswer, Icon = OccurrenceIcon.People,
                Story = "A fat purse lay under a seat. The owner's name is inside.",
                A = Answer("Keep it", "Word gets around. People ride with someone else.", 40f, Income(0.88f)).Now(money: 3f),
                B = Answer("Give it back", "The owner tells everyone about your honest railway.", 40f, Income(1.08f)),
            },
            new Entry
            {
                Id = "season_tickets", Name = "Season tickets", Kind = ClearAnswer, Icon = OccurrenceIcon.Works,
                Story = "The ticket machine jams and eats tickets.",
                A = Answer("Buy a new one", "Click, stamp, next please! It soon pays for itself.", 60f, Income(1.1f)).Now(money: -2f),
                B = Answer("Keep it", "Crunch. There goes another ticket.", 60f, Income(0.95f), StationTime(1.4f)),
            },
            new Entry
            {
                Id = "mossy_shortcut", Name = "The mossy shortcut", Kind = ClearAnswer, Icon = OccurrenceIcon.Travel,
                Story = "A secret shortcut in the woods, or green lights on the main line?",
                A = Answer("Shortcut", "Quicker, yes. There are branches in the wheels.", 30f, Speed(1.04f)).Now(condition: -0.15f),
                B = Answer("Main line", "Green lights all the way.", 30f, Speed(1.08f)),
            },
            new Entry
            {
                Id = "friendly_banker", Name = "The friendly banker", Kind = ClearAnswer, Icon = OccurrenceIcon.Money,
                Story = "A banker offers cash now for a share of your next hour.",
                A = Answer("Take the cash", "The bag is empty soon. His share is not.", 60f, Income(0.8f)).Now(money: 10f),
                B = Answer("No, thanks", "Your relieved crews hurry back to work, whistling.", 60f, Speed(1.05f)),
            },
            new Entry
            {
                Id = "circus_in_town", Name = "The circus is coming", Kind = ClearAnswer, Icon = OccurrenceIcon.Star,
                Story = "The circus wants a ride. Who comes aboard?",
                A = Answer("Elephants", "They are lovely. They are also everywhere.", 30f, Comfort(0.85f), StationTime(1.5f)).Now(money: 3f),
                B = Answer("Brass band", "Oompah all the way! The passengers sing along.", 30f, Comfort(1.1f)).Now(money: 3f),
            },

            // ---- Good news: two gifts for different railways

            new Entry
            {
                Id = "club_present", Name = "The club's present", Kind = BothGood, Icon = OccurrenceIcon.Star,
                Story = "The railway club loves your trains and has a present.",
                A = Answer("Soft cushions", "Everybody sinks in and sighs.", 30f, Comfort(1.2f)),
                B = Answer("Firm springs", "The freight wagons swallow a few crates more.", 30f, CargoRoom(1.2f)),
            },
            new Entry
            {
                Id = "bumper_harvest", Name = "A bumper harvest", Kind = BothGood, Icon = OccurrenceIcon.Freight,
                Story = "The farmers thank you for a record harvest.",
                A = Answer("Take a share", "Paid in coins, plus one very large pumpkin.", 0f).Now(money: 4f),
                B = Answer("Feed towns", "Full bellies, busy hands, growing towns.", 60f, TownGrowth(1.5f)),
            },
            new Entry
            {
                Id = "retired_engineer", Name = "The old engineer", Kind = BothGood, Icon = OccurrenceIcon.Repair,
                Story = "A famous engineer is bored at home and offers to help.",
                A = Answer("Tune engines", "They purr. She purrs too.", 30f, Speed(1.1f)),
                B = Answer("Patch them up", "Good as new, and they stay that way for a while.", 40f, Wear(0.7f)).Now(condition: 0.3f),
            },
            new Entry
            {
                Id = "forgotten_shed", Name = "The forgotten shed", Kind = BothGood, Icon = OccurrenceIcon.Works,
                Story = "Behind the ivy stands an old shed full of useful things.",
                A = Answer("Old parts", "Who leaves this much good steel lying around?", 0f).Now(materials: 20f),
                B = Answer("Old posters", "See the world by train! People line up to pay.", 30f, Fares(1.15f)),
            },

            // ---- Bad luck: pick the smaller harm

            new Entry
            {
                Id = "leaves_on_the_line", Name = "Leaves on the line", Kind = BothBad, Icon = OccurrenceIcon.Travel,
                Story = "Autumn dropped all its leaves on your tracks.",
                A = Answer("Drive slowly", "Slow and steady, with a crunch.", 20f, Speed(0.95f)),
                B = Answer("Sweep up", "The drivers sweep. The leaves come back.", 20f, StationTime(2.2f)),
            },
            new Entry
            {
                Id = "mice_on_board", Name = "Mice on board", Kind = BothBad, Icon = OccurrenceIcon.People,
                Story = "A family of mice has moved in. Where should they stay?",
                A = Answer("In the coaches", "Squeak! Up go the feet of every passenger.", 20f, Comfort(0.88f)),
                B = Answer("In the freight", "Nibbled crates, missing cheese, grumpy customers.", 20f, FreightPay(0.88f)),
            },
        };
    }
}
