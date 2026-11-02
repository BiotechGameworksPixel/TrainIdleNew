using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Editable scene/prefab component for an attached wagon in the bottom train strip.
    /// Driven by PF_WagonView (or WagonDef.VisualPrefabOverride) and WagonDef.SideViewSprite.
    /// </summary>
    public sealed class WagonVisualView : MonoBehaviour
    {
        [Header("Wagon Visual References")]
        [SerializeField] private RectTransform rootRect;
        [SerializeField] private UnityEngine.UI.Image bodyImage;
        [SerializeField] private WagonDef previewDefinition;

        public RectTransform RootRect => rootRect != null ? rootRect : (RectTransform)transform;
        public UnityEngine.UI.Image BodyImage => bodyImage;
        public WagonDef PreviewDefinition => previewDefinition;

        public void ConfigureReferences(RectTransform root, UnityEngine.UI.Image body)
        {
            rootRect = root;
            bodyImage = body;
        }

        public void ApplyDefinition(WagonDef def)
        {
            previewDefinition = def;
            if (def == null) return;

            RectTransform rt = RootRect;
            if (rt != null)
                rt.sizeDelta = def.VisualSize;

            if (bodyImage != null)
            {
                if (def.SideViewSprite != null)
                    bodyImage.sprite = def.SideViewSprite;
                bodyImage.color = def.VisualTint;
            }
        }
    }
}
