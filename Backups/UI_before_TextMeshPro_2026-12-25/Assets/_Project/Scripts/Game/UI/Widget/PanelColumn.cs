using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// One column inside a widget panel: header, info text, optional bar, a scrolling list of
    /// <see cref="UiListRow"/>s and a row of footer buttons. Rows are pooled, never destroyed.
    /// </summary>
    public sealed class PanelColumn : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.Text header;
        [SerializeField] private UnityEngine.UI.Text info;
        [SerializeField] private UiBar bar;
        [SerializeField] private GameObject listRoot;
        [SerializeField] private RectTransform rowsContent;
        [SerializeField] private UiListRow rowPrefab;
        [SerializeField] private UnityEngine.UI.Text emptyHint;
        [SerializeField] private GameObject footerRoot;
        [SerializeField] private UiButton[] footerButtons = new UiButton[0];

        private readonly List<UiListRow> pool = new List<UiListRow>();
        private int usedRows;

        public UiBar Bar => bar;
        public int FooterCount => footerButtons != null ? footerButtons.Length : 0;

        public void Configure(UnityEngine.UI.Text headerText, UnityEngine.UI.Text infoText, UiBar columnBar,
            GameObject list, RectTransform content, UiListRow prefab, UnityEngine.UI.Text empty,
            GameObject footer, UiButton[] buttons)
        {
            header = headerText; info = infoText; bar = columnBar; listRoot = list; rowsContent = content;
            rowPrefab = prefab; emptyHint = empty; footerRoot = footer; footerButtons = buttons ?? new UiButton[0];
        }

        public void SetHeader(string text)
        {
            if (header != null) header.text = text ?? "";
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
