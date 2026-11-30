using System.Collections.Generic;
using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// The finale's countdown. Starts when the finale checkpoint is reached, pulses red lights, and when it hits
    /// zero sends the player back to that checkpoint (which resets the finale and restarts the countdown).
    /// Put it on the finale LevelSection so a respawn resets it too.
    /// </summary>
    public class FinaleAlarm : MonoBehaviour, IResettable
    {
        public Checkpoint startCheckpoint;
        [Min(5f)] public float duration = 120f;
        public List<Light> alarmLights = new List<Light>();
        public List<Renderer> beacons = new List<Renderer>();
        [Min(0f)] public float lightIntensity = 6f;

        public bool IsRunning { get; private set; }
        public float TimeLeft { get; private set; }

        private void Start() => SetLights(0f);

        private void Update()
        {
            var level = LevelManager.Instance;
            if (level != null && level.IsComplete)
            {
                if (IsRunning)
                {
                    IsRunning = false;
                    SetLights(0f);
                }
                return;
            }

            if (!IsRunning)
            {
                if (startCheckpoint != null && startCheckpoint.IsActivated) Begin();
                return;
            }

            TimeLeft -= Time.deltaTime;
            SetLights(0.5f + 0.5f * Mathf.Sin(Time.time * 6f));
            if (TimeLeft <= 0f)
            {
                level?.Respawn(RespawnReason.AlarmTimeout); // resets this section => ResetState restarts the countdown
                if (TimeLeft <= 0f) Begin();
            }
        }

        private void Begin()
        {
            TimeLeft = duration;
            IsRunning = true;
        }

        public void ResetState()
        {
            if (startCheckpoint != null && startCheckpoint.IsActivated)
            {
                Begin();
            }
            else
            {
                IsRunning = false;
                TimeLeft = 0f;
                SetLights(0f);
            }
        }

        private void SetLights(float pulse)
        {
            foreach (var l in alarmLights)
            {
                if (l == null) continue;
                l.enabled = IsRunning;
                l.intensity = lightIntensity * Mathf.Lerp(0.25f, 1f, pulse);
            }
            foreach (var b in beacons)
                GSTint.Set(b, new Color(1f, 0.1f, 0.08f), IsRunning ? Mathf.Lerp(0.3f, 3f, pulse) : 0f);
        }
    }
}
