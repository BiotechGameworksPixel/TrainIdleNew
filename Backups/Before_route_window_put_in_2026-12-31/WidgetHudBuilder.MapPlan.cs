using TMPro;
using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace TrainIdle.EditorTools
{
    /// <summary>The estimate over the stops of the big map: time, money and efficiency of one run.</summary>
    public static partial class WidgetHudBuilder
    {
        /// <summary>
        /// Adds the estimate to PF_Panel_Map. Nothing else in the prefab changes, and one that is there already stays as it
        /// is. Returns what it did.
        /// </summary>
        public static string AddRouteEstimate()
        {
            theme = EnsureTheme();
            string log = "";
            EditPrefab(PanelPrefabPath(MapPanelName), root =>
            {
                MapPanel panel = root.GetComponent<MapPanel>();
                Transform column = root.transform.Find("Body/PlanColumn");
                if (panel == null || column == null || column.Find("Estimate") != null) { log = "nothing to do"; return false; }
                panel.ConfigureEstimate(MakeRouteEstimate(column));
                ApplyFont(column.Find("Estimate").gameObject);
                log = "added";
                return true;
            });
            return log;
        }

        private static RouteEstimateView MakeRouteEstimate(Transform column)
        {
            const float side = 6f, top = 4f;
            float step = Mathf.Ceil(Line) + 5f; // room for the plates
            Image frame = MakeImage("Estimate", column, theme.statGroup, true, raycast: true); // the tooltip needs the mouse
            RectTransform rt = frame.rectTransform;
            rt.SetSiblingIndex(column.Find("RouteMode") is Transform modes ? modes.GetSiblingIndex() + 1 : 1);
            LayoutHeight(rt.gameObject, P(2f * top + 3f * step));

            UiStat[] looks = { theme.statGood, theme.statSpeed, theme.statRoom, theme.statCost, theme.statBad, theme.statPlain };
            Vector2 left = new Vector2(0f, 1f), right = new Vector2(1f, 1f);
            TMP_Text Row(string name, string label, string example, int i)
            {
                float y = -(top + i * step);
                TMP_Text words = MakeText(name + "Label", rt, label, Normal, theme.textMain, TextAnchor.MiddleLeft);
                Place(words.rectTransform, left, left, left, P(side, y), P(60f, step));
                words.OneLine(cut: false);
                TMP_Text value = MakeText(name, rt, example, Normal, theme.textMain, TextAnchor.MiddleRight);
                Place(value.rectTransform, right, right, right, P(-side, y), P(80f, step));
                value.OneLine(cut: false);
                PlatesBehind(value, looks, null); // the frame is the plate of all three
                return value;
            }
            TMP_Text time = Row("RunTime", "Time per run", "12m 40s", 0);
            TMP_Text money = Row("RunMoney", "Money per run", "+$1,200", 1);
            TMP_Text perMinute = Row("Efficiency", "Efficiency", "+$95/min", 2);

            RouteEstimateView view = rt.gameObject.AddComponent<RouteEstimateView>();
            view.Configure(time, money, perMinute, rt.gameObject.AddComponent<UiTooltipTarget>());
            return view;
        }
    }
}
