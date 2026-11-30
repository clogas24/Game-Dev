using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// In-memory stats for the CURRENT run only: total time, per-section time and splits, deaths, restarts,
    /// failed attempts and size switches. Nothing is ever written to disk or PlayerPrefs. The tracker lives in the
    /// level scene, so Restart Level (scene reload) and returning to the menu start from zero.
    /// Used by the victory screen, the Time Trial splits and the adaptive hints.
    /// </summary>
    [RequireComponent(typeof(LevelManager))]
    public class RunTracker : MonoBehaviour
    {
        public class SectionStats
        {
            public int index;
            public string name;
            public bool reached;
            /// <summary>Seconds spent in this section.</summary>
            public float time;
            /// <summary>Run time when the section was finished (next checkpoint or the exit); -1 until then.</summary>
            public float splitTime = -1f;
            /// <summary>Respawns from a fall or the alarm running out.</summary>
            public int deaths;
            /// <summary>Restart from Checkpoint (R / pause menu).</summary>
            public int restarts;
            /// <summary>Failed attempts at the section's beat that didn't kill the player (reported by AdaptiveHint).</summary>
            public int fails;
            public int sizeSwitches;

            public int Failures => deaths + restarts + fails;
        }

        public static RunTracker Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        public IReadOnlyList<SectionStats> Sections => _sections;
        public SectionStats Current => _current;
        public int TotalDeaths => _sections.Sum(s => s.deaths);
        public int TotalSizeSwitches => _sections.Sum(s => s.sizeSwitches);
        public float TotalTime => _level != null ? _level.RunTime : 0f;

        /// <summary>A section was finished: (section, run time at that moment).</summary>
        public event Action<SectionStats, float> OnSplit;
        /// <summary>A section's failure count went up.</summary>
        public event Action<SectionStats> OnFailure;

        private readonly List<SectionStats> _sections = new List<SectionStats>();
        private LevelManager _level;
        private SizeShifter _player;
        private SectionStats _current;

        private void Awake()
        {
            Instance = this;
            _level = GetComponent<LevelManager>();
            ResetRun();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Forget everything about the run (a new scene load also does this).</summary>
        public void ResetRun()
        {
            _sections.Clear();
            _current = null;
            foreach (var s in FindObjectsByType<LevelSection>(FindObjectsInactive.Include).OrderBy(s => s.index))
                _sections.Add(new SectionStats { index = s.index, name = s.displayName });
        }

        private void OnEnable()
        {
            _level = GetComponent<LevelManager>();
            _level.OnCheckpoint += HandleCheckpoint;
            _level.OnRespawn += HandleRespawn;
            _level.OnComplete += HandleComplete;
        }

        private void OnDisable()
        {
            _level.OnCheckpoint -= HandleCheckpoint;
            _level.OnRespawn -= HandleRespawn;
            _level.OnComplete -= HandleComplete;
            if (_player != null) _player.OnSizeChanged -= HandleSizeChanged;
        }

        private void Start()
        {
            _player = _level.Player;
            if (_player != null) _player.OnSizeChanged += HandleSizeChanged;
        }

        private void Update()
        {
            if (_current != null && !_level.IsComplete) _current.time += Time.deltaTime;
        }

        public SectionStats Get(int sectionIndex) => _sections.FirstOrDefault(s => s.index == sectionIndex);

        /// <summary>A failed attempt at the current section's beat (e.g. landing on the reinforced floor without breaking it).</summary>
        public void RecordFail(int sectionIndex)
        {
            var s = Get(sectionIndex);
            if (s == null || _level.IsComplete) return;
            s.fails++;
            OnFailure?.Invoke(s);
        }

        private void HandleCheckpoint(Checkpoint cp)
        {
            var stats = cp.section != null ? Get(cp.section.index) : null;
            if (stats == null || stats == _current) return;
            if (_current != null) Split(_current);
            stats.reached = true;
            _current = stats;
        }

        private void Split(SectionStats s)
        {
            if (s.splitTime >= 0f) return;
            s.splitTime = _level.RunTime;
            OnSplit?.Invoke(s, s.splitTime);
        }

        private void HandleRespawn(RespawnReason reason, Checkpoint cp)
        {
            if (_current == null) return;
            if (reason == RespawnReason.Restart) _current.restarts++;
            else _current.deaths++;
            OnFailure?.Invoke(_current);
        }

        private void HandleSizeChanged(PlayerSize from, PlayerSize to)
        {
            if (_current != null && !_level.IsComplete) _current.sizeSwitches++;
        }

        private void HandleComplete(float runTime)
        {
            if (_current != null) Split(_current);
        }
    }
}
