using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Random occurrences on the widget (PF_OccurrenceBar, over the left end of the strip; over the map in corner mode): the
    /// button of a decision that waits, and a chip for every effect that is going on. It also opens the decision window when
    /// one comes up, and folds it away after a minute that nobody used it. The decision stays until it is answered.
    /// </summary>
    public sealed class OccurrenceBar : MonoBehaviour
    {
        [SerializeField] private UiButton decideButton;
        [Tooltip("The first chip; more are copied from it.")]
        [SerializeField] private OccurrenceChip chip;

        private readonly List<OccurrenceChip> chips = new List<OccurrenceChip>();
        private WidgetHudController hud;
        private RectTransform rect;
        private Vector2 rest, home;
        private RectTransform screen;
        private OccurrenceDef shown;
        private float openFor;
        private bool openedByItself;
        private float refresh;

        public RectTransform Rect => rect != null ? rect : rect = (RectTransform)transform;

        public void Configure(UiButton decide, OccurrenceChip firstChip)
        {
            decideButton = decide; chip = firstChip;
        }

        public void Initialize(WidgetHudController controller)
        {
            hud = controller;
            rest = home = Rect.anchoredPosition;
            if (chip != null && !chips.Contains(chip)) chips.Add(chip);
            Redraw();
        }

        /// <summary>Corner mode: over the map device. Null = back to its place in the prefab.</summary>
        public void Place(Vector2? corner) => Rect.anchoredPosition = home = corner ?? rest;

        /// <summary>A chip that grows at the right edge of the screen (corner mode) pushes the row to the left instead of over the edge.</summary>
        private void LateUpdate()
        {
            if (hud == null) return;
            if (screen == null) screen = (RectTransform)GetComponentInParent<Canvas>().rootCanvas.transform;
            float right = screen.InverseTransformPoint(Rect.TransformPoint(Rect.rect.max)).x + home.x - Rect.anchoredPosition.x;
            Vector2 to = home + Vector2.left * Mathf.Max(0f, right - screen.rect.xMax);
            if ((Rect.anchoredPosition - to).sqrMagnitude > 0.01f) Rect.anchoredPosition = to;
        }

        private void OnEnable()
        {
            EventBus.Subscribe<OccurrenceAppeared>(OnAppeared);
            EventBus.Subscribe<OccurrenceEnded>(OnEnded);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<OccurrenceAppeared>(OnAppeared);
            EventBus.Unsubscribe<OccurrenceEnded>(OnEnded);
        }

        private void OnAppeared(OccurrenceAppeared e)
        {
            shown = null;
            if (hud == null) return;
            // A window needs no message too, unless nobody can see it.
            if (!MayOpen()) hud.ShowToast($"A decision for you: {e.Definition.DisplayName}", NotifyKind.Occurrences);
        }

        private void OnEnded(OccurrenceEnded e)
        {
            if (hud != null) hud.ShowToast($"It's over: {e.Definition.DisplayName}", NotifyKind.Occurrences);
        }

        /// <summary>Not over a fullscreen app, in corner mode, while hidden or locked, or while the player reads what happened when they were away.</summary>
        private bool MayOpen()
        {
            DesktopWidgetWindow w = DesktopWidgetWindow.Instance;
            return WidgetSettingsStore.Current.notifyOccurrences && !hud.IsCornerMode && !hud.IsDragging && !hud.IsPanelOpen(WidgetPanelId.Welcome)
                   && (w == null || (!w.IsHidden && !w.IsQuiet && !w.IsLocked));
        }

        private void Update()
        {
            OccurrenceManager manager = GameContext.Current?.Occurrences;
            if (manager == null || hud == null) return;

            OccurrenceDef waiting = manager.Waiting;
            if (waiting == null) shown = null;
            else if (waiting != shown && MayOpen())
            {
                shown = waiting;
                if (!hud.IsPanelOpen(WidgetPanelId.Occurrence))
                {
                    hud.OpenPanelBeside(WidgetPanelId.Occurrence);
                    openedByItself = true;
                    openFor = 0f;
                }
            }
            FoldAway(manager);

            refresh -= Time.unscaledDeltaTime;
            if (refresh > 0f) return;
            refresh = 0.25f;
            Redraw();
        }

        private void FoldAway(OccurrenceManager manager)
        {
            if (!openedByItself) return;
            WidgetPanel panel = hud.GetPanel(WidgetPanelId.Occurrence);
            float limit = manager.Settings != null ? manager.Settings.windowSeconds : 0f;
            if (panel == null || !panel.IsOpen || limit <= 0f) { openedByItself = false; return; }
            DesktopWidgetWindow w = DesktopWidgetWindow.Instance;
            bool used = w != null && w.PointerOverWidget;
            openFor = used ? 0f : openFor + Time.unscaledDeltaTime;
            if (openFor < limit) return;
            openedByItself = false;
            hud.ClosePanel(panel);
        }

        /// <summary>Button and chips as they are now.</summary>
        public void Redraw()
        {
            OccurrenceManager manager = GameContext.Current?.Occurrences;
            bool waits = manager != null && manager.Waiting != null;
            if (decideButton != null)
                decideButton.Set(waits ? "Decide!" : "", () => hud.TogglePanel(WidgetPanelId.Occurrence), true, UiButtonStyle.Main);

            int count = manager != null ? manager.Active.Count : 0;
            while (chips.Count < count && chip != null) chips.Add(Instantiate(chip, chip.transform.parent));
            for (int i = 0; i < chips.Count; i++)
            {
                bool on = i < count;
                if (chips[i].gameObject.activeSelf != on) chips[i].gameObject.SetActive(on);
                if (on) chips[i].Show(manager.Active[i]);
            }
        }
    }
}
