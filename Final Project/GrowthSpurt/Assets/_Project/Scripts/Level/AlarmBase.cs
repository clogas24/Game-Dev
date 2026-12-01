using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// What the HUD needs from a countdown: the Story finale (<see cref="FinaleAlarm"/>) or a Time Trial alarm
    /// level (<see cref="LevelAlarm"/>). One per level scene.
    /// </summary>
    public abstract class AlarmBase : MonoBehaviour
    {
        public bool IsRunning { get; protected set; }
        public float TimeLeft { get; protected set; }

        /// <summary>Below this many seconds the HUD countdown flashes.</summary>
        public virtual float UrgentAt => 20f;
    }
}
