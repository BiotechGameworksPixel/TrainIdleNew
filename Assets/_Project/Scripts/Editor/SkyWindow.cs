using System;
using System.Collections.Generic;
using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// TrainIdle ▸ Art ▸ Sky And Weather: pick an hour, a moon and a weather and see them on the train strip in the Scene
    /// and Game views, also while the game runs. Below: the colours of the hour, how long day and night last, how often
    /// each weather comes, and what the light does with each layer of the landscape.
    /// </summary>
    public sealed class SkyWindow : EditorWindow
    {
        private static readonly (string label, float hour)[] Hours =
            { ("Dawn", 5.4f), ("Sunrise", 6.6f), ("Morning", 9f), ("Noon", 12.5f), ("Golden", 18f), ("Sunset", 19.1f), ("Dusk", 20f), ("Night", 23.5f) };

        [SerializeField] private SkyDef sky;
        [SerializeField] private Vector2 scroll;
        [SerializeField] private bool foldColours = true, foldDay, foldWeathers, foldLight, foldLayers = true;
        [SerializeField] private float speed = 0.4f;
        private SerializedObject so;
        private Texture2D strip;
        private int stripVersion = -1;
        private int dragKey = -1;

        [MenuItem("TrainIdle/Art/Sky And Weather", priority = 44)]
        public static void Open()
        {
            SkyWindow w = GetWindow<SkyWindow>();
            w.titleContent = new GUIContent("Sky and weather", EditorGUIUtility.IconContent("d_DirectionalLight Icon").image);
            w.minSize = new Vector2(430f, 420f);
            w.Show();
        }

        private void OnEnable()
        {
            if (sky == null) sky = AssetDatabase.LoadAssetAtPath<SkyDef>(SkyContent.SkyPath);
            Undo.undoRedoPerformed += Changed;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= Changed;
            SkyView.PlayInEditor = false;
            if (strip != null) DestroyImmediate(strip);
        }

        private void Changed()
        {
            if (sky != null) sky.MarkChanged();
            Repaint();
        }

        private void OnInspectorUpdate()
        {
            if (Application.isPlaying || SkyView.PlayInEditor) Repaint();
        }

        private static SkyView Live => FindFirstObjectByType<SkyView>();

        private void OnGUI()
        {
            if (sky == null)
            {
                EditorGUILayout.HelpBox("There is no sky yet.", MessageType.Info);
                if (GUILayout.Button("Make it")) { Debug.Log("[TrainIdle] " + SkyContent.Ensure()); sky = AssetDatabase.LoadAssetAtPath<SkyDef>(SkyContent.SkyPath); }
                return;
            }
            if (so == null || so.targetObject != sky) so = new SerializedObject(sky);
            so.Update();
            scroll = EditorGUILayout.BeginScrollView(scroll);
            Preview();
            Colours();
            Day();
            Weathers();
            LightAndShadow();
            Layers();
            EditorGUILayout.Space(8f);
            EditorGUILayout.EndScrollView();
            if (so.ApplyModifiedProperties()) sky.MarkChanged();
        }

        // ------------------------------------------------------------------ What the strip shows

        private void Preview()
        {
            SkyView view = Live;
            bool playing = Application.isPlaying;
            float hour = SkyTest.Hour >= 0f ? SkyTest.Hour : view != null ? view.Hour : 12f;
            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField(playing ? "Try it in the running game" : "Try it (look at the Scene or Game view)", EditorStyles.boldLabel);

            Rect r = GUILayoutUtility.GetRect(10f, 58f, GUILayout.ExpandWidth(true));
            r.xMin += 6f; r.xMax -= 6f;
            DrawDay(r, hour);

            EditorGUILayout.BeginHorizontal();
            foreach ((string label, float h) in Hours) if (GUILayout.Button(label, EditorStyles.miniButton)) Show(h);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"{(int)hour:00}:{(int)(hour * 60f) % 60:00}", GUILayout.Width(40f));
            bool run = playing ? SkyTest.Speed > 0f : SkyView.PlayInEditor;
            bool now = GUILayout.Toggle(run, run ? "Pause" : "Play", EditorStyles.miniButton, GUILayout.Width(56f));
            float faster = EditorGUILayout.Slider(new GUIContent("Hours per second"), speed, 0f, 4f);
            if (now != run || !Mathf.Approximately(faster, speed))
            {
                speed = faster;
                if (!playing) SkyView.PlayInEditor = now;
                if (now && SkyTest.Hour < 0f) SkyTest.Hour = hour;
                SkyTest.Speed = now ? speed : 0f;
                SkyTest.Version++;
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel("Weather");
            int column = 0;
            EditorGUILayout.BeginVertical();
            EditorGUILayout.BeginHorizontal();
            foreach (WeatherKind k in Enum.GetValues(typeof(WeatherKind)))
            {
                if (column++ == 4) { EditorGUILayout.EndHorizontal(); EditorGUILayout.BeginHorizontal(); }
                bool on = SkyTest.Weather == k;
                if (GUILayout.Toggle(on, k.ToString(), EditorStyles.miniButton) && !on) ShowWeather(k);
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();

            EditorGUI.BeginChangeCheck();
            float moon = SkyTest.Moon >= 0f ? SkyTest.Moon : view != null ? view.Moon : 0.5f;
            moon = EditorGUILayout.Slider(new GUIContent("Moon: " + SkyClock.MoonName(moon).ToLowerInvariant()), moon, 0f, 0.999f);
            if (EditorGUI.EndChangeCheck()) { SkyTest.Moon = moon; SkyTest.Version++; }
            SkyTest.Wet = Amount("Wet land", SkyTest.Wet);
            SkyTest.White = Amount("Snow on the land", SkyTest.White);
            SkyTest.Rainbow = Amount("Rainbow", SkyTest.Rainbow);
            SkyTest.Aurora = Amount("Northern lights", SkyTest.Aurora);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Lightning", EditorStyles.miniButton)) { SkyTest.Lightning = true; SkyTest.Version++; if (!playing) SkyView.PlayInEditor = true; }
            if (GUILayout.Button(playing ? "Back to the game's own sky" : "Back to the painted evening", EditorStyles.miniButton))
            {
                SkyView.PlayInEditor = false;
                if (playing) SkyTest.FollowTheClock();
                else SkyTest.AsPainted();
            }
            EditorGUILayout.EndHorizontal();
        }

        private static float Amount(string label, float value)
        {
            EditorGUI.BeginChangeCheck();
            float v = EditorGUILayout.Slider(label, Mathf.Max(0f, value), 0f, 1f);
            if (!EditorGUI.EndChangeCheck()) return value;
            SkyTest.Version++;
            return v;
        }

        private static void Show(float hour)
        {
            SkyTest.Hour = Mathf.Clamp(hour, 0f, 23.99f);
            SkyTest.Speed = 0f;
            SkyView.PlayInEditor = false;
            SkyTest.Version++;
        }

        private void ShowWeather(WeatherKind k)
        {
            SkyTest.Weather = k;
            WeatherMix m = sky.MixOf(k);
            if (!Application.isPlaying)
            {
                // Standing still, the land can't get wet or white by itself.
                SkyTest.Wet = Mathf.Clamp01(m.rain * 2.4f);
                SkyTest.White = m.snow > 0.05f ? Mathf.Clamp01(0.45f + m.snow * 0.8f) : 0f;
            }
            SkyTest.Version++;
        }

        /// <summary>The whole day as a picture; click to go to an hour, drag the marks below to move colours.</summary>
        private void DrawDay(Rect r, float hour)
        {
            const int W = 192, H = 12;
            if (strip == null || stripVersion != sky.Version)
            {
                if (strip == null) strip = new Texture2D(W, H, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
                for (int x = 0; x < W; x++)
                {
                    SkyKey k = sky.At((x + 0.5f) / W * 24f);
                    for (int y = 0; y < H; y++)
                    {
                        float t = y / (H - 1f);
                        strip.SetPixel(x, y, t < 0.5f ? Color.Lerp(k.horizon, k.middle, t * 2f) : Color.Lerp(k.middle, k.top, t * 2f - 1f));
                    }
                }
                strip.Apply();
                stripVersion = sky.Version;
            }
            Rect picture = new Rect(r.x, r.y, r.width, 40f), marks = new Rect(r.x, r.y + 41f, r.width, 15f);
            GUI.DrawTexture(picture, strip, ScaleMode.StretchToFill, false);
            float X(float h) => r.x + h / 24f * r.width;
            EditorGUI.DrawRect(new Rect(X(hour) - 1f, r.y - 2f, 3f, 44f), Color.black);
            EditorGUI.DrawRect(new Rect(X(hour), r.y - 2f, 1f, 44f), Color.white);

            Event e = Event.current;
            int chosen = NearestKey(hour);
            for (int i = 0; i < sky.keys.Count; i++)
            {
                Rect m = new Rect(X(sky.keys[i].hour) - 4f, marks.y + 1f, 9f, 12f);
                EditorGUI.DrawRect(m, i == chosen ? new Color(1f, 0.8f, 0.3f) : new Color(0.55f, 0.55f, 0.55f));
                Color c = sky.keys[i].middle; c.a = 1f;
                EditorGUI.DrawRect(new Rect(m.x + 1f, m.y + 1f, m.width - 2f, m.height - 2f), c);
                EditorGUIUtility.AddCursorRect(m, MouseCursor.ResizeHorizontal);
                if (e.type == EventType.MouseDown && e.button == 0 && m.Contains(e.mousePosition)) { dragKey = i; Show(sky.keys[i].hour); Undo.RecordObject(sky, "Move sky colours"); e.Use(); }
            }
            if (e.type == EventType.MouseDrag && dragKey >= 0 && dragKey < sky.keys.Count)
            {
                float low = dragKey > 0 ? sky.keys[dragKey - 1].hour + 0.1f : 0f, high = dragKey < sky.keys.Count - 1 ? sky.keys[dragKey + 1].hour - 0.1f : 23.9f;
                SkyKey k = sky.keys[dragKey];
                k.hour = Mathf.Clamp(Mathf.Round((e.mousePosition.x - r.x) / r.width * 240f) / 10f, low, high);
                sky.keys[dragKey] = k;
                Touch();
                Show(k.hour);
                e.Use();
            }
            else if (e.button == 0 && picture.Contains(e.mousePosition) && (e.type == EventType.MouseDown || (e.type == EventType.MouseDrag && dragKey < 0)))
            {
                Show((e.mousePosition.x - r.x) / r.width * 24f);
                e.Use();
                Repaint();
            }
            if (e.rawType == EventType.MouseUp) dragKey = -1;
        }

        private int NearestKey(float hour)
        {
            int best = -1;
            float d = 99f;
            for (int i = 0; i < sky.keys.Count; i++)
            {
                float x = Mathf.Abs(Mathf.DeltaAngle(sky.keys[i].hour * 15f, hour * 15f));
                if (x < d) { d = x; best = i; }
            }
            return best;
        }

        private void Touch()
        {
            EditorUtility.SetDirty(sky);
            sky.MarkChanged();
            so.Update();
        }

        // ------------------------------------------------------------------ Settings

        private static bool Fold(bool open, string title)
        {
            EditorGUILayout.Space(6f);
            return EditorGUILayout.Foldout(open, title, true, EditorStyles.foldoutHeader);
        }

        private void Props(params string[] names)
        {
            foreach (string n in names) EditorGUILayout.PropertyField(so.FindProperty(n), true);
        }

        private void Colours()
        {
            float hour = SkyTest.Hour >= 0f ? SkyTest.Hour : 12f;
            int i = NearestKey(hour);
            foldColours = Fold(foldColours, i >= 0 ? $"Colours at {(int)sky.keys[i].hour:00}:{(int)(sky.keys[i].hour * 60f) % 60:00}" : "Colours");
            if (!foldColours || i < 0) return;
            SerializedProperty key = so.FindProperty("keys").GetArrayElementAtIndex(i);
            SerializedProperty end = key.GetEndProperty();
            SerializedProperty p = key.Copy();
            bool enter = true;
            while (p.NextVisible(enter) && !SerializedProperty.EqualContents(p, end)) { enter = false; EditorGUILayout.PropertyField(p, true); }
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Add colours at this hour", EditorStyles.miniButton))
            {
                so.ApplyModifiedProperties();
                Undo.RecordObject(sky, "Add sky colours");
                SkyKey k = sky.At(hour);
                k.hour = Mathf.Round(hour * 10f) / 10f;
                if (!sky.keys.Exists(x => Mathf.Abs(x.hour - k.hour) < 0.05f)) sky.keys.Add(k);
                sky.keys.Sort((a, b) => a.hour.CompareTo(b.hour));
                Touch();
            }
            using (new EditorGUI.DisabledScope(sky.keys.Count < 4))
                if (GUILayout.Button("Remove these", EditorStyles.miniButton)) { Undo.RecordObject(sky, "Remove sky colours"); sky.keys.RemoveAt(i); Touch(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button("All colours as they were", EditorStyles.miniButton) && EditorUtility.DisplayDialog("Sky and weather", "Put all colours back to the ones the game came with?", "Put back", "Cancel"))
            {
                Undo.RecordObject(sky, "Reset sky colours");
                SkyContent.ResetKeys(sky);
                Touch();
                GUIUtility.ExitGUI();
            }
            EditorGUILayout.EndHorizontal();
        }

        private void Day()
        {
            foldDay = Fold(foldDay, "Length of the day, sun and moon");
            if (!foldDay) return;
            Props("dayMinutes");
            float sum = sky.dawnShare + sky.dayShare + sky.eveningShare + sky.nightShare;
            foreach ((string name, string label) in new[] { ("dawnShare", "Dawn"), ("dayShare", "Day"), ("eveningShare", "Golden hour and dusk"), ("nightShare", "Night") })
            {
                SerializedProperty p = so.FindProperty(name);
                EditorGUILayout.Slider(p, 1f, 100f, new GUIContent($"{label} ({p.floatValue / sum * sky.dayMinutes:0.#} min)", "Its share of the day, compared to the others."));
            }
            Props("sunrise", "sunset", "moonrise", "moonset", "nightsPerMoon");
        }

        private void Weathers()
        {
            foldWeathers = Fold(foldWeathers, "Weathers");
            if (!foldWeathers) return;
            Props("weatherMinutes", "changeSeconds", "moreClouds", "treeSway");
            SerializedProperty list = so.FindProperty("weathers");
            float sum = 0f;
            foreach (WeatherDef w in sky.weathers) sum += w.temperate;
            for (int i = 0; i < list.arraySize; i++)
            {
                SerializedProperty w = list.GetArrayElementAtIndex(i);
                WeatherDef d = sky.weathers[i];
                EditorGUILayout.BeginHorizontal();
                w.isExpanded = EditorGUILayout.Foldout(w.isExpanded, $"{d.kind}  ({(sum > 0f ? d.temperate / sum * 100f : 0f):0} % in temperate land)", true);
                if (GUILayout.Button("Show", EditorStyles.miniButton, GUILayout.Width(50f))) ShowWeather(d.kind);
                EditorGUILayout.EndHorizontal();
                if (!w.isExpanded) continue;
                EditorGUI.indentLevel++;
                foreach (string n in new[] { "rain", "snow", "wind", "fog", "cover", "leaves" }) EditorGUILayout.PropertyField(w.FindPropertyRelative("mix." + n));
                foreach (string n in new[] { "lightning", "temperate", "cold", "hot", "mountain", "coastal" }) EditorGUILayout.PropertyField(w.FindPropertyRelative(n));
                EditorGUI.indentLevel--;
            }
            Props("snowByMonth", "wetSeconds", "drySeconds", "whiteSeconds", "meltSeconds", "rainbowSeconds", "lightningEvery");
            if (GUILayout.Button("All weathers as they were", EditorStyles.miniButton) && EditorUtility.DisplayDialog("Sky and weather", "Put all weathers back to the ones the game came with?", "Put back", "Cancel"))
            {
                Undo.RecordObject(sky, "Reset weathers");
                SkyContent.ResetWeathers(sky);
                Touch();
                GUIUtility.ExitGUI();
            }
        }

        private void LightAndShadow()
        {
            foldLight = Fold(foldLight, "Light and shadow");
            if (foldLight) Props("sunRays", "windowGlow", "windowGlass", "windowEvery", "windowDims", "windowDimDepth", "houseLightsOut", "windowFade", "personEvery", "personComes", "personSpeed", "personDarkness", "cloudShadows", "castShadows", "greenAtNoon", "lamp");
        }

        /// <summary>What the light does with each layer of the background on the strip.</summary>
        private void Layers()
        {
            ParallaxBackgroundView view = FindFirstObjectByType<ParallaxBackgroundView>();
            ParallaxBackgroundDef def = view != null ? view.Active : null;
            foldLayers = Fold(foldLayers, def != null ? $"Layers of {def.name}" : "Layers");
            if (!foldLayers || def == null) return;
            EditorGUI.BeginChangeCheck();
            bool keep = EditorGUILayout.Toggle(new GUIContent("Keep as painted", "No day and night and no weather on this background."), def.keepPaintedSky);
            float green = EditorGUILayout.Slider(new GUIContent("Green at noon", "0 = the background keeps its painted colours all day (autumn). 1 = it turns summer green towards noon."), def.greenAtNoon, 0f, 1f);
            float horizon = EditorGUILayout.FloatField(new GUIContent($"Horizon (0 = found: {SkyLayers.HorizonOf(def):0})", "Height in pixels where the land ends: the sun sets behind it."), def.horizon);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(def, "Sky settings of the background");
                def.keepPaintedSky = keep;
                def.greenAtNoon = green;
                def.horizon = Mathf.Max(0f, horizon);
                EditorUtility.SetDirty(def);
                def.MarkChanged();
            }
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Layer", EditorStyles.miniLabel, GUILayout.MinWidth(90f));
            GUILayout.Label(new GUIContent("Is", "What the light treats it as"), EditorStyles.miniLabel, GUILayout.Width(110f));
            GUILayout.Label(new GUIContent("Sways", "Bends in the wind"), EditorStyles.miniLabel, GUILayout.Width(80f));
            GUILayout.Label(new GUIContent("Shadow", "On the ground beside the track"), EditorStyles.miniLabel, GUILayout.Width(80f));
            EditorGUILayout.EndHorizontal();
            foreach (ParallaxLayerDef l in def.layers)
            {
                if (l == null) continue;
                EditorGUI.BeginChangeCheck();
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(l.name, GUILayout.MinWidth(90f));
                ParallaxLightKind kind = (ParallaxLightKind)Pick((int)l.light, typeof(ParallaxLightKind), SkyLayers.KindOf(l).ToString(), 110f);
                ParallaxSwitch sway = (ParallaxSwitch)Pick((int)l.sway, typeof(ParallaxSwitch), SkyLayers.SwayOf(l) > 0f ? "yes" : "no", 80f);
                ParallaxSwitch shadow = (ParallaxSwitch)Pick((int)l.shadow, typeof(ParallaxSwitch), SkyLayers.ThrowsShadow(l) ? "yes" : "no", 80f);
                EditorGUILayout.EndHorizontal();
                if (!EditorGUI.EndChangeCheck()) continue;
                Undo.RecordObject(def, "Sky settings of a layer");
                l.light = kind;
                l.sway = sway;
                l.shadow = shadow;
                EditorUtility.SetDirty(def);
                def.MarkChanged();
            }
        }

        private static readonly Dictionary<(Type, string), string[]> names = new Dictionary<(Type, string), string[]>();

        /// <summary>A choice whose "Auto" says what was found.</summary>
        private static int Pick(int value, Type type, string found, float width)
        {
            if (!names.TryGetValue((type, found), out string[] shown))
            {
                shown = Enum.GetNames(type);
                shown[0] = $"Auto ({found.ToLowerInvariant()})";
                names[(type, found)] = shown;
            }
            return EditorGUILayout.Popup(value, shown, GUILayout.Width(width));
        }
    }
}
