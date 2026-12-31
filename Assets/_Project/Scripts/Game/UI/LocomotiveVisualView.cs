using System.Collections.Generic;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Editable scene/prefab component for a locomotive in the bottom train strip.
    /// Swap sprites, resize, or move the SmokeEmitter anchor directly in PF_LocomotiveView or LocomotiveDef.
    /// </summary>
    public sealed class LocomotiveVisualView : MonoBehaviour
    {
        [Header("Locomotive Visual References")]
        [SerializeField] private RectTransform rootRect;
        [SerializeField] private UnityEngine.UI.Image bodyImage;
        [SerializeField] private RectTransform smokeEmitterAnchor;
        [SerializeField] private List<UnityEngine.UI.Image> steamPuffs = new List<UnityEngine.UI.Image>();

        [Header("Steam Puff Motion")]
        [SerializeField] private float movingDriftBack = 38f;
        [SerializeField] private float movingRiseHeight = 42f;
        [SerializeField] private float idleRiseHeight = 34f;

        private LocomotiveDef boundDefinition;
        private float animPhase;
        private int shownFrame = -1;

        public LocomotiveDef BoundDefinition => boundDefinition;

        public RectTransform RootRect => rootRect != null ? rootRect : (RectTransform)transform;
        public UnityEngine.UI.Image BodyImage => bodyImage;
        public RectTransform SmokeEmitterAnchor => smokeEmitterAnchor;
        public IReadOnlyList<UnityEngine.UI.Image> SteamPuffs => steamPuffs;

        public void ConfigureReferences(RectTransform root, UnityEngine.UI.Image body,
            RectTransform emitter, List<UnityEngine.UI.Image> puffs)
        {
            rootRect = root;
            bodyImage = body;
            smokeEmitterAnchor = emitter;
            steamPuffs = puffs ?? new List<UnityEngine.UI.Image>();
        }

        public void ApplyDefinition(LocomotiveDef def)
        {
            if (def == null) return;
            boundDefinition = def;

            RectTransform rt = RootRect;
            if (rt != null)
                rt.sizeDelta = def.VisualSize;

            if (bodyImage != null)
            {
                if (def.SideViewSprite != null)
                    bodyImage.sprite = def.SideViewSprite;
                bodyImage.color = def.VisualTint;
            }

            if (smokeEmitterAnchor != null)
                smokeEmitterAnchor.anchoredPosition = def.SmokeEmitterOffset;
            shownFrame = -1;
        }

        /// <summary>Size from the train layout; moves the smoke point to match (sprite-pixel smoke point when set).</summary>
        public void ApplySize(Vector2 size, float pixelScale)
        {
            RectTransform rt = RootRect;
            if (rt != null && rt.sizeDelta != size) rt.sizeDelta = size;
            if (smokeEmitterAnchor == null || boundDefinition == null) return;
            Vector2 p;
            if (boundDefinition.HasSmokePoint) p = boundDefinition.SmokePointPx * pixelScale;
            else
            {
                Vector2 legacy = boundDefinition.VisualSize;
                Vector2 o = boundDefinition.SmokeEmitterOffset;
                p = new Vector2(o.x / Mathf.Max(1f, legacy.x) * size.x, o.y / Mathf.Max(1f, legacy.y) * size.y);
            }
            smokeEmitterAnchor.anchoredPosition = p;
        }

        /// <summary>Plays the Look frames (wheels). <paramref name="groundSpritePxPerSec"/> = ground speed in sprite pixels per second.</summary>
        public void TickAnimation(float dt, float groundSpritePxPerSec, bool moving)
        {
            if (boundDefinition == null || bodyImage == null) return;
            TrainSpriteLook look = boundDefinition.Look;
            if (look.FrameCount < 2) return;
            animPhase += look.FramesPerSecond(groundSpritePxPerSec, moving) * dt;
            if (animPhase > 1e6f) animPhase -= 1e6f;
            int f = Mathf.FloorToInt(animPhase);
            if (f == shownFrame) return;
            shownFrame = f;
            bodyImage.sprite = look.GetFrame(f, boundDefinition.SideViewSprite);
        }

        [Header("Horn")]
        [Tooltip("Clouds of steam the whistle blows out of the chimney, one after the other.")]
        [SerializeField, Range(0, 24)] private int whistlePuffs = 11;
        [SerializeField] private float whistleSeconds = 1.1f;
        [Tooltip("How high the steam shoots (strip pixels).")]
        [SerializeField] private float whistleHeight = 46f;

        private readonly List<UnityEngine.UI.Image> whistle = new List<UnityEngine.UI.Image>();
        private float whistleStart = -99f;

        /// <summary>The steam whistle: a jet of steam from the chimney. <paramref name="ago"/>: as if it blew that many seconds ago (for pictures).</summary>
        public void BlowSteam(float ago = 0f) => whistleStart = Time.unscaledTime - ago;

        private void AnimateWhistle(float time, bool isMoving, Color light)
        {
            float since = time - whistleStart, life = 0.8f;
            bool on = since >= 0f && since < whistleSeconds + life && steamPuffs != null && steamPuffs.Count > 0 && steamPuffs[0] != null;
            if (on && whistle.Count == 0)
                for (int i = 0; i < whistlePuffs; i++)
                {
                    UnityEngine.UI.Image puff = Instantiate(steamPuffs[0], steamPuffs[0].transform.parent, false);
                    puff.name = "WhistlePuff";
                    puff.gameObject.hideFlags = HideFlags.DontSave;
                    puff.raycastTarget = false;
                    whistle.Add(puff);
                }
            for (int i = 0; i < whistle.Count; i++)
            {
                UnityEngine.UI.Image puff = whistle[i];
                if (puff == null) continue;
                float t = on ? (since - whistleSeconds * i / whistle.Count) / life : -1f;
                bool shows = t > 0f && t < 1f;
                if (puff.gameObject.activeSelf != shows) puff.gameObject.SetActive(shows);
                if (!shows) continue;
                float up = 1f - (1f - t) * (1f - t), side = ((i * 37) % 7 - 3) * 2.2f;
                puff.rectTransform.anchoredPosition = new Vector2(side * up - (isMoving ? t * movingDriftBack * 1.6f : 0f), up * whistleHeight);
                puff.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.6f, 2f, up);
                puff.color = new Color(light.r, light.g, light.b, (1f - t) * 0.9f);
            }
        }

        public void AnimateSteam(float unscaledTime, bool isMoving, bool isBrokenDown, Color smokeBaseColor)
        {
            AnimateWhistle(unscaledTime, isMoving, smokeBaseColor);
            if (steamPuffs == null || steamPuffs.Count == 0) return;

            float count = steamPuffs.Count;
            if (isMoving)
            {
                for (int i = 0; i < steamPuffs.Count; i++)
                {
                    UnityEngine.UI.Image puff = steamPuffs[i];
                    if (puff == null) continue;
                    float t = Mathf.Repeat(unscaledTime * 1.4f + (i / count), 1f);
                    puff.rectTransform.anchoredPosition = new Vector2(-t * movingDriftBack, t * movingRiseHeight);
                    puff.color = new Color(smokeBaseColor.r, smokeBaseColor.g, smokeBaseColor.b, (1f - t) * 0.68f);
                }
            }
            else
            {
                float rate = isBrokenDown ? 0.9f : 0.45f;
                float alpha = isBrokenDown ? 0.75f : 0.30f;
                for (int i = 0; i < steamPuffs.Count; i++)
                {
                    UnityEngine.UI.Image puff = steamPuffs[i];
                    if (puff == null) continue;
                    float t = Mathf.Repeat(unscaledTime * rate + (i / count), 1f);
                    puff.rectTransform.anchoredPosition = new Vector2(0f, t * idleRiseHeight);
                    puff.color = new Color(smokeBaseColor.r, smokeBaseColor.g, smokeBaseColor.b, (1f - t) * alpha);
                }
            }
        }
    }
}
