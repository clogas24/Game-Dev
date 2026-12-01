using System;
using System.Collections.Generic;
using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// The countdown in a Time Trial alarm level. Every checkpoint starts its own countdown (seconds per checkpoint
    /// in <see cref="segments"/>). If it runs out the player goes back to that checkpoint with the section reset and
    /// the countdown restarts, the same rule as the Story finale. Reaching the next checkpoint starts a fresh count.
    /// The siren, finale music and the rotating red lights run for the whole level.
    /// Put one on the level root (not inside a section).
    /// </summary>
    public class LevelAlarm : AlarmBase
    {
        [Serializable]
        public class Segment
        {
            public Checkpoint checkpoint;
            [Min(5f)] public float seconds = 40f;
        }

        [Tooltip("Seconds on the clock from each checkpoint to the next one (or to the exit).")]
        public List<Segment> segments = new List<Segment>();
        [Tooltip("Used for a checkpoint that isn't in the list.")]
        [Min(5f)] public float defaultSeconds = 45f;
        [Tooltip("The HUD countdown flashes below this many seconds.")]
        [Min(0f)] public float urgentSeconds = 10f;

        [Header("Look")]
        public List<Light> alarmLights = new List<Light>();
        public List<Renderer> beacons = new List<Renderer>();
        [Min(0f)] public float lightIntensity = 5f;
        [Tooltip("Degrees per second the red spotlights turn.")]
        public float rotateSpeed = 200f;

        public override float UrgentAt => urgentSeconds;

        private LevelManager _level;
        private AudioSource _siren;

        private void Start()
        {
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
            if (assets != null) _siren = GameAudio.CreateLoop(assets.alarmSiren, transform, 0.18f, 0f);

            _level = LevelManager.Instance;
            if (_level != null)
            {
                _level.OnCheckpoint += HandleCheckpoint;
                _level.OnRespawn += HandleRespawn;
                // LevelManager (earlier execution order) has already activated the first checkpoint.
                if (_level.Current != null) Restart(_level.Current);
            }
            SetLights(0f);
        }

        private void OnDestroy()
        {
            if (_level == null) return;
            _level.OnCheckpoint -= HandleCheckpoint;
            _level.OnRespawn -= HandleRespawn;
        }

        public float SecondsFor(Checkpoint cp)
        {
            foreach (var s in segments)
                if (s != null && s.checkpoint == cp) return s.seconds;
            return defaultSeconds;
        }

        private void HandleCheckpoint(Checkpoint cp) => Restart(cp);

        private void HandleRespawn(RespawnReason reason, Checkpoint cp) => Restart(cp);

        private void Restart(Checkpoint cp)
        {
            if (cp == null) return;
            TimeLeft = SecondsFor(cp);
            IsRunning = true;
            if (_siren != null && !_siren.isPlaying) _siren.Play();
            GameAudio.PlayMusic(MusicTrack.Finale, 1f);
        }

        private void Update()
        {
            if (!IsRunning) return;
            if (_level != null && _level.IsComplete)
            {
                IsRunning = false;
                SetLights(0f);
                if (_siren != null) _siren.Stop();
                return;
            }

            TimeLeft = Mathf.Max(0f, TimeLeft - Time.deltaTime);
            SetLights(0.5f + 0.5f * Mathf.Sin(Time.time * 6f));
            foreach (var l in alarmLights)
                if (l != null) l.transform.Rotate(0f, rotateSpeed * Time.deltaTime, 0f, Space.World);
            if (_siren != null) _siren.volume = TimeLeft < urgentSeconds ? 0.3f : 0.18f;

            // Out of time: back to the checkpoint (its section resets); HandleRespawn restarts the count.
            if (TimeLeft <= 0f && _level != null && !_level.IsRespawning)
                _level.Respawn(RespawnReason.AlarmTimeout);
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
