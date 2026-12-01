using System.Collections.Generic;
using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// The finale's countdown. Starts when the finale checkpoint is reached, pulses red lights, and when it hits
    /// zero sends the player back to that checkpoint (which resets the finale and restarts the countdown).
    /// Put it on the finale LevelSection so a respawn resets it too.
    /// </summary>
    public class FinaleAlarm : AlarmBase, IResettable
    {
        public Checkpoint startCheckpoint;
        [Min(5f)] public float duration = 120f;
        public List<Light> alarmLights = new List<Light>();
        public List<Renderer> beacons = new List<Renderer>();
        [Min(0f)] public float lightIntensity = 6f;

        [Tooltip("Alarm lights turn into rotating red spotlights (degrees per second).")]
        public float rotateSpeed = 220f;

        private AudioSource _siren;

        private void Start()
        {
            // Rotating beacons: each alarm light becomes a spotlight sweeping around, tilted down.
            for (int i = 0; i < alarmLights.Count; i++)
            {
                var l = alarmLights[i];
                if (l == null) continue;
                l.type = LightType.Spot;
                l.spotAngle = 75f;
                l.innerSpotAngle = 30f;
                l.range = Mathf.Max(l.range, 22f);
                l.transform.rotation = Quaternion.Euler(35f, i * 67f, 0f);
            }
            var assets = GSAssets.Instance;
            if (assets != null) _siren = GameAudio.CreateLoop(assets.alarmSiren, transform, 0.22f, 0f); // 2D: heard everywhere
            SetLights(0f);
        }

        private void Update()
        {
            var level = LevelManager.Instance;
            if (level != null && level.IsComplete)
            {
                if (IsRunning)
                {
                    IsRunning = false;
                    SetLights(0f);
                    if (_siren != null) _siren.Stop();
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
            foreach (var l in alarmLights)
                if (l != null) l.transform.Rotate(0f, rotateSpeed * Time.deltaTime, 0f, Space.World);
            if (_siren != null) _siren.volume = TimeLeft < 20f ? 0.32f : 0.22f;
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
            if (_siren != null && !_siren.isPlaying) _siren.Play();
            GameAudio.PlayMusic(MusicTrack.Finale, 1f);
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
                if (_siren != null) _siren.Stop();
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
