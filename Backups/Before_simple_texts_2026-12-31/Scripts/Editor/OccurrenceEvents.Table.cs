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
                Story = "The big stations have one spare platform this week. Market traders and commuters both want it. Who gets it?",
                A = Answer("Give it to the commuters", "The commuters cheer. The crates pile up outside.", 30f, Fares(1.2f), FreightPay(0.85f)),
                B = Answer("Give it to the traders", "Crates roll in all day. The commuters squeeze in elsewhere.", 30f, FreightPay(1.2f), Fares(0.85f)),
            },
            new Entry
            {
                Id = "standing_room", Name = "Standing room only", Kind = TradeOff, Icon = OccurrenceIcon.People,
                Story = "More people wait on the platforms than there are seats. Your conductors ask how to handle the crowd.",
                A = Answer("Pack them in", "Everyone gets aboard. Nobody can turn a page of the newspaper.", 30f, Seats(1.25f), Comfort(0.86f)),
                B = Answer("Keep it cosy", "Fewer tickets, but those aboard stretch their legs.", 30f, Comfort(1.22f), Seats(0.87f)),
            },
            new Entry
            {
                Id = "tea_and_timetables", Name = "Tea and timetables", Kind = TradeOff, Icon = OccurrenceIcon.Train,
                Story = "The drivers want to beat the timetable. The tea ladies want to pour without spilling. Whose side are you on?",
                A = Answer("Beat the timetable", "New record! There is tea on the ceiling.", 30f, Speed(1.12f), Comfort(0.85f)),
                B = Answer("Protect the tea", "A smooth, slow ride. Not a drop is lost.", 30f, Comfort(1.25f), Speed(0.92f)),
            },
            new Entry
            {
                Id = "bricks_for_the_school", Name = "Bricks for the school", Kind = TradeOff, Icon = OccurrenceIcon.Works,
                Story = "The towns are building schools and ask for cheap freight. The builders can pay full price, but then they build less.",
                A = Answer("Haul it cheaply", "Walls go up everywhere. The children are less thrilled.", 40f, TownGrowth(1.35f), FreightPay(0.88f)),
                B = Answer("Charge full price", "Good money. The schools get one classroom less.", 40f, FreightPay(1.15f), TownGrowth(0.75f)),
            },
            new Entry
            {
                Id = "merchant_in_a_hurry", Name = "A merchant in a hurry", Kind = TradeOff, Icon = OccurrenceIcon.Money,
                Story = "A merchant offers cash today if you haul his goods cheaply. Or stack goods in your wagons until prices rise.",
                A = Answer("Take the cash", "Coins on the table, cheap crates on the train.", 40f, FreightPay(0.85f)).Now(money: 4f),
                B = Answer("Wait for better prices", "Prices climb. The waiting crates take up space.", 40f, FreightPay(1.27f), CargoRoom(0.9f)),
            },
            new Entry
            {
                Id = "platform_buffet", Name = "The platform buffet", Kind = TradeOff, Icon = OccurrenceIcon.People,
                Story = "A cook could sell hot pies on every platform, but people eat slowly. Or you haul her pies as freight, smell and all.",
                A = Answer("Let them eat pies", "Happy, slow, slightly sticky passengers.", 30f, Fares(1.2f), StationTime(1.8f)),
                B = Answer("Haul the pies", "Good freight. The whole train smells of gravy.", 30f, FreightPay(1.18f), Comfort(0.9f)),
            },
            new Entry
            {
                Id = "one_more_crate", Name = "One more crate", Kind = TradeOff, Icon = OccurrenceIcon.Freight,
                Story = "The loaders say there is always room for one more crate. The drivers say the engines disagree. Who is right?",
                A = Answer("Load it all", "The wagons groan, the hills feel steeper.", 30f, CargoRoom(1.25f), Speed(0.92f)),
                B = Answer("Travel light", "Half-empty wagons fly along behind the engine.", 30f, Speed(1.12f), CargoRoom(0.85f)),
            },
            new Entry
            {
                Id = "soot_or_shine", Name = "Soot or shine", Kind = TradeOff, Icon = OccurrenceIcon.Money,
                Story = "A dealer pays you to burn his sooty coal. The coach cleaners beg you to buy polish instead.",
                A = Answer("Burn the sooty coal", "Money in the till, soot on every collar.", 30f, Comfort(0.85f)).Now(money: 3f),
                B = Answer("Buy the polish", "The coaches gleam. People comb their hair in the doors.", 30f, Comfort(1.25f)).Now(money: -2f),
            },
            new Entry
            {
                Id = "school_outing", Name = "The big school outing", Kind = TradeOff, Icon = OccurrenceIcon.Travel,
                Story = "Every child in town wants to ride along, but counting them all takes ages. Or you invite just one quiet class.",
                A = Answer("Take the whole school", "Every seat is full. One child is counted twice.", 30f, Seats(1.2f), StationTime(1.8f)),
                B = Answer("Invite one quiet class", "A peaceful ride. The other classes tell the mayor.", 30f, Comfort(1.18f), TownGrowth(0.8f)),
            },
            new Entry
            {
                Id = "parcels_or_pianos", Name = "Parcels or pianos", Kind = TradeOff, Icon = OccurrenceIcon.Freight,
                Story = "The post office pays now for a corner of every freight wagon. A piano maker wants you to clear out the wagons for him.",
                A = Answer("Reserve the corner", "Paid up front. The mail sits in the best spot.", 30f, CargoRoom(0.85f)).Now(money: 3f),
                B = Answer("Make room for pianos", "Lots of space, but pianos take time to unload.", 30f, CargoRoom(1.2f), StationTime(1.6f)),
            },
            new Entry
            {
                Id = "village_fair", Name = "The village fair", Kind = TradeOff, Icon = OccurrenceIcon.Star,
                Story = "Village fairs want to cross the tracks with their stalls all day. Your trains would have to slow down for them.",
                A = Answer("Let the fairs cross", "The towns bloom. Your drivers win a goldfish.", 40f, TownGrowth(1.4f), Speed(0.94f)),
                B = Answer("Keep the tracks clear", "Full steam ahead. The fairs stay small.", 40f, Speed(1.08f), TownGrowth(0.7f)),
            },
            new Entry
            {
                Id = "scrap_by_the_line", Name = "Scrap by the line", Kind = TradeOff, Icon = OccurrenceIcon.Works,
                Story = "Old rails lie along your lines. Your crews can gather them at each stop, or a noisy scrap dealer can buy them.",
                A = Answer("Gather it ourselves", "The sheds fill up. So do the crews' lunch breaks.", 30f, StationTime(1.4f)).Now(materials: 20f),
                B = Answer("Sell it to the dealer", "Paid in cash. The clanging goes on all day.", 30f, Comfort(0.92f)).Now(money: 3f),
            },
            new Entry
            {
                Id = "rival_bus", Name = "The rival bus", Kind = TradeOff, Icon = OccurrenceIcon.Travel,
                Story = "A bus company is after your passengers. Win them over with soft seats and lower fares, or look after freight instead?",
                A = Answer("Soft seats, lower fares", "The bus has wooden benches. You win.", 30f, Comfort(1.25f), Fares(0.9f)),
                B = Answer("Let the bus have some", "A few seats fewer, and happy freight customers.", 30f, FreightPay(1.17f), Seats(0.9f)),
            },
            new Entry
            {
                Id = "creaky_bridge", Name = "The creaky bridge", Kind = TradeOff, Icon = OccurrenceIcon.Repair,
                Story = "An old bridge slows every train. Pay for repairs, or let the rail board pay you to send only light freight over it?",
                A = Answer("Pay for the repairs", "The bridge stops creaking. The trains stop crawling.", 60f, Speed(1.13f)).Now(money: -4f),
                B = Answer("Run light freight", "The board pays up. The bridge creaks on.", 30f, CargoRoom(0.85f)).Now(money: 4f),
            },

            // ---- Trade-offs for a railway that has grown a little (long lines, standing orders)

            new Entry
            {
                Id = "more_steam", Name = "More steam!", Kind = TradeOff, Icon = OccurrenceIcon.Train,
                ManagerLevel = 3,
                Story = "The drivers found out how far the pressure needle can go. The mechanics have gone rather pale. What now?",
                A = Answer("Let the needle climb", "Whoosh! Something small fell off. Probably fine.", 30f, Speed(1.12f), Wear(1.4f)),
                B = Answer("Listen to the mechanics", "Calm engines, calm mechanics.", 40f, Wear(0.6f), Speed(0.96f)),
            },
            new Entry
            {
                Id = "night_shift", Name = "The night shift", Kind = TradeOff, Icon = OccurrenceIcon.Train,
                ManagerLevel = 3,
                Story = "Night crews could get tired engines back on the line sooner. The hammering would keep the passengers awake.",
                A = Answer("Hammer all night", "Short rests for the engines, none for the guests.", 30f, RestTime(0.5f), Comfort(0.9f)),
                B = Answer("Quiet, please", "Everyone sleeps well. The engines sleep longest.", 30f, Comfort(1.2f), RestTime(1.4f)),
            },
            new Entry
            {
                Id = "crew_picnic", Name = "The crew picnic", Kind = TradeOff, Icon = OccurrenceIcon.People,
                ManagerLevel = 3,
                Story = "The repair crews want a long picnic. The conductors promise to be extra charming if everybody may go.",
                A = Answer("Enjoy the picnic", "Charming conductors, unhurried repairs.", 30f, Fares(1.12f), RestTime(1.6f)),
                B = Answer("Pay for overtime", "The engines are ready early. The wages add up.", 30f, RestTime(0.4f), Income(0.96f)),
            },
            new Entry
            {
                Id = "eager_apprentices", Name = "Eager apprentices", Kind = TradeOff, Icon = OccurrenceIcon.Repair,
                ManagerLevel = 3,
                Story = "The apprentices want to tighten every bolt you own. The dispatcher would rather take extra jobs right now.",
                A = Answer("Let them tighten bolts", "Every bolt is tight. Some are very tight.", 30f, Wear(0.7f), Speed(0.95f)).Now(condition: 0.3f),
                B = Answer("Take the extra jobs", "Good money, tired engines.", 30f, Income(1.06f)).Now(condition: -0.15f),
            },
            new Entry
            {
                Id = "orders_or_bargains", Name = "Orders or bargains", Kind = TradeOff, Icon = OccurrenceIcon.Money,
                ManagerLevel = 4,
                Story = "The town clerks want their standing orders checked twice. The market shouts for anything you can bring. Who comes first?",
                A = Answer("Serve the clerks", "Every order is perfect, stamped and a bit late.", 40f, StandingOrders(2f), Speed(0.96f)),
                B = Answer("Sell to the market", "Quick sales. The clerks write stern letters.", 40f, Income(1.08f), StandingOrders(0.5f)),
            },

            // ---- Trade-offs between kinds of wagons

            new Entry
            {
                Id = "stone_or_porcelain", Name = "Stone or porcelain", Kind = TradeOff, Icon = OccurrenceIcon.Freight,
                Needs = new[] { WagonKind.HeavyFlatbed, WagonKind.Fullback, WagonKind.CarefulVan, WagonKind.Vault },
                Story = "A quarry needs rough, heavy hauling. A porcelain maker needs a gentle, slow ride. Both pay well, but not together.",
                A = Answer("Haul the stone", "Dust everywhere, even in the coaches.", 30f, FreightPay(1.2f, WagonKind.HeavyFlatbed, WagonKind.Fullback), Comfort(0.88f)),
                B = Answer("Carry the porcelain", "Not one cup broken. Not one record either.", 30f, FreightPay(1.4f, WagonKind.CarefulVan, WagonKind.Vault), Speed(0.94f)),
            },
            new Entry
            {
                Id = "dry_summer", Name = "A dry summer", Kind = TradeOff, Icon = OccurrenceIcon.Freight,
                Needs = new[] { WagonKind.LiquidTanker },
                Story = "The wells are low and the towns need water. The shops would still like their crates first. What goes to the front?",
                A = Answer("Tankers first", "The gardens turn green. The shops can wait.", 40f, FreightPay(1.3f, WagonKind.LiquidTanker), FreightPay(0.85f, WagonKind.Standard, WagonKind.Versatile)),
                B = Answer("Crates first", "Full shelves, thirsty flower beds.", 40f, FreightPay(1.25f, WagonKind.Standard, WagonKind.Versatile), TownGrowth(0.75f)),
            },
            new Entry
            {
                Id = "owls_and_larks", Name = "Owls and larks", Kind = TradeOff, Icon = OccurrenceIcon.Travel,
                Needs = new[] { WagonKind.Sleeper },
                Story = "Night travellers want silence. Morning commuters want trains at dawn, right past the sleepers. Whom do you please?",
                A = Answer("Please the owls", "Lights out, blinds down, not a sound.", 30f, Fares(1.2f, WagonKind.Sleeper), Fares(0.85f, WagonKind.Coach, WagonKind.MaxCapacity)),
                B = Answer("Please the larks", "Up at dawn! The sleepers send a complaint.", 30f, Fares(1.2f, WagonKind.Coach, WagonKind.MaxCapacity), Fares(0.8f, WagonKind.Sleeper)),
            },
            new Entry
            {
                Id = "the_duchess", Name = "The duchess travels", Kind = TradeOff, Icon = OccurrenceIcon.Star,
                Needs = new[] { WagonKind.Luxury },
                Story = "A duchess and her friends want your parlors, and lots of free space around them. The coach passengers are not amused.",
                A = Answer("Roll out the carpet", "Her Grace tips well. Her hats need their own seats.", 30f, LuxuryWagonPay(1.3f), Seats(0.92f)),
                B = Answer("Side with the coaches", "Cheers from the coaches, a cold stare from the parlor.", 30f, Fares(1.2f, WagonKind.Coach, WagonKind.MaxCapacity), LuxuryWagonPay(0.8f)),
            },
            new Entry
            {
                Id = "camera_club", Name = "The camera club", Kind = TradeOff, Icon = OccurrenceIcon.Travel,
                Needs = new[] { WagonKind.Tourist },
                Story = "The camera club will pay extra for your tourist wagons if every stop is long enough for a group picture.",
                A = Answer("Say cheese", "Lovely pictures. Someone blinked, so once more.", 30f, Fares(1.2f, WagonKind.Tourist), StationTime(1.6f)),
                B = Answer("No time for pictures", "The view goes by in a pretty blur.", 30f, Speed(1.12f), Fares(0.8f, WagonKind.Tourist)),
            },

            // ---- One answer is simply better: read the numbers

            new Entry
            {
                Id = "miracle_tonic", Name = "Miracle boiler tonic", Kind = ClearAnswer, Icon = OccurrenceIcon.Money,
                Story = "A man with a big moustache sells boiler tonic. One sip, he says, and your engines will fly. Do you buy it?",
                A = Answer("Buy the tonic", "It was peppermint tea. The engines smell nice.", 30f, Speed(1.03f)).Now(money: -6f),
                B = Answer("Politely decline", "He leaves in a hurry and forgets his toolbox.", 0f).Now(materials: 8f),
            },
            new Entry
            {
                Id = "lost_purse", Name = "The lost purse", Kind = ClearAnswer, Icon = OccurrenceIcon.People,
                Story = "A conductor found a fat purse under a seat. Nobody saw it. The owner's name is stitched inside. What do you do?",
                A = Answer("Keep the purse", "Word gets around. People ride with someone else.", 40f, Income(0.88f)).Now(money: 3f),
                B = Answer("Give it back", "The owner tells everyone about your honest railway.", 40f, Income(1.08f)),
            },
            new Entry
            {
                Id = "season_tickets", Name = "Season tickets", Kind = ClearAnswer, Icon = OccurrenceIcon.Works,
                Story = "The ticket machine is worn out. A new one costs money today. The old one is free, but it jams and eats tickets.",
                A = Answer("Buy the new machine", "Click, stamp, next please! It soon pays for itself.", 60f, Income(1.1f)).Now(money: -2f),
                B = Answer("Keep the old machine", "Crunch. There goes another ticket.", 60f, Income(0.95f), StationTime(1.4f)),
            },
            new Entry
            {
                Id = "mossy_shortcut", Name = "The mossy shortcut", Kind = ClearAnswer, Icon = OccurrenceIcon.Travel,
                Story = "A driver knows a secret shortcut through the woods. The signalman offers you green lights on the main line instead.",
                A = Answer("Take the shortcut", "Quicker, yes. There are branches in the wheels.", 30f, Speed(1.04f)).Now(condition: -0.15f),
                B = Answer("Stay on the main line", "Green lights all the way.", 30f, Speed(1.08f)),
            },
            new Entry
            {
                Id = "friendly_banker", Name = "The friendly banker", Kind = ClearAnswer, Icon = OccurrenceIcon.Money,
                Story = "A banker puts a big bag of money on your desk. He only wants a share of the income for the next hour. Deal?",
                A = Answer("Take the bag", "The bag is empty soon. His share is not.", 60f, Income(0.8f)).Now(money: 10f),
                B = Answer("Show him the door", "Your relieved crews hurry back to work, whistling.", 60f, Speed(1.05f)),
            },
            new Entry
            {
                Id = "circus_in_town", Name = "The circus is coming", Kind = ClearAnswer, Icon = OccurrenceIcon.Star,
                Story = "The circus wants a ride and pays the same either way. You can take the famous elephants or the brass band.",
                A = Answer("Take the elephants", "They are lovely. They are also everywhere.", 30f, Comfort(0.85f), StationTime(1.5f)).Now(money: 3f),
                B = Answer("Take the brass band", "Oompah all the way! The passengers sing along.", 30f, Comfort(1.1f)).Now(money: 3f),
            },

            // ---- Good news: two gifts for different railways

            new Entry
            {
                Id = "club_present", Name = "A present from the club", Kind = BothGood, Icon = OccurrenceIcon.Star,
                Story = "The railway club loves your trains and wants to give you something. Soft cushions, or stronger wagon springs?",
                A = Answer("Soft cushions", "Everybody sinks in and sighs.", 30f, Comfort(1.2f)),
                B = Answer("Stronger springs", "The freight wagons swallow a few crates more.", 30f, CargoRoom(1.2f)),
            },
            new Entry
            {
                Id = "bumper_harvest", Name = "A bumper harvest", Kind = BothGood, Icon = OccurrenceIcon.Freight,
                Story = "The farmers thank you for a record harvest. They can pay you a share, or feed every town along your lines.",
                A = Answer("Take your share", "Paid in coins, plus one very large pumpkin.", 0f).Now(money: 4f),
                B = Answer("Feed the towns", "Full bellies, busy hands, growing towns.", 60f, TownGrowth(1.5f)),
            },
            new Entry
            {
                Id = "retired_engineer", Name = "The retired engineer", Kind = BothGood, Icon = OccurrenceIcon.Repair,
                Story = "A famous engineer is bored at home and offers to help. Should she tune your engines or patch them up?",
                A = Answer("Tune the engines", "They purr. She purrs too.", 30f, Speed(1.1f)),
                B = Answer("Patch them up", "Good as new, and they stay that way for a while.", 40f, Wear(0.7f)).Now(condition: 0.3f),
            },
            new Entry
            {
                Id = "forgotten_shed", Name = "The forgotten shed", Kind = BothGood, Icon = OccurrenceIcon.Works,
                Story = "Behind the ivy stands an old shed, full of useful parts and old posters. What do you take home?",
                A = Answer("Take the parts", "Who leaves this much good steel lying around?", 0f).Now(materials: 20f),
                B = Answer("Hang up the posters", "See the world by train! People line up to pay.", 30f, Fares(1.15f)),
            },

            // ---- Bad luck: pick the smaller harm

            new Entry
            {
                Id = "leaves_on_the_line", Name = "Leaves on the line", Kind = BothBad, Icon = OccurrenceIcon.Travel,
                Story = "Autumn has dropped all its leaves on your tracks at once. Drive carefully, or sweep them up at every stop?",
                A = Answer("Drive carefully", "Slow and steady, with a crunch.", 20f, Speed(0.95f)),
                B = Answer("Sweep at every stop", "The drivers sweep. The leaves come back.", 20f, StationTime(2.2f)),
            },
            new Entry
            {
                Id = "mice_on_board", Name = "Mice on board", Kind = BothBad, Icon = OccurrenceIcon.People,
                Story = "A family of mice has moved in and will not leave this evening. Where should they stay until they find a new home?",
                A = Answer("In the coaches", "Squeak! Up go the feet of every passenger.", 20f, Comfort(0.88f)),
                B = Answer("In the freight wagons", "Nibbled crates, missing cheese, grumpy customers.", 20f, FreightPay(0.88f)),
            },
        };
    }
}
