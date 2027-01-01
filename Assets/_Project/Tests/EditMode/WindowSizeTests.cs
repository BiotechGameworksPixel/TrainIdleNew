using System.Collections.Generic;
using NUnit.Framework;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>Every window has its own size, and all of them fit above the strip at the size the UI is scaled for.</summary>
    public class WindowSizeTests
    {
        private static readonly string[] Names = { "Profile", "Shop", "Quests", "Settings", "Inventory", "Fleet", "Route", "Welcome", "Map", "Research" };

        private static WidgetPanel Load(string name)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/UI/Widget/PF_Panel_{name}.prefab");
            Assert.IsNotNull(prefab, name);
            return prefab.GetComponent<WidgetPanel>();
        }

        [Test]
        public void NoTwoWindows_HaveTheSameWidth()
        {
            Dictionary<float, string> seen = new Dictionary<float, string>();
            foreach (string name in Names)
            {
                float width = Load(name).Rect.sizeDelta.x;
                Assert.IsFalse(seen.ContainsKey(width), $"{name} is as wide as {(seen.TryGetValue(width, out string other) ? other : "")}");
                seen[width] = name;
            }
        }

        [Test]
        public void Windows_FollowTheirContent_ExceptMapAndResearch()
        {
            foreach (string name in Names)
                Assert.AreEqual(name != "Map" && name != "Research", Load(name).FitsContent, name);
        }

        [Test]
        public void EveryWindow_FitsAboveTheStrip()
        {
            const float room = 865f; // the scene's WidgetLayoutController ▸ Required Size: smaller screens get a smaller UI
            foreach (string name in Names)
            {
                WidgetPanel p = Load(name);
                float most = p.FitsContent ? p.HeightRange.y : p.Rect.sizeDelta.y;
                Assert.LessOrEqual(p.Rect.anchoredPosition.y + most, room, name);
                if (p.FitsContent && name != "Shop") Assert.Less(p.HeightRange.x, p.HeightRange.y, name); // the Shop keeps room for its two rows
            }
        }
    }
}
