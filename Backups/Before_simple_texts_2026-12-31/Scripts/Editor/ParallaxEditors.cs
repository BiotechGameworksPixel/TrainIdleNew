using TrainIdle.Data;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>Inspector for a parallax background: a big "open in simulator" button, then the normal fields.</summary>
    [CustomEditor(typeof(ParallaxBackgroundDef))]
    public sealed class ParallaxBackgroundDefEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            ParallaxBackgroundDef d = (ParallaxBackgroundDef)target;
            if (GUILayout.Button("Open in Parallax Simulator", GUILayout.Height(28f))) ParallaxSimulatorWindow.Open(d);
            EditorGUILayout.HelpBox($"{d.layers.Count} layers. Edit them in the simulator for a live preview; the fields below edit the same data.", MessageType.None);
            EditorGUI.BeginChangeCheck();
            DrawDefaultInspector();
            if (EditorGUI.EndChangeCheck()) d.MarkChanged();
        }
    }

    /// <summary>[ParallaxFactor]: logarithmic slider + exact number field, so 0.001 → 0.01 is as easy to set as 0.1 → 1.</summary>
    [CustomPropertyDrawer(typeof(ParallaxFactorAttribute))]
    public sealed class ParallaxFactorDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.Float) { EditorGUI.PropertyField(position, property, label); return; }
            label = EditorGUI.BeginProperty(position, label, property);
            Rect r = EditorGUI.PrefixLabel(position, label);
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            float v = property.floatValue;
            Rect field = new Rect(r.xMax - 64f, r.y, 64f, EditorGUIUtility.singleLineHeight);
            Rect slider = new Rect(r.x, r.y, r.width - 70f, EditorGUIUtility.singleLineHeight);
            float t = ParallaxDepth.ToSlider(v);
            float nt = GUI.HorizontalSlider(slider, t, 0f, 1f);
            float nv = v;
            if (!Mathf.Approximately(nt, t)) nv = ParallaxDepth.FromSlider(nt);
            float typed = EditorGUI.FloatField(field, v);
            if (!Mathf.Approximately(typed, v)) nv = Mathf.Max(0f, typed);
            if (!Mathf.Approximately(nv, v)) property.floatValue = nv;
            EditorGUI.indentLevel = indent;
            EditorGUI.EndProperty();
        }
    }
}
