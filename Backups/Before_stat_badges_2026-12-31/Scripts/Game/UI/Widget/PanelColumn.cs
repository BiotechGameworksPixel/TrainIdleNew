using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// One column inside a widget panel: header, info text, optional bar, a scrolling list of
    /// <see cref="UiListRow"/>s and a row of footer buttons. Rows are pooled, never destroyed.
    /// </summary>
    public sealed class PanelColumn : MonoBehaviour
    {
        [SerializeField] private TMP_Text header;
        [SerializeField] private TMP_Text info;
        [SerializeField] private UiBar bar;
        [SerializeField] private GameObject listRoot;
        [SerializeField] private RectTransform rowsContent;
        [SerializeField] private UiListRow rowPrefab;
        [SerializeField] private TMP_Text emptyHint;
        [SerializeField] private GameObject footerRoot;
        [SerializeField] private UiButton[] footerButtons = new UiButton[0];
        [Tooltip("In a window that follows its content: most height this list asks for (UI units). More scrolls. 0 = all of it.")]
        [SerializeField, Min(0f)] private float mostListHeight;

        private readonly List<UiListRow> pool = new List<UiListRow>();
        private int usedRows;

        public UiBar Bar => bar;
        public int FooterCount => footerButtons != null ? footerButtons.Length : 0;

        public void Configure(TMP_Text headerText, TMP_Text infoText, UiBar columnBar,
            GameObject list, RectTransform content, UiListRow prefab, TMP_Text empty,
            GameObject footer, UiButton[] buttons)
        {
            header = headerText; info = infoText; bar = columnBar; listRoot = list; rowsContent = content;
            rowPrefab = prefab; emptyHint = empty; footerRoot = footer; footerButtons = buttons ?? new UiButton[0];
        }

        // ---- Room for the list, in a window that follows its content (WidgetPanel)

        private LayoutElement listRoom;
        private float leastList;

        public void ConfigureListHeight(float most) => mostListHeight = most;

        /// <summary>Tells the layout how high the list would like to be: its rows, or the hint when there are none.</summary>
        public void AskForRoom()
        {
            KeepInfoWhole();
            if (listRoot == null || rowsContent == null || !listRoot.activeInHierarchy) return;
            if (listRoom == null)
            {
                if (!listRoot.TryGetComponent(out listRoom)) listRoom = listRoot.AddComponent<LayoutElement>();
                leastList = Mathf.Max(0f, listRoom.minHeight);
            }
            float want = rowsContent.rect.height;
            if (emptyHint != null && emptyHint.gameObject.activeSelf)
            {
                RectTransform h = emptyHint.rectTransform;
                want = Mathf.Max(want, emptyHint.HeightFor(h.rect.width) + h.offsetMin.y - h.offsetMax.y);
            }
            if (mostListHeight > 0f) want = Mathf.Min(want, mostListHeight);
            float least = Mathf.Min(leastList, want);
            if (!Mathf.Approximately(listRoom.preferredHeight, want)) listRoom.preferredHeight = want;
            if (!Mathf.Approximately(listRoom.minHeight, least)) listRoom.minHeight = least;
        }

        private LayoutElement infoRoom;

        /// <summary>When the window is at its highest the list gives way (it scrolls), never the text above it.</summary>
        private void KeepInfoWhole()
        {
            if (info == null || !info.gameObject.activeInHierarchy) return;
            if (infoRoom == null && !info.TryGetComponent(out infoRoom)) infoRoom = info.gameObject.AddComponent<LayoutElement>();
            float need = info.HeightFor(info.rectTransform.rect.width);
            if (!Mathf.Approximately(infoRoom.minHeight, need)) infoRoom.minHeight = need;
        }

        /// <summary>Gives the rows their heights now instead of at the end of the frame.</summary>
        public void LayOutRows()
        {
            if (rowsContent != null && rowsContent.gameObject.activeInHierarchy) LayoutRebuilder.ForceRebuildLayoutImmediate(rowsContent);
        }

        /// <summary>Empty hides it.</summary>
        public void SetHeader(string text)
        {
            if (header == null) return;
            header.text = text ?? "";
            bool show = !string.IsNullOrEmpty(text);
            if (header.gameObject.activeSelf != show) header.gameObject.SetActive(show);
        }

        /// <summary>Info text under the header; empty hides it.</summary>
        public void SetInfo(string text)
        {
            if (info == null) return;
            info.text = text ?? "";
            bool show = !string.IsNullOrEmpty(text);
            if (info.gameObject.activeSelf != show) info.gameObject.SetActive(show);
        }

        public void ShowBar(bool show)
        {
            if (bar != null && bar.gameObject.activeSelf != show) bar.gameObject.SetActive(show);
        }

        public void ShowList(bool show)
        {
            if (listRoot != null && listRoot.activeSelf != show) listRoot.SetActive(show);
        }

        public void BeginRows() => usedRows = 0;

        public UiListRow AddRow()
        {
            if (rowPrefab == null || rowsContent == null) return null;
            UiListRow row;
            if (usedRows < pool.Count)
            {
                row = pool[usedRows];
            }
            else
            {
                row = Instantiate(rowPrefab, rowsContent, false);
                row.name = $"Row_{pool.Count}";
                pool.Add(row);
            }
            usedRows++;
            if (!row.gameObject.activeSelf) row.gameObject.SetActive(true);
            return row.BeginFill();
        }

        /// <summary>Hides unused pooled rows and shows the hint when the list is empty.</summary>
        public void EndRows(string emptyText = null)
        {
            for (int i = 0; i < usedRows && i < pool.Count; i++)
                if (pool[i] != null) pool[i].EndFill();
            for (int i = usedRows; i < pool.Count; i++)
                if (pool[i] != null && pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false);

            if (emptyHint != null)
            {
                bool showHint = usedRows == 0 && !string.IsNullOrEmpty(emptyText);
                emptyHint.text = emptyText ?? "";
                if (emptyHint.gameObject.activeSelf != showHint) emptyHint.gameObject.SetActive(showHint);
            }
        }

        public UiButton Footer(int index) =>
            footerButtons != null && index >= 0 && index < footerButtons.Length ? footerButtons[index] : null;

        /// <summary>Sets footer button i; an empty label hides it. Hides the footer row when no button is shown.</summary>
        public void SetFooter(int index, string label, System.Action onClick, bool interactable = true,
            UiButtonStyle style = UiButtonStyle.Primary)
        {
            UiButton b = Footer(index);
            if (b != null) b.Set(label, onClick, interactable, style);
            RefreshFooterVisibility();
        }

        public void HideFootersFrom(int index)
        {
            for (int i = index; i < FooterCount; i++)
                footerButtons[i]?.Hide();
            RefreshFooterVisibility();
        }

        private void RefreshFooterVisibility()
        {
            if (footerRoot == null) return;
            bool any = false;
            for (int i = 0; i < FooterCount; i++)
                if (footerButtons[i] != null && footerButtons[i].gameObject.activeSelf) { any = true; break; }
            if (footerRoot.activeSelf != any) footerRoot.SetActive(any);
        }
    }
}
