using TMPro;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// What a route brings, over its stops on the big map: how long one run takes, what that run earns and how much that is
    /// per minute (its efficiency). The same three lines for the route the train has and for the one being planned.
    /// A normal object in PF_Panel_Map (Body/PlanColumn/Estimate).
    /// </summary>
    public sealed class RouteEstimateView : MonoBehaviour
    {
        [SerializeField] private TMP_Text runTime;
        [SerializeField] private TMP_Text runMoney;
        [SerializeField] private TMP_Text efficiency;
        [Tooltip("Says what one run is.")]
        [SerializeField] private UiTooltipTarget tooltip;

        public void Configure(TMP_Text time, TMP_Text money, TMP_Text perMinute, UiTooltipTarget tip)
        {
            runTime = time; runMoney = money; efficiency = perMinute; tooltip = tip;
        }

        /// <summary>What one run earns, Auto-Repair paid.</summary>
        public static BigNumber MoneyPerRun(LineEstimate e) => e.NetPerMinute * new BigNumber(e.RoundSeconds / 60d);

        /// <summary>Hides itself when there is nothing to estimate.</summary>
        public void Show(LineEstimate e, RouteMode mode)
        {
            if (gameObject.activeSelf != e.IsValid) gameObject.SetActive(e.IsValid);
            if (!e.IsValid) return;
            BigNumber money = MoneyPerRun(e);
            if (runTime != null) runTime.SetStats(Stat.Plain(UiFormat.Duration(e.RoundSeconds)), roomOnTop: false);
            if (runMoney != null) runMoney.SetStats(Stat.Mark(money.IsZero ? StatKind.Plain : StatKind.Good, $"+${money}"), roomOnTop: false);
            if (efficiency != null) efficiency.SetStats(Stat.Income(e.NetPerMinute), roomOnTop: false);
            if (tooltip != null)
                tooltip.Text = (mode == RouteMode.Loop ? "One run is once around." : "One run is there and back.") + " Stops and rests are included.";
        }

        public void Hide()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }
    }
}
