using NUnit.Framework;
using TrainIdle.Data;
using TrainIdle.EditorTools;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>Stations stand on the ground of every background, also after the ground was moved.</summary>
    public class StationGroundTests
    {
        private static ParallaxBackgroundDef[] All()
        {
            string[] guids = AssetDatabase.FindAssets("t:ParallaxBackgroundDef", new[] { "Assets/_Project/Data" });
            return System.Array.ConvertAll(guids, g => AssetDatabase.LoadAssetAtPath<ParallaxBackgroundDef>(AssetDatabase.GUIDToAssetPath(g)));
        }

        [Test]
        public void Surface_FollowsTheGroundLayer()
        {
            foreach (ParallaxBackgroundDef asset in All())
            {
                if (!asset.customGround) continue;
                ParallaxBackgroundDef d = Object.Instantiate(asset);
                try
                {
                    d.MeasureGround();
                    float before = d.GroundSurface;
                    Assert.Greater(before, 5f, d.name);
                    foreach (ParallaxLayerDef l in d.layers) if (l.isGround) l.y += 11f;
                    Assert.AreEqual(before + 11f, d.GroundSurface, 0.01f, d.name + ": ground moved, surface moved");
                }
                finally { Object.DestroyImmediate(d); }
            }
        }

        [Test]
        public void Surface_IgnoresEmptyRowsOfThePicture()
        {
            foreach (ParallaxBackgroundDef d in All())
                foreach (ParallaxLayerDef l in d.layers)
                    if (l.isGround && l.sprite != null && l.solidSprite == l.sprite) Assert.That(l.solidTop, Is.InRange(1f, l.sprite.rect.height), d.name + " " + l.name);
        }

        [Test]
        public void Station_StandsOnTheGroundInTheStrip()
        {
            GameObject strip = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(WidgetPrefabAndSceneBuilder.BottomStripPrefabPath));
            try
            {
                BottomStripWorldView view = strip.GetComponent<BottomStripWorldView>();
                foreach (ParallaxBackgroundDef d in All())
                {
                    view.ParallaxView.SetOverride(d);
                    if (d.customGround) Assert.That(view.StationHeight, Is.InRange(d.GroundSurface - 3f, Mathf.Max(d.GroundSurface, view.ParallaxView.GroundLine) + 1f), d.name);
                }
            }
            finally { Object.DestroyImmediate(strip); }
        }
    }
}
