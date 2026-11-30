using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TrainIdle.Core;
using TrainIdle.Data;
using TrainIdle.Game;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// Phase 2 Economy &amp; Progression Curve Simulator (UI Toolkit EditorWindow).
    /// Evaluates per-level upgrade costs, gross/wear/net income per minute, payback time,
    /// simulates time-to-first-upgrade-wall, and exports CSV for spreadsheets.
    /// </summary>
    public sealed class EconomyBalanceWindow : EditorWindow
    {
        private const string BalancePath = "Assets/_Project/Data/GameBalance.asset";
        private const string DatabasePath = "Assets/_Project/Data/DefinitionDatabase.asset";

        private ObjectField balanceField;
        private ObjectField locoField;
        private ObjectField wagon1Field;
        private ObjectField wagon2Field;
        private ObjectField wagon3Field;
        private ObjectField trackField;
        private Toggle autoRepairToggle;

        private VisualElement tableContainer;
        private Label simSummaryLabel;

        [MenuItem("TrainIdle/Balance/Economy & Curve Simulator")]
        public static void Open()
        {
            EconomyBalanceWindow wnd = GetWindow<EconomyBalanceWindow>();
            wnd.titleContent = new GUIContent("TrainIdle Balance");
            wnd.minSize = new Vector2(760f, 520f);
            wnd.Show();
        }

        public void CreateGUI()
        {
            VisualElement root = rootVisualElement;
            root.style.paddingLeft = 12;
            root.style.paddingRight = 12;
            root.style.paddingTop = 10;
            root.style.paddingBottom = 10;

            Label title = new Label("Train Idle — Economy, Wear & Upgrade Wall Simulator")
            {
                style =
                {
                    fontSize = 15,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    marginBottom = 8
                }
            };
            root.Add(title);

            GameBalance defaultBal = AssetDatabase.LoadAssetAtPath<GameBalance>(BalancePath);
            DefinitionDatabase db = AssetDatabase.LoadAssetAtPath<DefinitionDatabase>(DatabasePath);
            TrackDef defaultTrack = null;
            if (db != null)
            {
                foreach (TrackDef t in db.All<TrackDef>()) { defaultTrack = t; break; }
            }

            // Configuration panel
            VisualElement configBox = new VisualElement
            {
                style =
                {
                    backgroundColor = new Color(0.18f, 0.19f, 0.22f, 0.65f),
                    paddingLeft = 10,
                    paddingRight = 10,
                    paddingTop = 8,
                    paddingBottom = 8,
                    marginBottom = 10,
                    borderTopLeftRadius = 4,
                    borderTopRightRadius = 4,
                    borderBottomLeftRadius = 4,
                    borderBottomRightRadius = 4
                }
            };
            root.Add(configBox);

            balanceField = MakeObjectField<GameBalance>("Game Balance", defaultBal);
            locoField = MakeObjectField<LocomotiveDef>("Locomotive", defaultBal != null ? defaultBal.starterLocomotive : null);
            wagon1Field = MakeObjectField<WagonDef>("Wagon Slot 1",
                defaultBal != null && defaultBal.starterWagons.Count > 0 ? defaultBal.starterWagons[0] : null);
            wagon2Field = MakeObjectField<WagonDef>("Wagon Slot 2",
                defaultBal != null && defaultBal.starterWagons.Count > 1 ? defaultBal.starterWagons[1] : null);
            wagon3Field = MakeObjectField<WagonDef>("Wagon Slot 3 (Optional)", null);
            trackField = MakeObjectField<TrackDef>("Benchmark Track", defaultTrack);

            autoRepairToggle = new Toggle("Auto-Repair (unlocked) in Playthrough Sim") { value = true };

            configBox.Add(balanceField);
            configBox.Add(locoField);
            configBox.Add(wagon1Field);
            configBox.Add(wagon2Field);
            configBox.Add(wagon3Field);
            configBox.Add(trackField);
            configBox.Add(autoRepairToggle);

            // Action buttons row
            VisualElement btnRow = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    marginTop = 8
                }
            };

            Button refreshBtn = new Button(RebuildReport) { text = "Recalculate Curves" };
            refreshBtn.style.flexGrow = 1;
            refreshBtn.style.height = 26;

            Button simBtn = new Button(RunHeadlessWallSimulation) { text = "Simulate Playthrough to Set Wall" };
            simBtn.style.flexGrow = 1;
            simBtn.style.height = 26;
            simBtn.style.marginLeft = 6;

            Button csvBtn = new Button(ExportCsv) { text = "Export CSV..." };
            csvBtn.style.width = 130;
            csvBtn.style.height = 26;
            csvBtn.style.marginLeft = 6;

            btnRow.Add(refreshBtn);
            btnRow.Add(simBtn);
            btnRow.Add(csvBtn);
            configBox.Add(btnRow);

            // Simulation readout box
            simSummaryLabel = new Label("Click 'Simulate Playthrough to Set Wall' to measure minutes-to-cap, repair ratio, and welfare.")
            {
                style =
                {
                    backgroundColor = new Color(0.14f, 0.22f, 0.18f, 0.7f),
                    paddingLeft = 10,
                    paddingRight = 10,
                    paddingTop = 8,
                    paddingBottom = 8,
                    marginBottom = 10,
                    whiteSpace = WhiteSpace.Normal
                }
            };
            root.Add(simSummaryLabel);

            // Curve table scroll view
            ScrollView scroll = new ScrollView(ScrollViewMode.Vertical) { style = { flexGrow = 1 } };
            tableContainer = new VisualElement();
            scroll.Add(tableContainer);
            root.Add(scroll);

            RebuildReport();
        }

        private ObjectField MakeObjectField<T>(string label, T initial) where T : Object
        {
            ObjectField field = new ObjectField(label)
            {
                objectType = typeof(T),
                allowSceneObjects = false,
                value = initial
            };
            field.RegisterValueChangedCallback(_ => RebuildReport());
            return field;
        }

        private struct CurveRow
        {
            public int Level;
            public double StepUpgradeCost;
            public double InvestedTotal;
            public float MaxSpeed;
            public double LegSeconds;
            public double GrossPerMin;
            public double WearPerMin;
            public double NetPerMin;
            public double PaybackMinutes;
        }

        private List<CurveRow> EvaluateCurveRows(out string warning)
        {
            warning = null;
            List<CurveRow> rows = new List<CurveRow>();

            GameBalance bal = balanceField.value as GameBalance;
            LocomotiveDef loco = locoField.value as LocomotiveDef;
            TrackDef track = trackField.value as TrackDef;

            if (bal == null || loco == null || track == null)
            {
                warning = "Assign GameBalance, Locomotive, and Benchmark Track above.";
                return rows;
            }

            List<WagonDef> wagons = GatherSelectedWagons();
            int cap = loco.Set != null ? loco.Set.UpgradeLimit : bal.defaultUpgradeLimit;

            double invested = loco.CraftMoney;
            foreach (WagonDef w in wagons) invested += w.CraftMoney;

            for (int lv = 0; lv <= cap; lv++)
            {
                List<WagonState> states = new List<WagonState>(wagons.Count);
                foreach (WagonDef w in wagons)
                {
                    int wCap = w.Set != null ? w.Set.UpgradeLimit : cap;
                    states.Add(new WagonState { defId = w.Id, level = Mathf.Min(lv, wCap) });
                }

                TrainStats stats = TrainStats.Calculate(loco, lv, wagons, states, bal);
                TravelProfile profile = new TravelProfile(track.Length, stats.MaxSpeed, stats.Acceleration);
                double legCycleTime = profile.TotalTime + bal.dockSeconds;

                // Evaluate single-leg payout using the same formula as FleetManager
                FleetManager evaluator = new FleetManager(null, bal, null, new Wallet());
                double legPayout = evaluator.CalculateTripIncome(stats, track.Length, track.StationB, track.Scenic).ToDouble();
                double tripsPerMin = legCycleTime > 1e-6 ? 60d / legCycleTime : 0d;
                double grossMin = legPayout * tripsPerMin + stats.PassiveIncomePerSecond * stats.MoneyMultiplier * 60d;

                double wearPerMin = track.Length * bal.wearPerDistanceUnit * stats.MaintenanceRate * tripsPerMin;
                double fullRepair = bal.baseRepairFee + invested * bal.repairCostPerInvestedMoney;
                double wearCostMin = fullRepair * wearPerMin * (autoRepairToggle.value ? bal.autoRepairCostMultiplier : 1f);
                double netMin = grossMin - wearCostMin;

                double nextStepCost = 0d;
                if (lv < cap)
                {
                    nextStepCost += loco.UpgradeCost.MoneyCostAt(lv).ToDouble();
                    foreach (WagonDef w in wagons)
                    {
                        int wCap = w.Set != null ? w.Set.UpgradeLimit : cap;
                        if (lv < wCap) nextStepCost += w.UpgradeCost.MoneyCostAt(lv).ToDouble();
                    }
                }

                double payback = (lv < cap && netMin > 1e-6) ? nextStepCost / netMin : 0d;

                rows.Add(new CurveRow
                {
                    Level = lv,
                    StepUpgradeCost = nextStepCost,
                    InvestedTotal = invested,
                    MaxSpeed = stats.MaxSpeed,
                    LegSeconds = legCycleTime,
                    GrossPerMin = grossMin,
                    WearPerMin = wearCostMin,
                    NetPerMin = netMin,
                    PaybackMinutes = payback
                });

                invested += nextStepCost;
            }

            return rows;
        }

        private List<WagonDef> GatherSelectedWagons()
        {
            List<WagonDef> list = new List<WagonDef>();
            if (wagon1Field.value is WagonDef w1) list.Add(w1);
            if (wagon2Field.value is WagonDef w2) list.Add(w2);
            if (wagon3Field.value is WagonDef w3) list.Add(w3);
            return list;
        }

        private void RebuildReport()
        {
            if (tableContainer == null) return;
            tableContainer.Clear();

            List<CurveRow> rows = EvaluateCurveRows(out string warning);
            if (!string.IsNullOrEmpty(warning))
            {
                tableContainer.Add(new Label(warning));
                return;
            }

            tableContainer.Add(MakeTableRow(isHeader: true,
                "Level", "Invested", "Next Lv Cost", "Speed", "Leg+Dock", "Gross/m", "Wear/m", "Net/m", "Payback"));

            for (int i = 0; i < rows.Count; i++)
            {
                CurveRow r = rows[i];
                bool isWall = i == rows.Count - 1;
                tableContainer.Add(MakeTableRow(isHeader: false,
                    isWall ? $"Lv.{r.Level} (WALL)" : $"Lv.{r.Level}",
                    $"${r.InvestedTotal:F0}",
                    isWall ? "SET CAP" : $"${r.StepUpgradeCost:F0}",
                    $"{r.MaxSpeed:F1} u/s",
                    $"{r.LegSeconds:F1}s",
                    $"+${r.GrossPerMin:F1}",
                    $"-${r.WearPerMin:F1}",
                    $"+${r.NetPerMin:F1}",
                    isWall ? "—" : $"{r.PaybackMinutes:F2} min"));
            }
        }

        private static VisualElement MakeTableRow(bool isHeader, params string[] cols)
        {
            VisualElement row = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    paddingTop = 4,
                    paddingBottom = 4,
                    paddingLeft = 6,
                    paddingRight = 6,
                    borderBottomWidth = 1,
                    borderBottomColor = new Color(1f, 1f, 1f, 0.08f),
                    backgroundColor = isHeader ? new Color(0.22f, 0.25f, 0.30f, 0.9f) : Color.clear
                }
            };

            for (int i = 0; i < cols.Length; i++)
            {
                Label cell = new Label(cols[i])
                {
                    style =
                    {
                        flexGrow = 1,
                        flexBasis = 0,
                        unityFontStyleAndWeight = isHeader ? FontStyle.Bold : FontStyle.Normal,
                        fontSize = 11
                    }
                };
                row.Add(cell);
            }
            return row;
        }

        private void RunHeadlessWallSimulation()
        {
            if (EditorApplication.isPlaying)
            {
                simSummaryLabel.text = "Stop Play Mode before running the headless playthrough simulator (so live EventBus listeners are untouched).";
                return;
            }

            GameBalance bal = balanceField.value as GameBalance;
            LocomotiveDef loco = locoField.value as LocomotiveDef;
            TrackDef track = trackField.value as TrackDef;
            DefinitionDatabase db = AssetDatabase.LoadAssetAtPath<DefinitionDatabase>(DatabasePath);

            if (bal == null || loco == null || track == null || db == null)
            {
                simSummaryLabel.text = "Missing GameBalance, DefinitionDatabase, Locomotive, or Benchmark Track.";
                return;
            }

            // Build isolated balance clone for the selected loadout
            GameBalance simBal = Instantiate(bal);
            simBal.starterLocomotive = loco;
            simBal.starterWagons = GatherSelectedWagons();
            simBal.starterRouteFrom = track.StationA;
            simBal.starterRouteTo = track.StationB;

            Wallet wallet = new Wallet();
            DevelopmentManager dev = new DevelopmentManager();
            RailNetwork net = RailNetwork.FromDatabase(db);
            FleetManager fleet = new FleetManager(db, simBal, net, wallet, dev);

            fleet.EnsureStarterFleet(grantStartingMoney: true);
            TrainState train = fleet.Trains[0];
            if (autoRepairToggle.value) fleet.UnlockAutoRepair();
            fleet.SetAutoRepair(train.id, autoRepairToggle.value);

            const double dt = 2.0d;
            const double maxSimSeconds = 4d * 3600d;
            double elapsed = 0d;

            while (elapsed < maxSimSeconds)
            {
                fleet.Simulate(dt);
                elapsed += dt;

                // Manual players repair when the train sits at its Condition Floor.
                if (!autoRepairToggle.value && train.docked && train.condition <= fleet.GetConditionFloor(train) + 1e-3)
                    fleet.TryRepairTrain(train.id, out _);

                // Greedy upgrader: buy cheapest available upgrade whenever we keep a small repair buffer
                BigNumber repairBuffer = fleet.GetRepairCost(train) + new BigNumber(simBal.baseRepairFee);
                TryBuyCheapestUpgrade(fleet, wallet, train, repairBuffer);

                if (fleet.GetSetWallStatus(train).IsEntireTrainAtCap)
                    break;
            }

            DestroyImmediate(simBal);
            EventBus.Clear();

            SetWallStatus wall = fleet.GetSetWallStatus(train);
            RegionDef reg = track.StationB != null ? track.StationB.Region : null;
            int welfareLv = reg != null ? dev.GetRegionWelfareLevel(reg) : 0;
            int townBLv = track.StationB != null ? dev.GetStationLevel(track.StationB) : 0;
            double gross = wallet.LifetimeEarned.ToDouble();
            double maint = train.lifetimeMaintenanceSpent.ToDouble();
            double maintPct = gross > 0d ? (maint / gross) * 100d : 0d;

            simSummaryLabel.text =
                $"[Playthrough Result] {(wall.IsEntireTrainAtCap ? "HIT SET UPGRADE WALL" : "Did not hit cap in 4h")} " +
                $"at {elapsed / 60d:F1} min  •  Trips: {train.tripsCompleted}  •  Condition: {train.condition * 100d:0}%\n" +
                $"Gross Earned: ${wallet.LifetimeEarned}  •  Maintenance Spent: ${train.lifetimeMaintenanceSpent} ({maintPct:F1}% of gross)  •  " +
                $"Town Lv: {townBLv}  •  Region Welfare Lv: {welfareLv}";
        }

        private static void TryBuyCheapestUpgrade(FleetManager fleet, Wallet wallet, TrainState train, BigNumber reserve)
        {
            while (true)
            {
                int bestWagon = -1;
                bool pickLoco = false;
                BigNumber bestCost = BigNumber.Zero;

                if (train.locomotiveLevel < fleet.GetLocomotiveMaxLevel(train))
                {
                    bestCost = fleet.GetLocomotiveUpgradeCost(train);
                    pickLoco = true;
                }

                List<WagonDef> defs = fleet.GetWagonDefs(train);
                for (int i = 0; i < train.wagons.Count; i++)
                {
                    int cap = fleet.GetWagonMaxLevel(defs[i]);
                    if (train.wagons[i].level >= cap) continue;
                    BigNumber c = fleet.GetWagonUpgradeCost(train, i);
                    if (!pickLoco && bestWagon < 0 || c < bestCost)
                    {
                        bestCost = c;
                        pickLoco = false;
                        bestWagon = i;
                    }
                }

                if (!pickLoco && bestWagon < 0) return;
                if (!wallet.CanAfford(bestCost + reserve)) return;

                if (pickLoco)
                {
                    if (!fleet.TryUpgradeLocomotive(train.id, out _)) return;
                }
                else
                {
                    if (!fleet.TryUpgradeWagon(train.id, bestWagon, out _)) return;
                }
            }
        }

        private void ExportCsv()
        {
            List<CurveRow> rows = EvaluateCurveRows(out string warning);
            if (!string.IsNullOrEmpty(warning) || rows.Count == 0)
            {
                EditorUtility.DisplayDialog("Export CSV", warning ?? "No rows to export.", "OK");
                return;
            }

            string path = EditorUtility.SaveFilePanel("Export Economy Curve CSV", "", "train_economy_curve.csv", "csv");
            if (string.IsNullOrEmpty(path)) return;

            CultureInfo inv = CultureInfo.InvariantCulture;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Level,InvestedTotal,NextLevelCost,MaxSpeed,LegAndDockSec,GrossPerMin,WearPerMin,NetPerMin,PaybackMin");
            foreach (CurveRow r in rows)
            {
                sb.AppendLine(string.Join(",",
                    r.Level.ToString(inv),
                    r.InvestedTotal.ToString("F2", inv),
                    r.StepUpgradeCost.ToString("F2", inv),
                    r.MaxSpeed.ToString("F2", inv),
                    r.LegSeconds.ToString("F2", inv),
                    r.GrossPerMin.ToString("F2", inv),
                    r.WearPerMin.ToString("F2", inv),
                    r.NetPerMin.ToString("F2", inv),
                    r.PaybackMinutes.ToString("F2", inv)));
            }

            File.WriteAllText(path, sb.ToString());
            Debug.Log($"[TrainIdle] Exported economy curve CSV to {path}");
        }
    }
}
