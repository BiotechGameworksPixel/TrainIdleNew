using TMPro;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// The card that pops up next to a station on the big map: name and level, what kind of town it is, the two
    /// sliders (Comfort ↔ Crowds, Careful ↔ Bulk) and how well the selected train fits. A normal object in
    /// PF_Panel_Map (off by default): turn it on in the prefab to edit it.
    /// </summary>
    public sealed class TownCardView : MonoBehaviour
    {
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text traits;
        [SerializeField] private TMP_Text fit;
        [SerializeField] private Image icon;
        [SerializeField] private TownSliderView people;
        [SerializeField] private TownSliderView cargo;

        public RectTransform Rect => (RectTransform)transform;

        public void Configure(TMP_Text titleText, TMP_Text traitsText, TMP_Text fitText, Image iconImage, TownSliderView peopleSlider, TownSliderView cargoSlider)
        {
            title = titleText; traits = traitsText; fit = fitText; icon = iconImage; people = peopleSlider; cargo = cargoSlider;
        }

        public void Show(GameContext ctx, StationDef st)
        {
            int level = ctx.Development.GetStationLevel(st);
            TrainState train = ctx.Fleet.Trains.Count > 0 ? ctx.Fleet.GetSelectedTrain() : null;
            if (title != null) title.text = level > 0 ? $"{st.DisplayName}  Lv.{level}" : st.DisplayName;
            if (traits != null) traits.text = $"{(st.Sector != null ? st.Sector.DisplayName + " · " : "")}{st.TownTraitNames}"; // what it wants: the two sliders
            if (icon != null && st.Icon != null) icon.sprite = st.Icon;
            if (people != null) people.Set(st.PassengerLeanAt(level), st.PassengerDemand);
            if (cargo != null) cargo.Set(st.CargoLean, st.CargoDemand);
            string locked = ctx.Access != null ? ctx.Access.GetStationLockReason(st) : null;
            if (locked != null && ctx.Access.CanBeBought(st))
            {
                BigNumber price = new BigNumber(st.OpenPrice);
                locked = ctx.Wallet.CanAfford(price) ? $"Click to open this station for ${price}" : $"Opens for ${price}: you have ${ctx.Wallet.Money}";
            }
            string orders = UiFormat.Orders(ctx.Fleet, st);
            if (traits != null && orders.Length > 0) traits.text += "\n" + orders;
            string busy = UiFormat.Busy(ctx.Fleet, ctx.Fleet.GetTownTraffic(st.Id));
            if (busy.Length > 0) busy = "\n" + busy;
            if (fit != null) fit.text = locked ?? (train != null ? $"{UiFormat.Fit(ctx.Fleet.GetTownFit(train, st))} · click to add{busy}" : "click to add");
            if (!gameObject.activeSelf) gameObject.SetActive(true);
        }

        public void Hide()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }
    }
}
