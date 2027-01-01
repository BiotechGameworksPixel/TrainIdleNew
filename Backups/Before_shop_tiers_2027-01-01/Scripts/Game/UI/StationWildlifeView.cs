using System.Collections.Generic;
using TrainIdle.Data;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Birds on the station building in the bottom strip (see <see cref="PerchedBirdFlock"/>): they sit on the perches,
    /// fly off as the train rolls in, come back while it waits and scatter when it leaves. Lives on the station root;
    /// <see cref="BottomStripWorldView"/> starts a visit when a station comes into view and ticks it every frame.
    /// Settings: a <see cref="StationWildlifeDef"/> (default here, or per station on the StationDef).
    /// Edit everything in TrainIdle ▸ Art ▸ Wildlife Editor.
    /// </summary>
    public sealed class StationWildlifeView : MonoBehaviour
    {
        [Tooltip("Default birds for every station (a StationDef can use its own).")]
        [SerializeField] private StationWildlifeDef settings;
        [Tooltip("The station building image: perches are placed on its rectangle.")]
        [SerializeField] private Image building;
        [Tooltip("Container the birds are drawn in (on top of the building).")]
        [SerializeField] private RectTransform birdLayer;
        [Tooltip("Turn the station birds off without removing anything.")]
        [SerializeField] private bool birdsEnabled = true;

        private readonly PerchedBirdFlock flock = new PerchedBirdFlock();
        private readonly List<Image> pool = new List<Image>();
        private readonly List<Vector2> perchLocal = new List<Vector2>();
        private Vector2 lastBuildingSize;
        private int visitCounter;
        private bool active;

        public StationWildlifeDef Settings => settings;
        public PerchedBirdFlock Flock => flock;

        public void Configure(StationWildlifeDef def, Image buildingImage, RectTransform layer)
        {
            settings = def;
            building = buildingImage;
            birdLayer = layer;
        }

        /// <summary>A station came into view (or the game started at one).</summary>
        public void BeginVisit(StationDef station, bool trainDocked)
        {
            active = true;
            visitCounter++;
            if (!birdsEnabled || birdLayer == null || (station != null && station.NoBirds)) { flock.Clear(); Draw(); return; }
            StationWildlifeDef def = station != null && station.WildlifeOverride != null ? station.WildlifeOverride : settings;
            ComputePerches(station, def);
            int seed = unchecked((station != null && station.Id != null ? station.Id.GetHashCode() : 7) * 31 + visitCounter * 7919 + System.Environment.TickCount);
            flock.Begin(def, perchLocal, seed, trainDocked);
            lastStation = station;
            Draw();
        }

        private StationDef lastStation;

        /// <summary>Station left the view.</summary>
        public void EndVisit()
        {
            if (!active) return;
            active = false;
            flock.Clear();
            Draw();
        }

        /// <summary>Every frame while the station is visible. <paramref name="trainNoseWorld"/> = world position of the train's front.</summary>
        public void Tick(float dt, Vector3 trainNoseWorld, bool trainMoving, bool trainDocked)
        {
            if (!active || birdLayer == null) return;
            if (building != null && building.rectTransform.rect.size != lastBuildingSize)
            {
                ComputePerches(lastStation, flock.Settings);
                flock.SetPerches(perchLocal);
            }
            float noseX = ToLayer(trainNoseWorld).x - BuildingOrigin().x;
            flock.Update(dt, noseX, trainMoving, trainDocked);
            Draw();
        }

        /// <summary>Makes every sitting bird fly off now (e.g. on a whistle).</summary>
        public void StartleAll(Vector3 trainNoseWorld)
        {
            if (birdLayer == null) return;
            flock.StartleAll(ToLayer(trainNoseWorld).x - BuildingOrigin().x);
        }

        // ------------------------------------------------------------------ Layout

        /// <summary>A world point in the bird layer's space, measured from its bottom-left corner (where the birds are anchored).</summary>
        private Vector2 ToLayer(Vector3 world) => (Vector2)birdLayer.InverseTransformPoint(world) - birdLayer.rect.min;

        /// <summary>Bottom-left of the building in the bird layer's space (perch 0,0).</summary>
        private Vector2 BuildingOrigin()
        {
            if (building == null || birdLayer == null) return Vector2.zero;
            Rect r = building.rectTransform.rect;
            return ToLayer(building.rectTransform.TransformPoint(new Vector3(r.xMin, r.yMin, 0f)));
        }

        private void ComputePerches(StationDef station, StationWildlifeDef def)
        {
            perchLocal.Clear();
            if (building == null) return;
            Rect r = building.rectTransform.rect;
            lastBuildingSize = r.size;
            IReadOnlyList<Vector2> norm = station != null && station.BirdPerches != null && station.BirdPerches.Count > 0
                ? station.BirdPerches
                : def != null ? def.perches : null;
            if (norm == null) return;
            foreach (Vector2 n in norm) perchLocal.Add(new Vector2(Mathf.Round(n.x * r.width), Mathf.Round(n.y * r.height)));
        }

        // ------------------------------------------------------------------ Drawing

        private void Draw()
        {
            IReadOnlyList<PerchedBirdFlock.Bird> birds = flock.Birds;
            Vector2 origin = BuildingOrigin();
            int used = 0;
            for (int i = 0; i < birds.Count; i++)
            {
                PerchedBirdFlock.Bird b = birds[i];
                Sprite s = PerchedBirdFlock.SpriteFor(b);
                if (s == null) continue;
                Image img = GetImage(used++);
                if (img.sprite != s) img.sprite = s;
                RectTransform rt = img.rectTransform;
                float k = b.Species != null ? b.Species.scale : 1f;
                rt.sizeDelta = new Vector2(Mathf.Round(s.rect.width * k), Mathf.Round(s.rect.height * k));
                Vector2 p = origin + PerchedBirdFlock.DrawPosition(b);
                rt.anchoredPosition = new Vector2(Mathf.Round(p.x), Mathf.Round(p.y));
                rt.localScale = new Vector3(PerchedBirdFlock.Mirrored(b) ? -1f : 1f, 1f, 1f);
                float shade = 1f + b.Shade;
                Color c = new Color(shade, shade, shade, 1f);
                if (img.color != c) img.color = c;
                if (!img.gameObject.activeSelf) img.gameObject.SetActive(true);
            }
            for (int i = used; i < pool.Count; i++)
                if (pool[i] != null && pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false);
        }

        private Image GetImage(int index)
        {
            while (pool.Count <= index)
            {
                GameObject go = new GameObject("Bird", typeof(RectTransform));
                go.hideFlags = HideFlags.DontSave;
                RectTransform rt = (RectTransform)go.transform;
                rt.SetParent(birdLayer, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.zero;
                rt.pivot = new Vector2(0.5f, 0f);
                Image img = go.AddComponent<Image>();
                img.raycastTarget = false;
                // Same (smooth pixel) material as the building, so birds glide like the station they sit on.
                if (building != null && building.material != building.defaultMaterial) img.material = building.material;
                pool.Add(img);
            }
            return pool[index];
        }

        private void OnDisable()
        {
            // Station hidden: drop the visit (the next appearance rolls new birds).
            active = false;
            flock.Clear();
            foreach (Image img in pool) if (img != null) img.gameObject.SetActive(false);
        }
    }
}
