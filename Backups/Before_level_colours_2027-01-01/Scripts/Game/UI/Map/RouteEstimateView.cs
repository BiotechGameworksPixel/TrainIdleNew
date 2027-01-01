using TMPro;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// What a route brings, on the side of the big map: how long one run takes, what that run earns and how much that is per
    /// minute (its efficiency). For the route the train has, or the one being planned.
    /// A normal object in PF_Panel_Map (Body/Side/Estimate).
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

        /// <summary>Without a valid estimate the lines stay, with a dash.</summary>
        public void Show(LineEstimate e, RouteMode mode)
        {
            string none = Stat.Plain("-");
            BigNumber money = e.IsValid ? MoneyPerRun(e) : BigNumber.Zero;
            Set(runTime, e.IsValid ? Stat.Plain(UiFormat.Duration(e.RoundSeconds)) : none);
            Set(runMoney, e.IsValid ? Stat.Mark(money.IsZero ? StatKind.Plain : StatKind.Good, $"+${money}") : none);
            Set(efficiency, e.IsValid ? Stat.Income(e.NetPerMinute) : none);
            if (tooltip != null)
                tooltip.Text = (mode == RouteMode.Loop ? "One run is once around." : "One run is there and back.") + " Stops and rests are included.";
        }

        private static void Set(TMP_Text text, string what)
        {
            if (text != null) text.SetStats(what, roomOnTop: false, pictures: false); // each line has its picture beside it
        }
    }
}
