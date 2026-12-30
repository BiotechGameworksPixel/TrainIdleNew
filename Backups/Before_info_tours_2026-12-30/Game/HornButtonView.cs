using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// The horn on the console, for the selected train: at a station everybody hurries and the train leaves much sooner
    /// (FleetManager.Stops.cs), and a rest at the end of the line gets shorter. It sounds as soon as the button goes down, and lights up while it would do something. Also on
    /// a key (Settings ▸ Controls, H). The sound belongs to the locomotive (Train Set ▸ Horn, or its own).
    /// </summary>
    public sealed class HornButtonView : MonoBehaviour, IPointerDownHandler
    {
        public const string Shortcut = "horn";
        public const Key DefaultKey = Key.H;

        [SerializeField] private UnityEngine.UI.Button button;
        [SerializeField] private UnityEngine.UI.Image face;
        [Tooltip("While the horn is only a noise.")]
        [SerializeField] private UiStates usual;
        [Tooltip("Lit: the train is unloading or loading, about to arrive, or rests and the horn can still shorten that.")]
        [SerializeField] private UiStates ready;
        [SerializeField] private AudioSource speaker;
        [Tooltip("How loud the horn is next to other effects.")]
        [SerializeField, Range(0f, 1f)] private float loudness = 0.6f;
        [SerializeField] private UiTooltipTarget tooltip;

        private bool lit, litKnown;
        private float pressedFor, readTimer;

        public bool IsLit => lit;

        public void Configure(UnityEngine.UI.Button b, UnityEngine.UI.Image image, UiStates normal, UiStates glowing, AudioSource source, UiTooltipTarget tip)
        {
            button = b; face = image; usual = normal; ready = glowing; speaker = source; tooltip = tip;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) Blow();
        }

        private void Update()
        {
            if (KeyBindings.WasPressed(Shortcut))
            {
                Blow();
                pressedFor = 0.18f;
                if (face != null) face.overrideSprite = Look.pressed;
            }
            if (pressedFor > 0f && (pressedFor -= Time.unscaledDeltaTime) <= 0f && face != null) face.overrideSprite = null;

            readTimer -= Time.unscaledDeltaTime;
            if (readTimer > 0f) return;
            readTimer = 0.1f;
            Refresh();
        }

        private UiStates Look => lit && ready.IsSet ? ready : usual;

        /// <summary>Lights up or goes dark, and says in the tooltip what the horn does now.</summary>
        public void Refresh()
        {
            FleetManager fleet = GameContext.Current?.Fleet;
            TrainState train = fleet?.GetSelectedTrain();
            HornEffect effect = fleet != null ? fleet.GetHornEffect(train) : HornEffect.Sound;
            bool now = effect != HornEffect.Sound;
            if (now != lit || !litKnown)
            {
                litKnown = true;
                lit = now;
                if (face != null) face.sprite = Look.normal;
                if (button != null) button.spriteState = new UnityEngine.UI.SpriteState { highlightedSprite = Look.hover, pressedSprite = Look.pressed };
            }
            if (tooltip == null || fleet == null || train == null) return;
            string key = KeyBindings.Label(KeyBindings.Get(Shortcut));
            string text = effect == HornEffect.Resting ? $"Horn ({key}). Wakes the crew: the rest that is left gets {fleet.HornRestCut * 100d:0}% shorter."
                : train.IsResting && train.restHurried ? $"Horn ({key}). This rest is shorter already."
                : train.hurried ? $"Horn ({key}). Everybody hurries already."
                : effect == HornEffect.Hurry ? $"Horn ({key}). Everybody hurries: the rest of this stop goes {fleet.HornHurry:0.#} times faster."
                : effect == HornEffect.Ahead ? $"Horn ({key}). Blow it now and the coming stop goes {fleet.HornHurry:0.#} times faster."
                : $"Horn ({key}). Blow it at a station: unloading and loading goes {fleet.HornHurry:0.#} times faster.";
            if (tooltip.Text != text) tooltip.Text = text;
        }

        /// <summary>Blows the horn of the selected train.</summary>
        public void Blow()
        {
            FleetManager fleet = GameContext.Current?.Fleet;
            TrainState train = fleet?.GetSelectedTrain();
            if (train == null) return;
            HornEffect effect = fleet.BlowHorn(train.id);
            LocomotiveDef loco = fleet.GetLocomotive(train);
            if (speaker != null && loco != null && loco.HornSound != null)
            {
                speaker.Stop();
                speaker.clip = loco.HornSound;
                speaker.volume = loudness * WidgetSettingsStore.Current.effectsVolume / 100f;
                speaker.Play();
            }
            if (effect == HornEffect.Resting)
            {
                WidgetHudController hud = GetComponentInParent<WidgetHudController>();
                if (hud != null) hud.ShowToast($"{train.name} hurries its rest: {UiFormat.Duration(train.restRemaining)} left.");
            }
            EventBus.Publish(new FleetChanged(train.id)); // open windows show the new time at once
            Refresh();
        }
    }
}
