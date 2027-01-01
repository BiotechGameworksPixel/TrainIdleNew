using System.Linq;
using NUnit.Framework;
using TMPro;
using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Tests
{
    /// <summary>The rows of the Contracts window: what a contract pays stands at the right end, so the rows stay low.</summary>
    public class ContractRowTests
    {
        private const string RowPath = "Assets/_Project/Prefabs/UI/Widget/PF_ContractRow.prefab";
        private const float U = 2.5f;

        private static QuestDef[] Contracts => AssetDatabase.FindAssets("t:QuestDef", new[] { "Assets/_Project/Data/Quests" })
            .Select(g => AssetDatabase.LoadAssetAtPath<QuestDef>(AssetDatabase.GUIDToAssetPath(g))).ToArray();

        [Test]
        public void Window_UsesTheContractRow()
        {
            GameObject window = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/Widget/PF_Panel_Quests.prefab");
            PanelColumn list = window.GetComponentInChildren<PanelColumn>(true);
            Assert.AreEqual("PF_ContractRow", new SerializedObject(list).FindProperty("rowPrefab").objectReferenceValue.name);
        }

        [Test]
        public void Rewards_TakeTwoLinesAtMost_AndShowEverything()
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<GameObject>(RowPath).GetComponent<UiListRow>().AsideFont;
            Assert.IsNotNull(font);
            foreach (QuestDef q in Contracts)
            {
                string pays = Stat.RewardsBeside(q, "Pays", font, out float width);
                Assert.LessOrEqual(pays.Split('\n').Length, 2, q.DisplayName);
                Assert.Greater(width, 0f);
                foreach (ResourceAmount r in q.RewardResources) StringAssert.Contains($">{r.amount}", pays, q.DisplayName);
                if (q.RewardXp > 0) StringAssert.Contains($"{q.RewardXp} XP", pays);
                if (q.RewardMoney > 0d) StringAssert.Contains("$", pays);
            }
        }

        [Test]
        public void Rows_StayLow_AndTheTextsDoNotMeet([Values(false, true)] bool finished)
        {
            GameObject canvas = new GameObject("Canvas", typeof(Canvas));
            try
            {
                foreach (QuestDef q in Contracts)
                {
                    UiListRow row = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(RowPath), canvas.transform).GetComponent<UiListRow>();
                    RectTransform rt = (RectTransform)row.transform;
                    rt.sizeDelta = new Vector2(274f * U, 32f * U); // the window without its edges
                    row.BeginFill().SetIcon(q.Icon).SetText(q.DisplayName, "Goal: 1 of 2").SetBar(0.5f)
                        .SetAside(Stat.RewardsBeside(q, finished ? null : "Pays", row.AsideFont, out float width), width)
                        .SetButtonA(finished ? "Claim!" : null, () => { }, finished);
                    row.EndFill();
                    LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
                    row.CalculateLayoutInputVertical();
                    Assert.LessOrEqual(row.preferredHeight, 34f * U, q.DisplayName);

                    TMP_Text title = row.GetComponentsInChildren<TMP_Text>().First(t => t.name == "Title");
                    TMP_Text aside = row.GetComponentsInChildren<TMP_Text>().First(t => t.name == "Aside");
                    Assert.LessOrEqual(title.GetPreferredValues(q.DisplayName, 9999f, 999f).x, title.rectTransform.rect.width, $"{q.DisplayName}: the name fits");
                    aside.ForceMeshUpdate();
                    Assert.LessOrEqual(aside.textBounds.max.x, aside.rectTransform.rect.xMax + 0.5f, $"{q.DisplayName}: the rewards fit");
                    Object.DestroyImmediate(row.gameObject);
                }
            }
            finally { Object.DestroyImmediate(canvas); }
        }
    }
}
