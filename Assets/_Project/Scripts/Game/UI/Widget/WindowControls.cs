using TrainIdle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Three small buttons above the left rail: hide (to the tray / taskbar), lock (click-through everything
    /// except these buttons) and pin (always on top). A button stays pressed in while its option is on. They stay
    /// clickable while the widget is locked, and in the Editor they stay visible while the widget is "hidden" so it
    /// can be brought back. Built by TrainIdle ▸ UI ▸ Rebuild Widget UI.
    /// </summary>
    public sealed class WindowControls : MonoBehaviour
    {
        [SerializeField] private Button hideButton;
        [SerializeField] private Button lockButton;
        [SerializeField] private Button pinButton;
        [SerializeField] private UiStates sprites;
        [SerializeField] private CanvasGroup group;

        public RectTransform Rect => (RectTransform)transform;

        public void Configure(Button hide, Button lockB, Button pin, UiStates states, CanvasGroup canvasGroup)
        {
            hideButton = hide; lockButton = lockB; pinButton = pin; sprites = states; group = canvasGroup;
        }

        private void Start()
        {
            if (group != null) group.ignoreParentGroups = true; // stays visible / clickable while the widget fades or hides
            Hook(hideButton, () => DesktopWidgetWindow.Instance?.ToggleVisible());
            Hook(lockButton, () => DesktopWidgetWindow.Instance?.ToggleLocked());
            Hook(pinButton, () => DesktopWidgetWindow.Instance?.ToggleAlwaysOnTop());
            if (DesktopWidgetWindow.Instance != null) DesktopWidgetWindow.Instance.StateChanged += Refresh;
            WidgetSettingsStore.Changed += OnSettings;
            Refresh();
        }

        private void OnDestroy()
        {
            if (DesktopWidgetWindow.Instance != null) DesktopWidgetWindow.Instance.StateChanged -= Refresh;
            WidgetSettingsStore.Changed -= OnSettings;
        }

        private static void Hook(Button b, UnityEngine.Events.UnityAction action)
        {
            if (b == null) return;
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(action);
        }

        private void OnSettings(WidgetSettings _) => Refresh();

        private void Refresh()
        {
            WidgetSettings s = WidgetSettingsStore.Current;
            DesktopWidgetWindow w = DesktopWidgetWindow.Instance;
            bool hidden = w != null && w.IsHidden;
            ShowOn(hideButton, hidden);
            ShowOn(lockButton, s.locked);
            ShowOn(pinButton, s.alwaysOnTop);
            // Locked or hidden: only these buttons remain, so keep them easy to see.
            if (group != null) group.alpha = 1f;
            // Players who turn the bar off can still use the tray icon or the hotkeys.
            // Corner mode is only the map: they come back when they are the way out.
            bool show = (s.showWindowControls && !s.cornerMode) || s.locked || hidden;
            if (gameObject.activeSelf != show) gameObject.SetActive(show);
        }

        private void ShowOn(Button b, bool on)
        {
            if (b == null) return;
            WidgetRailButton.ShowPressed(on, b, b.targetGraphic as Image, b.GetComponent<UiPressNudge>(), sprites);
        }
    }
}
