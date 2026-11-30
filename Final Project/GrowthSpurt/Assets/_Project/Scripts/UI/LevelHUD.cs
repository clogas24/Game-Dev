using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GrowthSpurt
{
    /// <summary>
    /// Level overlay: run timer and section name (debug style), the finale alarm countdown, a quick fade on
    /// respawn, and the placeholder ESCAPED screen with the total time.
    /// </summary>
    public class LevelHUD : MonoBehaviour
    {
        [SerializeField] private TMP_Text timerText; // run time + current section
        [SerializeField] private TMP_Text alarmText;
        [SerializeField] private Image fade;
        [SerializeField] private CanvasGroup escapedPanel;
        [SerializeField] private TMP_Text escapedText;

        private LevelManager _level;
        private FinaleAlarm _alarm;
        private RunTracker _tracker;
        private float _fade;
        private string _section = "";

        private void Start()
        {
            _level = LevelManager.Instance;
            _alarm = FindAnyObjectByType<FinaleAlarm>();
            if (_level != null)
            {
                _tracker = _level.GetComponent<RunTracker>();
                _level.OnCheckpoint += HandleCheckpoint;
                _level.OnRespawn += HandleRespawn;
                _level.OnComplete += HandleComplete;
                if (_level.Current != null) HandleCheckpoint(_level.Current);
            }
            if (escapedPanel != null) escapedPanel.alpha = 0f;
            if (alarmText != null) alarmText.text = "";
        }

        private void OnDestroy()
        {
            if (_level == null) return;
            _level.OnCheckpoint -= HandleCheckpoint;
            _level.OnRespawn -= HandleRespawn;
            _level.OnComplete -= HandleComplete;
        }

        private void HandleCheckpoint(Checkpoint cp) =>
            _section = cp.section != null ? $"{cp.section.index} · {cp.section.displayName}" : "";

        private void HandleRespawn(RespawnReason reason, Checkpoint cp) => _fade = 1f;

        private void HandleComplete(float time)
        {
            if (escapedPanel != null) escapedPanel.alpha = 1f;
            if (escapedText == null) return;
            int deaths = 0;
            if (_tracker != null)
                foreach (var s in _tracker.Sections) deaths += s.deaths;
            escapedText.text = $"ESCAPED\n<size=45%>time {FormatTime(time)}   ·   falls {deaths}</size>\n<size=30%>press R to play again</size>";
        }

        private void Update()
        {
            if (_level != null && timerText != null)
                timerText.text = $"{FormatTime(_level.RunTime)}\n<size=70%>{_section}</size>";

            if (alarmText != null)
            {
                if (_alarm != null && _alarm.IsRunning)
                {
                    bool urgent = _alarm.TimeLeft < 20f;
                    alarmText.text = $"ALARM  {FormatTime(_alarm.TimeLeft, false)}";
                    float a = urgent ? 0.6f + 0.4f * Mathf.Sin(Time.time * 10f) : 1f;
                    alarmText.color = new Color(1f, 0.2f, 0.15f, a);
                }
                else
                {
                    alarmText.text = "";
                }
            }

            if (fade != null)
            {
                _fade = Mathf.MoveTowards(_fade, 0f, Time.unscaledDeltaTime * 2.5f);
                fade.color = new Color(0f, 0f, 0f, _fade * 0.85f);
            }
        }

        private static string FormatTime(float t, bool tenths = true)
        {
            t = Mathf.Max(0f, t);
            if (!tenths)
            {
                int whole = Mathf.CeilToInt(t - 0.0001f);
                return $"{whole / 60}:{whole % 60:00}";
            }
            int m = (int)(t / 60f);
            float s = t - m * 60f;
            return $"{m}:{s:00.0}";
        }
    }
}
