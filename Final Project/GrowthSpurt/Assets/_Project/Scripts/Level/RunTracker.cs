using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// Playtest evidence: time, deaths, restarts and size switches per section. Writes
    /// Application.persistentDataPath/playtests/run_&lt;timestamp&gt;.csv when the level is finished (and on quit
    /// if it wasn't), and logs the path.
    /// </summary>
    [RequireComponent(typeof(LevelManager))]
    public class RunTracker : MonoBehaviour
    {
        public class SectionStats
        {
            public int index;
            public string name;
            public float time;
            public int deaths;
            public int restarts;
            public int sizeSwitches;
            public int growBlocked;
            public bool reached;
        }

        public IReadOnlyList<SectionStats> Sections => _sections;
        public string LastCsvPath { get; private set; }

        private readonly List<SectionStats> _sections = new List<SectionStats>();
        private LevelManager _level;
        private SizeShifter _player;
        private SectionStats _current;
        private bool _written;
        private DateTime _startedAt;

        private void Awake()
        {
            _level = GetComponent<LevelManager>();
            _startedAt = DateTime.Now;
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
            if (_player != null)
            {
                _player.OnSizeChanged -= HandleSizeChanged;
                _player.OnGrowBlocked -= HandleGrowBlocked;
            }
        }

        private void Start()
        {
            _player = _level.Player;
            if (_player != null)
            {
                _player.OnSizeChanged += HandleSizeChanged;
                _player.OnGrowBlocked += HandleGrowBlocked;
            }
        }

        private void Update()
        {
            if (_current != null && !_level.IsComplete) _current.time += Time.deltaTime;
        }

        private void HandleCheckpoint(Checkpoint cp)
        {
            var stats = cp.section != null ? _sections.FirstOrDefault(s => s.index == cp.section.index) : null;
            if (stats == null) return;
            stats.reached = true;
            _current = stats;
        }

        private void HandleRespawn(RespawnReason reason, Checkpoint cp)
        {
            if (_current == null) return;
            if (reason == RespawnReason.Restart) _current.restarts++;
            else _current.deaths++;
        }

        private void HandleSizeChanged(PlayerSize from, PlayerSize to)
        {
            if (_current != null) _current.sizeSwitches++;
        }

        private void HandleGrowBlocked(PlayerSize _)
        {
            if (_current != null) _current.growBlocked++;
        }

        private void HandleComplete(float runTime) => Write(true);

        private void OnApplicationQuit()
        {
            if (!_written) Write(false);
        }

        public void Write(bool finished)
        {
            if (_written) return;
            _written = true;
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.AppendLine("key,value");
            sb.AppendLine($"date,{_startedAt.ToString("yyyy-MM-dd HH:mm:ss", inv)}");
            sb.AppendLine($"scene,{gameObject.scene.name}");
            sb.AppendLine($"version,{Application.version}");
            sb.AppendLine($"finished,{(finished ? "yes" : "no")}");
            sb.AppendLine($"total_time_s,{_level.RunTime.ToString("0.0", inv)}");
            sb.AppendLine();
            sb.AppendLine("section,name,reached,time_s,deaths,restarts,size_switches,grow_blocked");
            foreach (var s in _sections)
                sb.AppendLine($"{s.index},{s.name},{(s.reached ? "yes" : "no")},{s.time.ToString("0.0", inv)},{s.deaths},{s.restarts},{s.sizeSwitches},{s.growBlocked}");
            sb.AppendLine($"TOTAL,,,{_sections.Sum(s => s.time).ToString("0.0", inv)},{_sections.Sum(s => s.deaths)},{_sections.Sum(s => s.restarts)},{_sections.Sum(s => s.sizeSwitches)},{_sections.Sum(s => s.growBlocked)}");

            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "playtests");
                Directory.CreateDirectory(dir);
                LastCsvPath = Path.Combine(dir, $"run_{_startedAt.ToString("yyyyMMdd_HHmmss", inv)}.csv");
                File.WriteAllText(LastCsvPath, sb.ToString());
                Debug.Log($"[Growth Spurt] Playtest run saved: {LastCsvPath}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[Growth Spurt] Couldn't write the playtest CSV: {e.Message}");
            }
        }
    }
}
