using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>One person in several walking frames, drawn facing right.</summary>
    [Serializable]
    public sealed class CrowdPerson
    {
        public string name;
        [Tooltip("Frames of one round of steps, facing right, feet at the bottom of the picture. One frame is fine too.")]
        public List<Sprite> walk = new List<Sprite>();
        [Tooltip("How often this one turns up compared with the others.")]
        [Min(0f)] public float weight = 1f;

        public bool IsSet => walk != null && walk.Count > 0 && walk[0] != null;
    }

    /// <summary>
    /// The people who get on and off and the porters with their crates (Data/StationCrowd.asset): pictures, how many, how
    /// they walk. To change the art draw over the PNGs in Art/People, or put other sprites in here.
    /// </summary>
    [CreateAssetMenu(menuName = "TrainIdle/Station Crowd", fileName = "StationCrowd")]
    public sealed class StationCrowdDef : ScriptableObject
    {
        [Header("Who")]
        [Tooltip("They get on and off passenger wagons.")]
        public List<CrowdPerson> passengers = new List<CrowdPerson>();
        [Tooltip("They carry freight to and from cargo wagons.")]
        public List<CrowdPerson> porters = new List<CrowdPerson>();

        [Header("How many, each way")]
        [Range(0, 8)] public int perPassengerWagon = 5;
        [Range(0, 8)] public int perCargoWagon = 3;

        [Header("Where (strip pixels)")]
        [Tooltip("Strip pixels per sprite pixel. The trains are drawn at 1.")]
        [Min(0.25f)] public float scale = 1f;
        [Tooltip("How far from the wagon's door they come into view and disappear again.")]
        public Vector2 walkDistance = new Vector2(45f, 130f);
        [Tooltip("How far below the top of the rails their feet are: they walk in front of the train.")]
        public Vector2 feetBelowRail = new Vector2(3f, 12f);
        [Tooltip("Doors of a passenger wagon, 0..1 along it. Cargo wagons are loaded in the middle.")]
        public List<float> passengerDoors = new List<float> { 0.16f, 0.84f };

        [Header("Walking")]
        [Tooltip("Strip pixels per second. After the horn they run, as many times faster as the stop goes.")]
        [Min(1f)] public float walkSpeed = 26f;
        [Tooltip("Strip pixels for one frame of the walk.")]
        [Min(0.5f)] public float pixelsPerFrame = 4f;
    }
}
