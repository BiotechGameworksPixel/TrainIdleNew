using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TrainIdle.Game
{
    /// <summary>
    /// Manages the PC / Steam bottom-of-screen desktop widget window.
    /// - In Windows standalone builds (when <see cref="startAsDesktopOverlayInBuild"/> is enabled),
    ///   turns the window into a borderless, always-on-top, DWM-transparent overlay docked to the
    ///   monitor work area (above the taskbar) with automatic click-through above the bottom strip.
    /// - Press F11 (or call <see cref="ToggleOverlayMode"/>) to switch between desktop overlay and
    ///   standard windowed mode at any time.
    /// - In the Unity Editor, renders either a simulated starry-desktop preview backdrop or transparent
    ///   clear color so you can playtest the bottom widget layout safely inside the Game view.
    /// </summary>
    public sealed class DesktopWidgetWindow : MonoBehaviour
    {
        public static DesktopWidgetWindow Instance { get; private set; }

        [Header("Desktop Widget Layout (Normalized Screen Height/Width)")]
        [Tooltip("Fallback only (used until the HUD registers its hit regions): height of the bottom strip as a fraction of screen height.")]
        [SerializeField, Range(0.10f, 0.60f)] private float stripHeightNormalized = 0.22f;
        [Tooltip("Width of the bottom-right mini-map device as a fraction of screen width.")]
        [SerializeField, Range(0.12f, 0.40f)] private float mapWidthNormalized = 0.23f;
        [Tooltip("Height of the bottom-right mini-map device as a fraction of screen height.")]
        [SerializeField, Range(0.15f, 0.55f)] private float mapHeightNormalized = 0.30f;

        [Header("Window Mode")]
        [SerializeField] private bool startAsDesktopOverlayInBuild = true;
        [SerializeField] private bool showSimulatedDesktopInEditor = true;
        [SerializeField] private Color simulatedDesktopColor = new Color(0.09f, 0.12f, 0.26f, 1f);

        private Camera targetCamera;
        private GameObject simulatedDesktopBackdrop;
        private readonly List<(RectTransform rect, Canvas canvas)> hitRegions = new List<(RectTransform, Canvas)>();
        private bool isOverlayActive;
        private bool currentlyClickThrough;

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private IntPtr hwnd;
        private uint originalStyle;
        private uint originalExStyle;
#endif

        public bool IsOverlayActive => isOverlayActive;
        public bool ShowSimulatedDesktop
        {
            get => showSimulatedDesktopInEditor;
            set
            {
                showSimulatedDesktopInEditor = value;
                RefreshCameraAndBackdrop();
            }
        }

        public void SetSimulatedDesktopBackdrop(GameObject backdrop)
        {
            simulatedDesktopBackdrop = backdrop;
            RefreshCameraAndBackdrop();
        }

        /// <summary>
        /// Rects that take mouse input in the desktop overlay (rails, strip, map, pop-up panels).
        /// Inactive rects are skipped, so closed panels stay click-through.
        /// </summary>
        public void SetHitRegions(IEnumerable<RectTransform> regions)
        {
            hitRegions.Clear();
            if (regions == null) return;
            foreach (RectTransform rt in regions)
            {
                if (rt == null) continue;
                Canvas c = rt.GetComponentInParent<Canvas>();
                hitRegions.Add((rt, c != null ? c.rootCanvas : null));
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            targetCamera = Camera.main;
            if (targetCamera != null)
            {
                targetCamera.allowHDR = false; // Ensure RGBA8 framebuffer preserves alpha=0 for DWM
                targetCamera.clearFlags = CameraClearFlags.SolidColor;
            }
        }

        private void Start()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            hwnd = GetActiveWindow();
            if (hwnd != IntPtr.Zero)
            {
                originalStyle = GetWindowLong(hwnd, GWL_STYLE);
                originalExStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
                if (startAsDesktopOverlayInBuild)
                    EnableWin32Overlay();
            }
#endif
            RefreshCameraAndBackdrop();
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f11Key.wasPressedThisFrame)
                ToggleOverlayMode();

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (isOverlayActive && hwnd != IntPtr.Zero)
                UpdateClickThrough();
#endif
        }

        public void ToggleOverlayMode()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (isOverlayActive) DisableWin32Overlay();
            else EnableWin32Overlay();
#else
            ShowSimulatedDesktop = !ShowSimulatedDesktop;
#endif
            RefreshCameraAndBackdrop();
        }

        /// <summary>True when a screen-space point (bottom-left origin, in pixels) is inside the widget area.</summary>
        public bool IsPointInInteractiveWidget(Vector2 screenPos)
        {
            float w = Mathf.Max(1f, Screen.width);
            float h = Mathf.Max(1f, Screen.height);
            float nx = screenPos.x / w;
            float ny = screenPos.y / h;

            if (nx < 0f || nx > 1f || ny < 0f || ny > 1f) return false;

            if (hitRegions.Count > 0)
            {
                for (int i = 0; i < hitRegions.Count; i++)
                {
                    (RectTransform rt, Canvas canvas) = hitRegions[i];
                    if (rt == null || !rt.gameObject.activeInHierarchy) continue;
                    Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                    if (RectTransformUtility.RectangleContainsScreenPoint(rt, screenPos, cam)) return true;
                }
                return false;
            }

            if (ny <= stripHeightNormalized) return true;

            if (nx >= 1f - mapWidthNormalized && ny <= mapHeightNormalized) return true;

            return false;
        }

        private void RefreshCameraAndBackdrop()
        {
            if (targetCamera == null) targetCamera = Camera.main;

            bool transparentBg = isOverlayActive || !showSimulatedDesktopInEditor;
            if (targetCamera != null)
            {
                targetCamera.clearFlags = CameraClearFlags.SolidColor;
                targetCamera.backgroundColor = transparentBg ? new Color(0f, 0f, 0f, 0f) : simulatedDesktopColor;
            }

            if (simulatedDesktopBackdrop != null)
                simulatedDesktopBackdrop.SetActive(!transparentBg);
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private const int GWL_STYLE = -16;
        private const int GWL_EXSTYLE = -20;
        private const uint WS_POPUP = 0x80000000;
        private const uint WS_VISIBLE = 0x10000000;
        private const uint WS_EX_LAYERED = 0x00080000;
        private const uint WS_EX_TRANSPARENT = 0x00000020;
        private const uint WS_EX_TOPMOST = 0x00000008;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private const uint SWP_FRAMECHANGED = 0x0020;
        private const uint SPI_GETWORKAREA = 0x0030;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);

        [StructLayout(LayoutKind.Sequential)]
        private struct MARGINS { public int cxLeftWidth, cxRightWidth, cyTopHeight, cyBottomHeight; }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int nIndex, uint dwNewLong);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        [DllImport("user32.dll")] private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, out RECT pvParam, uint fWinIni);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT lpPoint);
        [DllImport("user32.dll")] private static extern bool ScreenToClient(IntPtr hWnd, ref POINT lpPoint);
        [DllImport("dwmapi.dll")] private static extern int DwmExtendFrameIntoClientArea(IntPtr hWnd, ref MARGINS margins);

        private void EnableWin32Overlay()
        {
            if (hwnd == IntPtr.Zero) return;

            SetWindowLong(hwnd, GWL_STYLE, WS_POPUP | WS_VISIBLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, originalExStyle | WS_EX_LAYERED | WS_EX_TOPMOST);

            MARGINS margins = new MARGINS { cxLeftWidth = -1, cxRightWidth = -1, cyTopHeight = -1, cyBottomHeight = -1 };
            DwmExtendFrameIntoClientArea(hwnd, ref margins);

            if (SystemParametersInfo(SPI_GETWORKAREA, 0, out RECT workArea, 0))
            {
                int width = workArea.Right - workArea.Left;
                int height = workArea.Bottom - workArea.Top;
                SetWindowPos(hwnd, HWND_TOPMOST, workArea.Left, workArea.Top, width, height, SWP_FRAMECHANGED | SWP_SHOWWINDOW);
            }

            isOverlayActive = true;
            currentlyClickThrough = false;
        }

        private void DisableWin32Overlay()
        {
            if (hwnd == IntPtr.Zero) return;

            MARGINS margins = new MARGINS { cxLeftWidth = 0, cxRightWidth = 0, cyTopHeight = 0, cyBottomHeight = 0 };
            DwmExtendFrameIntoClientArea(hwnd, ref margins);

            SetWindowLong(hwnd, GWL_STYLE, originalStyle);
            SetWindowLong(hwnd, GWL_EXSTYLE, originalExStyle);
            SetWindowPos(hwnd, HWND_NOTOPMOST, 120, 120, 1600, 900, SWP_FRAMECHANGED | SWP_SHOWWINDOW);

            isOverlayActive = false;
            currentlyClickThrough = false;
        }

        private void UpdateClickThrough()
        {
            if (!GetCursorPos(out POINT pt)) return;
            ScreenToClient(hwnd, ref pt);

            // Win32 client origin is top-left; Unity Screen origin is bottom-left.
            Vector2 unityScreenPos = new Vector2(pt.X, Screen.height - pt.Y);
            bool shouldPassThrough = !IsPointInInteractiveWidget(unityScreenPos);

            if (shouldPassThrough == currentlyClickThrough) return;
            currentlyClickThrough = shouldPassThrough;

            uint ex = originalExStyle | WS_EX_LAYERED | WS_EX_TOPMOST;
            if (shouldPassThrough) ex |= WS_EX_TRANSPARENT;
            SetWindowLong(hwnd, GWL_EXSTYLE, ex);
        }
#endif
    }
}
