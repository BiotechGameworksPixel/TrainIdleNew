using System;
using System.Collections.Generic;
using TrainIdle.Data;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// People getting on and off and porters with crates, in front of the train while it stands at a station (see
    /// <see cref="StationCrowd"/>). An object in PF_BottomTrainStrip between the train and the front scenery;
    /// <see cref="BottomStripWorldView"/> moves it with the train. Pictures and numbers: Data/StationCrowd.asset.
    /// </summary>
    public sealed class StationCrowdView : MonoBehaviour
    {
        [SerializeField] private StationCrowdDef settings;
        [Tooltip("Off = nobody to be seen, the stops stay the same.")]
        [SerializeField] private bool crowdEnabled = true;

        private readonly StationCrowd crowd = new StationCrowd();
        private readonly List<CrowdCar> cars = new List<CrowdCar>();
        private readonly List<Image> pool = new List<Image>();
        private int planned;
        private bool hasPlan;
        private SkyView sky;
        private double shown; // seconds of the stop, smooth between the simulation's steps

        public StationCrowdDef Settings => settings;
        public StationCrowd Crowd => crowd;
        public void Configure(StationCrowdDef def) => settings = def;

        /// <summary>Every frame. <paramref name="nose"/> = where the train's nose stands on the rails (strip pixels).</summary>
        /// <param name="carRects">Locomotive first, then the wagons (train space).</param>
        public void Tick(FleetManager fleet, TrainState train, IReadOnlyList<Rect> carRects, IReadOnlyList<WagonDef> wagons, Vector2 nose, float dt, double timeScale, Material material)
        {
            StopPhase phase = FleetManager.GetStopPhase(train);
            bool on = crowdEnabled && settings != null && (phase == StopPhase.Unloading || phase == StopPhase.Loading) &&
                      (!train.toStart || train.dockUnload > 0d) && !WidgetSettingsStore.Current.reduceMotion;
            if (!on)
            {
                hasPlan = false;
                Hide(0);
                return;
            }
            ((RectTransform)transform).anchoredPosition = nose;

            double done = train.dockTotal - train.dockRemaining;
            double pace = train.hurried ? fleet.HornHurry : 1d;
            int key = Key(train, carRects);
            if (!hasPlan || key != planned)
            {
                hasPlan = true;
                planned = key;
                shown = done;
                cars.Clear();
                for (int i = 0; i < wagons.Count && i + 1 < carRects.Count; i++)
                    if (wagons[i] != null && wagons[i].Category != WagonCategory.Special)
                        cars.Add(new CrowdCar { Rect = carRects[i + 1], Cargo = wagons[i].Category == WagonCategory.Cargo });
                double quiet = fleet.GetStopSeconds(fleet.GetStats(train), false, false) * 0.5d; // the doors open and close
                crowd.Plan(settings, cars, train.dockTotal, train.dockUnload, Math.Min(quiet, train.dockTotal * 0.25d), !train.toStart,
                    (float)fleet.GetPassengerShare(train), unchecked(train.id * 7919 + train.tripsCompleted * 31 + train.stopIndex));
            }
            shown += dt * pace * timeScale;
            shown = Math.Abs(shown - done) > pace * Math.Max(1d, timeScale) ? done : shown + (done - shown) * (1d - Math.Exp(-dt * 5f));
            Draw(material);
        }

        private static int Key(TrainState train, IReadOnlyList<Rect> carRects)
        {
            int key = unchecked(train.id * 397 + train.tripsCompleted * 31 + train.stopIndex);
            key = unchecked(key * 31 + train.dockTotal.GetHashCode());
            foreach (Rect r in carRects) key = unchecked(key * 31 + r.GetHashCode());
            return key;
        }

        private void Draw(Material material)
        {
            if (sky == null) sky = GetComponentInParent<SkyView>();
            int used = 0;
            foreach (StationCrowd.Walker w in crowd.Walkers)
            {
                if (!StationCrowd.TryPlace(w, shown, out StationCrowd.Pose pose)) continue;
                Sprite s = w.Look.walk[Mathf.FloorToInt(pose.Walked / settings.pixelsPerFrame) % w.Look.walk.Count];
                if (s == null) continue;
                Image img = GetImage(used++);
                if (img.sprite != s) img.sprite = s;
                Material look = sky != null ? sky.PersonMaterial(s, material) : material;
                if (look != null && img.material != look) img.material = look;
                RectTransform rt = img.rectTransform;
                rt.sizeDelta = s.rect.size * settings.scale;
                // Up the step at the door.
                float step = pose.FromDoor < 0.08f ? (1f - pose.FromDoor / 0.08f) * 4f : 0f;
                rt.anchoredPosition = new Vector2(pose.X, Mathf.Round(step - w.Feet));
                rt.localScale = new Vector3(pose.FacesLeft ? -1f : 1f, 1f, 1f);
                float alpha = Mathf.Clamp01(Mathf.Min(pose.FromDoor / 0.05f, (1f - pose.FromDoor) / 0.2f));
                Color c = new Color(1f, 1f, 1f, alpha);
                if (img.color != c) img.color = c;
                if (!img.gameObject.activeSelf) img.gameObject.SetActive(true);
            }
            Hide(used);
        }

        private void Hide(int from)
        {
            for (int i = from; i < pool.Count; i++)
                if (pool[i] != null && pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false);
        }

        private Image GetImage(int index)
        {
            while (pool.Count <= index)
            {
                GameObject go = new GameObject("Person", typeof(RectTransform)) { hideFlags = HideFlags.DontSave };
                RectTransform rt = (RectTransform)go.transform;
                rt.SetParent(transform, false);
                rt.anchorMin = rt.anchorMax = Vector2.zero;
                rt.pivot = new Vector2(0.5f, 0f);
                Image img = go.AddComponent<Image>();
                img.raycastTarget = false;
                pool.Add(img);
            }
            return pool[index];
        }
    }
}
