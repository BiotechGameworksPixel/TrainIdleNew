using System.Collections.Generic;
using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEditor;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// What the windows' tours start with (Data/Tours). An asset that is there already is left alone: edit the steps in it.
    /// To get one of these texts back, delete the asset and run TrainIdle ▸ UI ▸ Add Missing Tours.
    /// </summary>
    public static class UiTourContent
    {
        public const string Folder = "Assets/_Project/Data/Tours";

        private const string Left = "Body/LeftColumn/", Right = "Body/RightColumn/", Detail = "Body/DetailColumn/", Plan = "Body/PlanColumn/";

        public static string PathFor(WidgetPanelId id) => $"{Folder}/Tour_{id}.asset";

        [MenuItem("TrainIdle/UI/Add Missing Tours")]
        public static void AddMissing() => EnsureAll();

        public static int EnsureAll()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Project/Data", "Tours");
            int made = 0;
            foreach (WidgetPanelId id in System.Enum.GetValues(typeof(WidgetPanelId)))
            {
                UiTourStep[] steps = StepsFor(id);
                if (steps == null || AssetDatabase.LoadAssetAtPath<UiTourDef>(PathFor(id)) != null) continue;
                UiTourDef tour = UnityEngine.ScriptableObject.CreateInstance<UiTourDef>();
                tour.steps = new List<UiTourStep>(steps);
                AssetDatabase.CreateAsset(tour, PathFor(id));
                made++;
            }
            if (made > 0) AssetDatabase.SaveAssets();
            return made;
        }

        /// <summary>The tour asset of a window, made if it is missing. Null for windows without one.</summary>
        public static UiTourDef For(WidgetPanelId id)
        {
            if (StepsFor(id) == null) return null;
            if (AssetDatabase.LoadAssetAtPath<UiTourDef>(PathFor(id)) == null) EnsureAll();
            return AssetDatabase.LoadAssetAtPath<UiTourDef>(PathFor(id));
        }

        private static UiTourStep S(string title, string target, string text, string elsewhere = "", string textElsewhere = "", string tab = "") =>
            new UiTourStep { title = title, target = target, text = text, elsewhere = elsewhere, textElsewhere = textElsewhere, tab = tab };

        private static UiTourStep[] StepsFor(WidgetPanelId id)
        {
            switch (id)
            {
                case WidgetPanelId.Profile: return new[]
                {
                    S("You", Left + "Header", "Your title and your Manager level.", tab: "Lines"),
                    S("Money", Left + "Info", "What you have now, what all your trains earn per minute with the cost of Auto-Repair taken off, everything you earned so far, and how many train lines you have and can have.", tab: "Lines"),
                    S("Your lines", "@shown | @needs | @line", "What the line earns per minute, and what it needs or what the train is doing.", Left + "List", tab: "Lines"),
                    S("Open", "@shown/ButtonA | @needs/ButtonA | @line/ButtonA", "Shows this line in the Fleet manager, with every part of its train.", Left + "List", tab: "Lines"),
                    S("Needs", "@needs/ButtonB", "Something about this line could be better. The text says what, and this button helps with it.",
                        Left + "List", "When a line has a problem, it says Needs and gets a button that helps, for example with its route or its hold.", "Lines"),
                    S("Show", "@line/ButtonB", "Puts that train on the strip. The console and the other windows then work with it too.",
                        Left + "List", "Other lines without a problem have a Show button. It puts that train on the strip.", "Lines"),
                    S("New line", Left + "Footer", "Goes to the locomotives in the Shop. Every new one starts a line of its own, as long as you may have more.", tab: "Lines"),
                    S("Your Manager", "Body/ManagerColumn/Header + Body/ManagerColumn/Info", "Your title and level, your train lines and your research slots.", tab: "Manager"),
                    S("XP", "Body/ManagerColumn/Bar", "Trips, deliveries, contracts, research, new trains and growing towns all give XP.", tab: "Manager"),
                    S("Next levels", "@level", "What the next level brings, and the XP it takes.", "Body/ManagerColumn/List", tab: "Manager"),
                    S("Where XP came from", "@xp", "All your XP so far, by what gave it.", "Body/ManagerColumn/List", "Once you have some XP, the last line here says where it came from.", "Manager"),
                    S("Welfare and Rail", Right + "Header", "Welfare is how well the region is doing. Rail rises with it. Both open the way for newer locomotives, and some tracks need Rail too.", tab: "Region"),
                    S("Freight", Right + "Bar", "Everything your trains deliver in the region counts here. When the bar is full, Welfare goes up a level.", tab: "Region"),
                    S("Next unlock", Right + "Info", "Stations that open for free when Welfare is high enough. On the Map you can also pay to open the ones next to yours.", tab: "Region"),
                    S("New stations", "@newline", "Deliveries to a station you opened lately pay extra. The bonus gets smaller until the time is up.",
                        Right + "List", "Deliveries to a newly opened station pay extra for a while. The bonus and its time will show up here.", "Region"),
                };
                case WidgetPanelId.Shop: return new[]
                {
                    S("Tabs", "Tabs", "Locomotives, wagons for passengers, wagons for cargo, and special wagons.", tab: "Locomotives"),
                    S("Train lines", Left + "Header", "How many train lines you have and can have, and which train Swap is for. That is the one on the strip.", tab: "Locomotives"),
                    S("A card", "@card | @swap | @research", "The short version of a model. Hold the mouse on a card for a second to read the rest.", Left + "List", tab: "Locomotives"),
                    S("Tier, speed, wagons", "@card/Content/Stats | @swap/Content/Stats | @research/Content/Stats", "A locomotive pulls wagons of its own tier and older ones. Speed makes trips shorter. Below it is how many wagons it can pull.", Left + "List", tab: "Locomotives"),
                    S("Materials", "@card/Content/Note | @swap/Content/Note | @research/Content/Note", "What it costs besides money, or what is still in the way. Materials are taken from your Universal Storage.", Left + "List", tab: "Locomotives"),
                    S("Price", "@card/BuyButton | @swap/BuyButton", "Buys the locomotive and starts a new train line with it. It needs a route and wagons next. The button is grey while something is missing.",
                        Left + "List", "The price is on a yellow button. Buying a locomotive starts a new train line with it.", "Locomotives"),
                    S("Swap", "@swap/OtherButton", "Puts this locomotive in front of the train on the strip. The old one is traded in. The route and the wagons that fit stay.",
                        Left + "List", "Other locomotives you can build also have a Swap button. It puts that one in front of the train on the strip and trades in the old one.", "Locomotives"),
                    S("Research", "@research/BuyButton", "You can't build this model yet. The button shows it in the tech tree.",
                        Left + "List", "Models you can research next have a blue Research button here. It shows them in the tech tree.", "Locomotives"),
                    S("Slots", Left + "Header", "Wagons go to the train named here. You see how many of its slots are used and the newest tier it can pull.", tab: "Passenger"),
                    S("Seats and comfort", "@wagon/Content/Stats | @research/Content/Stats", "Seats are how many people fit in. Comfort makes them pay more. Some towns want seats, others want comfort.", Left + "List", tab: "Passenger"),
                    S("What it brings", "@wagon/Content/Note | @research/Content/Note", "What your line would earn more or less with this wagon, what it costs besides money, and what is special about it.", Left + "List", tab: "Passenger"),
                    S("Cargo and care", "@wagon/Content/Stats | @research/Content/Stats", "Cargo is how much fits in. Care pays in towns with delicate freight. Towns that want bulk don't mind.", Left + "List", tab: "Cargo"),
                    S("Special wagons", "@wagon | @research", "They help in another way, like more Manager XP or making materials on the trip. They fit in any free slot.", Left + "List", tab: "Special"),
                };
                case WidgetPanelId.Quests: return new[]
                {
                    S("Contracts", Left + "Info", "Your Manager level and how many contracts you have finished. Every contract also gives Manager XP."),
                    S("One contract", "@contract", "What you have to do, how far you are, and what it pays.", Left + "List", "Open contracts are listed here, with what you have to do and what they pay."),
                    S("Claim", "@contract/ButtonA", "How much is done. When it says Claim!, press it to get the reward.", Left + "List", "A finished contract has a Claim! button. Press it to get the reward."),
                    S("Claim all", Left + "Footer", "Gets the rewards of all finished contracts at once.", Left + "List", "When more than one contract is finished, a button down here claims them all."),
                    S("Travel events", Right + "Header + " + Right + "Info", "Small things that happen while a train travels. They only come up while the game is open."),
                    S("Time to answer", Right + "Bar", "How long you have. If you don't answer, the second answer counts.", Right + "Info", "During an event a bar here shows how long you have. If you don't answer, the second answer counts."),
                    S("Two answers", Right + "Footer", "Pick one. A price on a button is paid at once.", Right + "Info", "An event has two answers, as buttons down here. A price on a button is paid at once."),
                    S("Decisions", "Body/RightColumn", "Bigger decisions for the whole railway open a window of their own. An orange Decide! button waits over the train strip until you answer. There is no hurry."),
                };
                case WidgetPanelId.Settings: return new[]
                {
                    S("Pages", Left + "List", "Pick a page here. Every change counts at once and is saved.", tab: "Window"),
                    S("Options", Right + "List", "Hold the mouse on an option for a second to read more about it.", tab: "Window"),
                    S("Window", Right + "List", "How the widget sits on your desktop: on top, locked, hidden, with a tray icon, on which monitor. Corner map leaves only the map in a corner of the screen.", tab: "Window"),
                    S("Panels", Right + "List", "How windows like this one open and close. You can drag them by the header. If one gets lost, Reset puts them all back.", tab: "Panels"),
                    S("Size and position", Right + "List", "How big and how wide the widget is, and how far above the taskbar it stands.", tab: "Size and position"),
                    S("Look", Right + "List", "How see-through the widget is, how close you see the train, how high the sky goes, and day, night and weather. None of it changes what you earn.", tab: "Look"),
                    S("Notifications", Right + "List", "Which messages you get, whether decisions pop up, and hours when it stays quiet.", tab: "Notifications"),
                    S("Performance", Right + "List", "Pictures per second while you use the widget and while you don't. Fewer save power. Your trains work the same.", tab: "Performance"),
                    S("Audio", Right + "List", "How loud everything is, and when it should be silent.", tab: "Audio"),
                    S("Game", Right + "List", "How big numbers are written and how often the game saves. The last line says how long your trains keep working while the game is closed.", tab: "Game"),
                    S("Hotkeys", Right + "List", "Keys that work even while another app is in front, for example to hide the widget.", tab: "Hotkeys"),
                    S("Controls", Right + "List", "Keys for the windows and the horn. Press Change, then the new key.", tab: "Controls"),
                    S("Saves", Right + "List", "Three games side by side. Below them are backups you can go back to.", tab: "Saves"),
                };
                case WidgetPanelId.Inventory: return new[]
                {
                    S("Tabs", "Tabs", "Trains and Wagons is everything you own on the rails. Materials is what is in the cargo hold and in storage.", tab: "Trains and Wagons"),
                    S("What you own", "Body/TrainsColumn/Header", "All locomotives and wagons, on all your trains together.", tab: "Trains and Wagons"),
                    S("Filter", "Body/TrainsColumn/Filters", "Picks what the list shows. The numbers say how many you own.", tab: "Trains and Wagons"),
                    S("Sort", "Body/TrainsColumn/Sorting/Order + Body/TrainsColumn/Sorting/Sort", "Click the button to sort by train, tier, level or name. The arrow turns the order around.", tab: "Trains and Wagons"),
                    S("One of them", "@stock", "Its level and the highest one it can reach, the train it is on, its tier, and what it pulls or carries.", "Body/TrainsColumn/List", tab: "Trains and Wagons"),
                    S("Open train", "@stock/ButtonA", "Goes to that train's window, where you upgrade it or sell a wagon.", "Body/TrainsColumn/List", tab: "Trains and Wagons"),
                    S("Cargo hold", Left + "Header + " + Left + "Info", "What the train on the strip carries. Deliveries are for the towns, materials are for you.", tab: "Materials"),
                    S("Weight", Left + "Bar", "Deliveries first, then materials. Past the mark the train is overloaded.", tab: "Materials"),
                    S("Store", "@material/ButtonA", "Moves this material into the Universal Storage. That works while the train stands at a station.",
                        Left + "List", "Everything in the hold is listed here. Materials get a Store button that moves them into the Universal Storage at a station.", "Materials"),
                    S("Store all", Left + "Footer/FooterButton_0", "Stores all materials of this train. On the way, it does that at the next stop.", tab: "Materials"),
                    S("Auto-store", Left + "Footer/FooterButton_1", "Stores the materials at every stop by itself.", tab: "Materials"),
                    S("Universal Storage", Right + "Header + " + Right + "List", "One storage for all stations. Building and upgrading take their materials from here. Every train with a route slowly collects some too.", tab: "Materials"),
                    S("Load", "@storage/ButtonA", "Puts one piece on the train while it stands at a station.",
                        Right + "List", "Each stored material has a button that puts one piece on the train while it stands at a station.", "Materials"),
                };
                case WidgetPanelId.Route: return new[]
                {
                    S("Two routes", Left + "Header + " + Left + "Info", "The route the train drives now, and the new one you are making."),
                    S("Stations", Right + "List", "Add puts a station at the end of the new route. Locked ones say what they need."),
                    S("New route", Left + "List", "The stops in the order the train visits them. Remove takes one out."),
                    S("Ping-Pong or Loop", Left + "Footer/FooterButton_0", "There and back, or round and round. Click to change it."),
                    S("Clear", Left + "Footer/FooterButton_1", "Takes all stops out of the new route."),
                    S("Apply Route", Left + "Footer/FooterButton_2", "Gives the new route to the train. It needs two stops."),
                };
                case WidgetPanelId.Fleet: return new[]
                {
                    S("The line you look at", Left + "Header + " + Left + "Info", "Everything here is about the train on the strip: what it is doing, what it earns, its stations and its room. The arrows on the console go to your other lines, and this window follows."),
                    S("Condition", Left + "Bar", "Driving wears the train, and a worn train is slower. It never gets worse than the mark on the bar."),
                    S("Needs you", "@needs", "Something about this line could be better. The text says what, and the button helps with it.",
                        Left + "List", "When this line has a problem, it comes first in this list, with a button that helps. Another line with a problem gets a button at the bottom."),
                    S("Bonuses", "@bonuses", "What makes this line better, in green, and what holds it back, in red: stations, builds, events, wear and busy towns.", Left + "List"),
                    S("Stops at stations", "@stops", "At each stop people get on and off and freight is moved. Blow the horn on the console to make everybody hurry.",
                        Left + "List", "At each stop people get on and off and freight is moved. The horn on the console makes that faster."),
                    S("Rest", "@rest", "At the end of its line a worn train rests until it is fresh. That is free. The horn cuts a rest short once, and Finish ends it for money.", Left + "List"),
                    S("Check-Up", "@checkup", "For a while the train drives faster and wears less.", Left + "List"),
                    S("Auto-Repair", "@autorepair", "Makes every rest shorter for a small fee. Your Manager unlocks it.", Left + "List"),
                    S("Retire line", "@retire", "Sells the whole train and frees its line for another one. You can't undo it.", Left + "List"),
                    S("Locomotive", "@loco", "Each part of the train has a box: its level, its upgrades and what they do, and what the next level brings.", Right + "List"),
                    S("Up", "@loco/UpButton", "Buys the next level. Higher levels also take materials from your storage.", Right + "List"),
                    S("Tech", "@loco/TechButton", "Shows this model in the tech tree. Upgrades from there count for every copy you own.", Right + "List"),
                    S("Wagons", "@wagon", "Wagons have levels too. Most get more seats or room for cargo, special ones a stronger effect. Bonuses for this kind of wagon are listed here as well.",
                        Right + "List", "Wagons you buy show up here, each in a box of its own."),
                    S("Sell a wagon", "@wagon/SellButton", "Takes the wagon off and gives part of its price back. It asks once more before it sells.",
                        Right + "List", "Each wagon has a Sell button. It gives part of the price back."),
                    S("Shop", Right + "Footer/FooterButton_0", "To buy wagons for this train. It is orange while a slot is free."),
                    S("Tech Tree", Right + "Footer/FooterButton_1", "New models and upgrades are researched there."),
                };
                case WidgetPanelId.Research: return new[]
                {
                    S("Trees", "Tabs", "One tab each for locomotives, passenger wagons, cargo wagons and builds.", tab: "Locomotives"),
                    S("Research slots", "Status", "How many projects run and how many can run at once. They go on while the game is closed.", tab: "Locomotives"),
                    S("The board", "Body/TreeGrid", "Newer tiers are further down. Hold the left or middle mouse button and drag to move. A solid line means you need that model first, a dashed one that one of several is enough.", tab: "Locomotives"),
                    S("Zoom", "Body/TreeGrid/ZoomInButton + Body/TreeGrid/ZoomOutButton", "Closer and further away. The mouse wheel does the same. Far away the boxes show only a picture. Hold the mouse on one to read its name.", tab: "Locomotives"),
                    S("A box", "@box", "One model, with what it costs and how long it takes. Green is researched. Click a box to see more.", "Body/TreeGrid", tab: "Locomotives"),
                    S("Unknown models", "@unknown", "Black boxes stay a secret until you research a model connected to them.", "Body/TreeGrid", tab: "Locomotives"),
                    S("Details", Detail + "Header + " + Detail + "Info", "What the picked model can do: its tier, speed, slots, level cap and price.", "Body/DetailColumn", tab: "Locomotives"),
                    S("What it needs", "@requirement", "Everything that must be done first. A tick means you have it.", Detail + "List", "What must be done before you can research a model is listed here.", "Locomotives"),
                    S("Upgrades", "@upgrade", "Better parts for this model, for every copy you own. They take a research slot too.", Detail + "List", "Upgrades of a model are listed here. They count for every copy you own.", "Locomotives"),
                    S("Research", Detail + "Footer", "Starts the research. Once it is done, this button takes you to the Shop to build the model.", "Body/DetailColumn", tab: "Locomotives"),
                    S("Builds", "Body/TreeGrid", "Here you choose what your railway is good at. There are four paths with five ranks each. Higher ranks open that path's later models and make its trains better.", tab: "Builds"),
                    S("Build points", "Status", "A rank costs one point. Points come with some big models and milestones in the Locomotives tree. There are never enough for everything.", tab: "Builds"),
                    S("The paths", "@path", "What the path is about and how many of its ranks you have.", "Body/DetailColumn", tab: "Builds"),
                    S("Change the build", "@reset", "Gives all points back for a price. Models you researched stay.", "Body/DetailColumn", "Once you have spent points, a button here gives them all back for a price. Models you researched stay.", "Builds"),
                };
                case WidgetPanelId.Map: return new[]
                {
                    S("Which line", "Body/MapView/LineArrows", "The train whose route you see and change. The arrows go to your other lines."),
                    S("The map", "Body/MapView/Viewport", "Scroll to zoom and drag to move. The route of the line is marked, and your trains drive along it."),
                    S("Zoom", "Body/MapView/ZoomInButton + Body/MapView/ZoomOutButton + Body/MapView/FitButton", "Closer, further away, and the whole world."),
                    S("Regions", "Body/MapView/RegionArrows", "The region you are looking at. The arrows go to the others. Those marked later can't be played yet."),
                    S("A town", "@town", "Hold the mouse on a town to see what it wants and how well this train fits. It pays extra for the things it asks for.", "Body/MapView/Viewport"),
                    S("Opening towns", "@locked", "Click a town with a price to pay and open it. Others open with Welfare or a contract.", "Body/MapView/Viewport", "Towns next to yours show what they need to open. Click one with a price to pay for it."),
                    S("Sectors", "Body/MapView/Viewport", "The region has sectors with borders and names. Each has towns that want different things, so a good line often crosses more than one."),
                    S("Making a route", "Body/MapView/Viewport", "Click towns in the order the train should visit them. The towns on the way are filled in by themselves."),
                    S("The route", Plan + "Header + " + Plan + "Info", "What the line earns per minute, how long a round takes and how much it rests. For a new route you also see what changes."),
                    S("Stops", Plan + "List", "The train stops at numbered towns and drives through grey ones. Click a grey one to stop there, or a stop to drive through. The ends always stop."),
                    S("Ping-Pong and Loop", Plan + "RouteMode", "There and back, or round and round. You can change only this and keep the stops.", "Body/PlanColumn", "Once there is a route you choose here: there and back, or round and round."),
                    S("Cancel, Clear, Apply", Plan + "Footer", "Cancel keeps the old route. Clear starts the new one again. Apply gives it to the train.",
                        "Body/PlanColumn", "While you make a new route there are three buttons down here. Cancel keeps the old route, Clear starts again, Apply gives it to the train."),
                };
                default: return null;
            }
        }
    }
}
