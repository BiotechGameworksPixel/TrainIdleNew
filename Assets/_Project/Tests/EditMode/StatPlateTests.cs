using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using TrainIdle.Core;
using TrainIdle.Data;
using TrainIdle.EditorTools;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>Stats in their colours, and the one plate behind each group of them.</summary>
    public class StatPlateTests
    {
        private static int Count(string text, StatKind kind) => text.Split(new[] { $"<link={(int)kind}>" }, System.StringSplitOptions.None).Length - 1;

        [Test]
        public void Amounts_MarksOnlyTheNumbers_ByTheirSign()
        {
            string text = Stat.Amounts("Busy: passengers -20%, freight +33.5%");
            StringAssert.Contains($"<link={(int)StatKind.Bad}>-20%</link>", text);
            StringAssert.Contains($"<link={(int)StatKind.Good}>+33.5%</link>", text);
            Assert.AreEqual("Fits this train", Stat.Amounts("Fits this train"));
            StringAssert.Contains($"<link={(int)StatKind.Bad}>+10%</link>", Stat.Amounts("+10% Wear", false));
            StringAssert.Contains(">+$1.25K/min</link>", Stat.Amounts("+$1.25K/min"));
        }

        [Test]
        public void MoneyIsGreen_LossIsRed_NothingIsPlain()
        {
            Assert.AreEqual(1, Count(Stat.Income(new BigNumber(120d)), StatKind.Good));
            Assert.AreEqual(1, Count(Stat.Income(BigNumber.Zero), StatKind.Plain));
            Assert.AreEqual(1, Count(Stat.Change("-$35/min"), StatKind.Bad));
            Assert.AreEqual(UiFormat.NoChange, Stat.Change(UiFormat.NoChange));
            Assert.AreEqual("", Stat.Room(""));
        }

        [Test]
        public void Materials_HaveTheirOwnColour_AndXpIsItsOwnKind()
        {
            ResourceDef steel = AssetDatabase.LoadAssetAtPath<ResourceDef>("Assets/_Project/Data/Resources/Resource_ScrapSteel.asset");
            ResourceDef brass = AssetDatabase.LoadAssetAtPath<ResourceDef>("Assets/_Project/Data/Resources/Resource_BrassGears.asset");
            Assert.IsTrue(steel.HasTextColour);
            Assert.IsTrue(brass.HasTextColour);
            Assert.AreNotEqual(steel.TextColour, brass.TextColour);
            string text = Stat.Materials(null, new[] { new ResourceAmount { resource = steel, amount = 2 }, new ResourceAmount { resource = brass, amount = 3 } });
            StringAssert.Contains($"#{ColorUtility.ToHtmlStringRGB(steel.TextColour)}>2 {steel.DisplayName}</link>", text);
            StringAssert.Contains($"#{ColorUtility.ToHtmlStringRGB(brass.TextColour)}>3 {brass.DisplayName}</link>", text);
            Assert.AreEqual(1, Count(Stat.Xp("90 XP"), StatKind.Xp));
        }

        [Test]
        public void LessWear_IsGood()
        {
            List<StatModifier> mods = new List<StatModifier>
            {
                new StatModifier { stat = StatType.MaintenanceRate, op = ModifierOp.Multiply, value = 0.9f },
                new StatModifier { stat = StatType.Speed, op = ModifierOp.Multiply, value = 0.95f },
            };
            string text = Stat.Effects(mods);
            Assert.AreEqual(1, Count(text, StatKind.Good));
            Assert.AreEqual(1, Count(text, StatKind.Bad));
            Assert.AreEqual(2, text.Split('\n').Length, "one stat per line");
        }

        [Test]
        public void LinesThatFollowEachOther_ShareOnePlate()
        {
            GameObject go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(WidgetHudBuilder.ShopCardPrefabPath));
            GameObject canvas = new GameObject("canvas", typeof(Canvas));
            try
            {
                go.transform.SetParent(canvas.transform, false);
                StatPlates note = System.Array.Find(go.GetComponentsInChildren<StatPlates>(true), p => p.name == "NotePlates");
                note.Text.rectTransform.sizeDelta = new Vector2(note.Text.rectTransform.sizeDelta.x, 200f); // a card has two lines, this needs more
                int Groups(string text)
                {
                    note.Text.SetStats(text);
                    note.Text.ForceMeshUpdate();
                    note.SetVerticesDirty();
                    Canvas.ForceUpdateCanvases();
                    return note.Shown;
                }
                Assert.AreEqual(1, Groups($"{Stat.Speed("Speed 5")}\n{Stat.Room("4 wagons")}"));
                Assert.AreEqual(2, Groups($"{Stat.Speed("Speed 5")}\nwords\n{Stat.Room("4 wagons")}"));
                Assert.AreEqual(1, Groups(Stat.After("Takes", $"{Stat.Speed("Speed 5")}\n{Stat.Room("4 wagons")}")));
                Assert.AreEqual(2, Groups($"{Stat.Speed("Speed 5")}\n{Stat.After("Takes", Stat.Room("4 wagons"))}"), "a word in front starts a plate of its own");
                Assert.AreEqual(1, Groups(Stat.Under("Takes", Stat.Room("4 wagons"))));
                Groups($"{Stat.Speed("Speed 5")}\n{Stat.After("Takes", Stat.Room("4 wagons"))}");
                TMP_TextInfo info = note.Text.textInfo;
                Assert.Greater(info.characterInfo[info.lineInfo[1].lastVisibleCharacterIndex].origin, info.characterInfo[info.lineInfo[1].firstVisibleCharacterIndex].xAdvance);
                string two = $"{Stat.Speed("Speed 5")}\n{Stat.Room("4 wagons")}";
                note.Only(1);
                Assert.AreEqual(1, Groups(two), "the first line belongs to another plate");
                note.Only(2);
                Assert.AreEqual(0, Groups(two));
                note.Only(0);
                Assert.AreEqual(0, Groups("words"));
                Assert.LessOrEqual(Groups(""), 0);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(canvas); }
        }

        [Test]
        public void EveryPlateObject_StandsBehindItsText_WithALookForEachKind()
        {
            int kinds = System.Enum.GetValues(typeof(StatKind)).Length, found = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { WidgetPrefabAndSceneBuilder.UiPrefabDir }))
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                foreach (StatPlates p in prefab.GetComponentsInChildren<StatPlates>(true))
                {
                    found++;
                    string where = $"{prefab.name}/{p.name}";
                    Assert.IsNotNull(p.Text, where);
                    Assert.AreSame(p.transform.parent, p.Text.transform.parent, where);
                    Assert.Less(p.transform.GetSiblingIndex(), p.Text.transform.GetSiblingIndex(), where);
                    Assert.AreEqual(kinds, p.LookCount, where);
                    Assert.IsFalse(p.raycastTarget, where);
                    Assert.AreEqual(p.GetComponentInParent<RouteEstimateView>(true) == null, p.HasPlate, where); // its frame is the plate
                }
            }
            Assert.Greater(found, 10);
        }

        [Test]
        public void Texts_GetMoreRoomBetweenLines_OnlyWithPlates()
        {
            GameObject go = new GameObject("t", typeof(RectTransform));
            try
            {
                TMP_Text t = go.AddComponent<TextMeshProUGUI>();
                t.SetStats(Stat.Good("+5%") + " Income\nmore");
                Assert.Greater(t.lineSpacing, 0f);
                Assert.Greater(t.margin.y, 0f);
                t.SetStats("Income\n" + Stat.Good("+5%"));
                Assert.AreEqual(0f, t.margin.y);
                t.SetStats("nothing");
                Assert.AreEqual(0f, t.lineSpacing);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
