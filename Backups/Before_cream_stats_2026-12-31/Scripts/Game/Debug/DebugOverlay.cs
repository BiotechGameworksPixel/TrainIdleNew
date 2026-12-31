#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>
    /// Retired: the old F12 readout. Everything it showed (money, simulated time, save, skip an hour, time ×10) is in
    /// the F1 <see cref="DebugMenu"/> now, which creates itself. Kept so scenes that still reference it don't break.
    /// </summary>
    public sealed class DebugOverlay : MonoBehaviour
    {
    }
}
#endif
