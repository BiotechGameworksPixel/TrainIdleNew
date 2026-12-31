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
                    S("Money", Left + "Header + " + Left + "Info", "What you have, what all trains earn per minute, and how many lines you can have.", tab: "Lines"),
                    S("Your lines", "@shown | @needs | @line", "Open shows the line in the Fleet manager. Show puts its train on the strip.", Left + "List", tab: "Lines"),
                    S("Needs", "@needs/ButtonB", "This line has a problem. The button helps with it.",
                        Left + "List", "A line with a problem gets a button that helps.", "Lines"),
                    S("New line", Left + "Footer", "A new locomotive starts a new line.", tab: "Lines"),
                    S("Level", "Body/ManagerColumn/Header + Body/ManagerColumn/Bar", "Almost everything you do gives XP.", tab: "Manager"),
                    S("Next levels", "@level", "What they bring.", "Body/ManagerColumn/List", tab: "Manager"),
                    S("Welfare", Right + "Header + " + Right + "Bar", "Deliveries fill the bar. A higher Welfare opens stations and newer trains.", tab: "Region"),
                    S("New stations", "@newline", "A new station pays extra for a while.",
                        Right + "Bar", "A new station pays extra for a while. The bonus shows up here.", "Region"),
                };
                case WidgetPanelId.Shop: return new[]
                {
                    S("A locomotive", "@card | @swap | @research", "It pulls wagons up to its own tier. Hold the mouse on it to read what it is good at.", Left + "List", tab: "Locomotives"),
                    S("Price", "@card/BuyButton | @swap/BuyButton", "Buys it and starts a new line. The materials come from your storage.",
                        Left + "List", "The yellow button buys a locomotive and starts a new line.", "Locomotives"),
                    S("Swap", "@swap/OtherButton", "Puts it in front of the train on the strip instead of the old one.",
                        Left + "List", "Swap puts another locomotive in front of the train on the strip.", "Locomotives"),
                    S("Research", "@research/BuyButton", "You have to research this one first.",
                        Left + "List", "A blue button means that you have to research it first.", "Locomotives"),
                    S("Wagons", Left + "Header", "They go to this train, if it has a free slot.", tab: "Passenger"),
                    S("What it brings", "@wagon/Content/Note | @research/Content/Note", "How much more this train would earn, and the materials it costs.", Left + "List", tab: "Passenger"),
                    S("Comfort or crowds", "@wagon/Content/Stats | @research/Content/Stats", "Some towns pay for comfort, others for many seats. The Map shows which.", Left + "List", tab: "Passenger"),
                    S("Careful or bulk", "@wagon/Content/Stats | @research/Content/Stats", "The same for freight: some towns want care, others big loads.", Left + "List", tab: "Cargo"),
                    S("Special wagons", "@wagon | @research", "They fit in any free slot and help in their own way.", Left + "List", tab: "Special"),
                };
                case WidgetPanelId.Quests: return new[]
                {
                    S("Contracts", "@contract", "What to do and what it pays. Press Claim! when it is done.", Left + "List", "Contracts show up here. Press Claim! when one is done."),
                    S("Travel events", Right + "Header + " + Right + "Info", "Small things on the way. If you don't answer in time, the second answer counts."),
                };
                case WidgetPanelId.Settings: return new[]
                {
                    S("Pages", Left + "List", "Every change counts at once.", tab: "Window"),
                    S("Options", Right + "List", "Hold the mouse on one to read more about it.", tab: "Window"),
                };
                case WidgetPanelId.Inventory: return new[]
                {
                    S("Filter and sort", "Body/TrainsColumn/Filters + Body/TrainsColumn/Sorting", "Pick what you see and in which order. The arrow turns it around.", tab: "Trains and Wagons"),
                    S("Open train", "@stock/ButtonA", "Goes to its train in the Fleet manager.", "Body/TrainsColumn/List", tab: "Trains and Wagons"),
                    S("On the train", Left + "Header + " + Left + "Bar", "What the train on the strip carries. Past the mark it is overloaded.", tab: "Materials"),
                    S("Store", Left + "Footer", "Puts the materials in storage at the next stop. Auto-store does it at every stop.", tab: "Materials"),
                    S("Storage", Right + "Header + " + Right + "List", "Building and upgrading take their materials from here.", tab: "Materials"),
                };
                case WidgetPanelId.Route: return new[]
                {
                    S("Stations", Right + "List", "Add puts a station at the end of the new route."),
                    S("Ping-Pong or Loop", Left + "Footer/FooterButton_0", "There and back, or round and round."),
                    S("Apply Route", Left + "Footer/FooterButton_2", "Gives the route to the train. It needs two stops."),
                };
                case WidgetPanelId.Fleet: return new[]
                {
                    S("This line", Left + "Header + " + Left + "Info", "Everything here is about the train on the strip."),
                    S("Condition", Left + "Bar", "A worn train is slower. It rests at the end of its line until it is fresh."),
                    S("Needs you", "@needs", "This line has a problem. The button helps with it.",
                        Left + "List", "A problem of this line comes first in this list, with a button that helps."),
                    S("Bonuses", "@bonuses", "Green helps, red hurts. Hold the mouse on it to see where it comes from.", Left + "List", "What helps or hurts this line shows up here."),
                    S("Rest", "@rest", "The horn makes a rest shorter. Finish ends it for money.", Left + "List", "While the train rests you can end the rest here for money."),
                    S("Retire line", "@retire", "Sells the whole train. You can't undo it.", Left + "List"),
                    S("Parts", "@loco", "Every part of the train has its own level. Hold the mouse on it to see its upgrades.", Right + "List"),
                    S("Up and Tech", "@loco/UpButton + @loco/TechButton", "Up buys the next level. Tech has upgrades for every copy you own.", Right + "List"),
                    S("Shop", Right + "Footer/FooterButton_0", "More wagons for this train."),
                };
                case WidgetPanelId.Research: return new[]
                {
                    S("The board", "Body/TreeGrid", "Drag to move, scroll to zoom. Green boxes are researched.", tab: "Locomotives"),
                    S("A box", "@box", "Click one to see what it can do.", "Body/TreeGrid", tab: "Locomotives"),
                    S("Unknown models", "@unknown", "Research the one before it to see what it is.", "Body/TreeGrid", tab: "Locomotives"),
                    S("Research", Detail + "Footer", "Starts it. It goes on while the game is closed.", "Body/DetailColumn", tab: "Locomotives"),
                    S("Upgrades", "@upgrade", "They count for every copy you own.", Detail + "List", "Upgrades of a researched model are listed here. They count for every copy you own.", "Locomotives"),
                    S("Builds", "@path", "Choose what your railway is good at.", "Body/DetailColumn", tab: "Builds"),
                    S("Build points", "Status", "Every rank costs one. Some big models and milestones give them.", tab: "Builds"),
                    S("Change the build", "@reset", "Gives all points back for a price.", "Body/DetailColumn", "Once you have spent points you can take them back here for a price.", "Builds"),
                };
                case WidgetPanelId.Map: return new[]
                {
                    S("The map", "Body/MapView/Viewport", "Scroll to zoom, drag to move."),
                    S("Which line", "Body/MapView/LineArrows", "The train whose route you see and change."),
                    S("A town", "@town", "Hold the mouse on a town to see what it wants and how well this train fits.", "Body/MapView/Viewport"),
                    S("Opening towns", "@locked", "Click a town with a price to open it. Others need Welfare or a contract.", "Body/MapView/Viewport", "Towns next to yours show what they need to open."),
                    S("Making a route", "Body/MapView/Viewport", "Press New route or click a town. Then click towns in the order the train should visit them."),
                    S("One run", Plan + "Estimate", "How long it takes, what it earns and how much that is per minute. The best route has the highest efficiency.", "Body/PlanColumn"),
                    S("Stops", Plan + "List", "Click a stop to drive through it, or a grey one to stop there."),
                    S("Ping-Pong and Loop", Plan + "RouteMode", "There and back, or round and round.", "Body/PlanColumn", "Once there is a route you choose here: there and back, or round and round."),
                    S("New route", Plan + "Footer", "Starts a new route. Apply then gives it to the train."),
                };
                default: return null;
            }
        }
    }
}
