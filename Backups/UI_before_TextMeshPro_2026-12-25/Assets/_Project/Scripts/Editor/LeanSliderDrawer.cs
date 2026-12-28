using TrainIdle.Data;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// [LeanSlider("Comfort", "Crowds")] float: a −1..1 slider with the knob in the middle by default and a word at
    /// each end, plus a "Middle" button. Used for the town sliders on StationDef.
    /// </summary>
    [CustomPropertyDrawer(typeof(LeanSliderAttribute))]
    public sealed class LeanSliderDrawer : PropertyDrawer
    {
        private const float Line = 18f;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => Line * 2f + 4f;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            LeanSliderAttribute a = (LeanSliderAttribute)attribute;
            if (property.propertyType != SerializedPropertyType.Float)
            {
                EditorGUI.LabelField(position, label.text, "LeanSlider needs a float.");
                return;
            }
            EditorGUI.BeginProperty(position, label, property);
            Rect top = new Rect(position.x, position.y, position.width, Line);
            Rect field = EditorGUI.PrefixLabel(top, label);
            Rect slider = new Rect(field.x, field.y, field.width - 58f, Line);
            Rect middle = new Rect(slider.xMax + 4f, field.y, 54f, Line);
            EditorGUI.BeginChangeCheck();
            float v = GUI.HorizontalSlider(slider, Mathf.Clamp(property.floatValue, -1f, 1f), -1f, 1f);
            if (EditorGUI.EndChangeCheck()) property.floatValue = Mathf.Round(v * 20f) / 20f;
            if (GUI.Button(middle, "Middle", EditorStyles.miniButton)) property.floatValue = 0f;

            Rect under = new Rect(slider.x, position.y + Line + 2f, slider.width, Line);
            GUIStyle left = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.UpperLeft };
            GUIStyle right = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.UpperRight };
            GUIStyle mid = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.UpperCenter };
            float f = property.floatValue;
            EditorGUI.LabelField(under, "◄ " + a.Left, left);
            EditorGUI.LabelField(under, a.Right + " ►", right);
            EditorGUI.LabelField(under, Mathf.Abs(f) < 0.05f ? "balanced" : f < 0f ? $"{-f * 100f:0}% {a.Left.ToLower()}" : $"{f * 100f:0}% {a.Right.ToLower()}", mid);
            EditorGUI.EndProperty();
        }
    }
}
