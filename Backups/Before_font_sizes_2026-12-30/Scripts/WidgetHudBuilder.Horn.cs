using System.Collections.Generic;
using System.Text;
using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;
using Text = TMPro.TextMeshProUGUI;

namespace TrainIdle.EditorTools
{
    /// <summary>The horn: its button on the console, the people and the sign at the stations, sounds and pictures.</summary>
    public static partial class WidgetHudBuilder
    {
        public const string CrowdAssetPath = "Assets/_Project/Data/StationCrowd.asset";
        private const string PeopleDir = "Assets/_Project/Art/People";
        private const string AudioDir = "Assets/_Project/Audio";

        /// <summary>
        /// Puts the horn into the project as it is: adds what is missing to the prefabs, the theme and the train sets. Nothing
        /// that is there already is changed, so hand edits stay. Returns what it added.
        /// </summary>
        public static string AddHorn()
        {
            StringBuilder log = new StringBuilder();
            foreach (string n in new[] { "Normal", "Hover", "Pressed", "Ready", "ReadyHover" })
            {
                string path = $"{ExtrasDir}/Horn_{n}.png";
                if (AssetImporter.GetAtPath(path) is TextureImporter ti && !Mathf.Approximately(ti.spritePixelsPerUnit, 50f))
                {
                    PixelArtSpritePostprocessor.ConfigureAsPixelArtSprite(ti, null, 50f);
                    ti.SaveAndReimport();
                }
            }
            theme = EnsureTheme();
            EnsureStationCrowd(log);
            GiveSetsTheirHorn(log);

            EditPrefab(ControlPanelPrefabPath, root =>
            {
                if (!AddHornButton((RectTransform)root.transform)) return false;
                log.Append("horn button; ");
                return true;
            });
            EditPrefab(WidgetPrefabAndSceneBuilder.BottomStripPrefabPath, root =>
            {
                if (!AddStopObjects(root)) return false;
                log.Append("people and sign in the strip; ");
                return true;
            });
            int help = AddMissingHelp(WidgetPanelId.Train, "Train");
            if (help > 0) log.Append("help topic; ");
            AssetDatabase.SaveAssets();
            return log.Length > 0 ? log.ToString() : "nothing to do";
        }

        /// <summary>Puts topics that are new in <see cref="HelpFor"/> into an existing window's help page; the others stay as they are.</summary>
        private static int AddMissingHelp(WidgetPanelId id, string panelName)
        {
            int added = 0;
            EditPrefab(PanelPrefabPath(panelName), root =>
            {
                RectTransform content = null;
                if (root.transform.Find("HelpPage") is Transform page)
                    foreach (UnityEngine.UI.VerticalLayoutGroup l in page.GetComponentsInChildren<UnityEngine.UI.VerticalLayoutGroup>(true)) content = (RectTransform)l.transform;
                (string topic, string text)[] topics = HelpFor(id);
                if (content == null || topics == null) return false;
                for (int i = 0; i < topics.Length; i++)
                {
                    if (content.Find(topics[i].topic.Replace(" / ", " or ")) != null) continue;
                    FillTopics(content, new[] { topics[i] });
                    Transform row = content.GetChild(content.childCount - 1);
                    Transform before = i > 0 ? content.Find(topics[i - 1].topic.Replace(" / ", " or ")) : null;
                    row.SetSiblingIndex(before != null ? before.GetSiblingIndex() + 1 : 0);
                    added++;
                }
                return added > 0;
            });
            return added;
        }

        /// <summary>The wide button between the wear's percent and the levers.</summary>
        private static bool AddHornButton(RectTransform panel)
        {
            if (!theme.hornButton.IsSet || panel.Find("HornButton") != null) return false;
            Vector2 topLeft = new Vector2(0f, 1f);
            Image face = MakeImage("HornButton", panel, theme.hornButton.normal, false, raycast: true);
            Place(face.rectTransform, topLeft, topLeft, topLeft, P(4f, -16.4f), P(36f, 10f));
            Button button = face.gameObject.AddComponent<Button>();
            SwapSprites(button, face, theme.hornButton);
            Text word = MakeText("Label", face.rectTransform, "Horn", Normal, theme.textLight, TextAnchor.MiddleCenter, Ink.Edge, Face.Head);
            Stretch(word.rectTransform, P(14f, 1f), P(-1f, 0f));
            word.OneLine(cut: false);
            AddNudge(face.gameObject, button, word.rectTransform);
            UiTooltipTarget tip = face.gameObject.AddComponent<UiTooltipTarget>();
            tip.Text = "Horn (H). Blow it at a station: unloading and loading goes faster.";
            AudioSource speaker = face.gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = 0f;
            face.gameObject.AddComponent<HornButtonView>().Configure(button, face, theme.hornButton, theme.hornReady, speaker, tip);
            return true;
        }

        /// <summary>People in front of the train, and the plate with the seconds over it.</summary>
        private static bool AddStopObjects(GameObject root)
        {
            BottomStripWorldView strip = root.GetComponent<BottomStripWorldView>();
            if (strip == null || (strip.StationCrowd != null && strip.StopSign != null)) return false;
            StationCrowdView crowd = strip.StationCrowd;
            StopSignView sign = strip.StopSign;
            if (crowd == null)
            {
                RectTransform rt = MakeRect("StationCrowd", root.transform);
                Place(rt, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                if (root.transform.Find("TrainVisual") is Transform train) rt.SetSiblingIndex(train.GetSiblingIndex() + 1);
                crowd = rt.gameObject.AddComponent<StationCrowdView>();
                crowd.Configure(AssetDatabase.LoadAssetAtPath<StationCrowdDef>(CrowdAssetPath));
            }
            if (sign == null)
            {
                Image plate = MakeImage("StopSign", root.transform, theme.namePlate, true);
                Transform banner = root.transform.Find("BreakdownBanner");
                Vector2 at = new Vector2(410f, banner is RectTransform b ? b.anchoredPosition.y : 158f); // over the first wagon: the whistle's steam stays free
                Place(plate.rectTransform, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), at, P(76f, 17f));
                if (banner != null) plate.transform.SetSiblingIndex(banner.GetSiblingIndex() + 1);
                Text label = MakeText("Label", plate.rectTransform, "Loading 12s", Normal, theme.textOnPlate, TextAnchor.MiddleCenter, face: Face.Head);
                Stretch(label.rectTransform, P(4f, 6f), P(-4f, -1f));
                label.OneLine(cut: false);
                Image bar = MakeImage("Bar", plate.rectTransform, theme.barEmpty, true);
                Place(bar.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), P(0f, 3f), P(-10f, 3f));
                RectTransform inside = MakeRect("Inside", bar.rectTransform);
                Stretch(inside, P(1f, 1f), P(-1f, -1f));
                Image fill = MakeImage("Fill", inside, null, false);
                fill.color = new Color32(0xFF, 0xD8, 0x77, 0xFF);
                Stretch(fill.rectTransform, Vector2.zero, Vector2.zero);
                fill.rectTransform.anchorMax = new Vector2(0.4f, 1f);
                sign = plate.gameObject.AddComponent<StopSignView>();
                sign.Configure(label, fill.rectTransform);
                plate.gameObject.SetActive(false);
            }
            strip.ConfigureStops(crowd, sign);
            return true;
        }

        private static void EnsureStationCrowd(StringBuilder log)
        {
            StationCrowdDef def = AssetDatabase.LoadAssetAtPath<StationCrowdDef>(CrowdAssetPath);
            bool fresh = def == null;
            if (fresh) def = ScriptableObject.CreateInstance<StationCrowdDef>();
            if (def.passengers.Count == 0)
                foreach ((string who, float often) in new[] { ("Bowler", 1f), ("RedDress", 1f), ("Worker", 1f), ("Suitcase", 0.8f), ("TealCoat", 1f), ("Child", 0.5f) })
                    def.passengers.Add(Person("Passenger_" + who, often));
            if (def.porters.Count == 0) def.porters.Add(Person("Porter_Crate", 1f));
            if (!fresh) { EditorUtility.SetDirty(def); return; }
            AssetDatabase.CreateAsset(def, CrowdAssetPath);
            log.Append("station crowd; ");
        }

        private static CrowdPerson Person(string file, float weight)
        {
            CrowdPerson p = new CrowdPerson { name = file.Replace('_', ' '), weight = weight, walk = new List<Sprite>() };
            for (int i = 0; i < 4; i++)
                if (AssetDatabase.LoadAssetAtPath<Sprite>($"{PeopleDir}/{file}_Walk_{i}.png") is Sprite s) p.walk.Add(s);
            return p;
        }

        /// <summary>Steam whistle for the steam sets, horns for the later ones. Sets that have a sound keep it.</summary>
        private static void GiveSetsTheirHorn(StringBuilder log)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:TrainSetDef"))
            {
                TrainSetDef set = AssetDatabase.LoadAssetAtPath<TrainSetDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (set == null || set.HornSound != null) continue;
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioDir}/{(set.Tier >= 4 ? "Horn_Electric" : set.Tier == 3 ? "Horn_Diesel" : "Horn_Steam")}.wav");
                if (clip == null) continue;
                SerializedObject so = new SerializedObject(set);
                so.FindProperty("hornSound").objectReferenceValue = clip;
                so.FindProperty("hornSteam").boolValue = set.Tier < 3;
                so.ApplyModifiedPropertiesWithoutUndo();
                log.Append(set.name).Append("; ");
            }
        }
    }
}
