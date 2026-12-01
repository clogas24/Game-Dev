using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GrowthSpurt
{
    /// <summary>
    /// Level overlay.
    /// Story: small run timer + section name (top right).
    /// Time Trial: big run timer (top centre), this run's splits as each section is finished (right), and a split
    /// pop-up (alarm levels open with the level's name there). Both: the alarm countdown (Story finale or a Time Trial
    /// alarm level), and the respawn fade (out, cause text, back in).
    /// </summary>
    public class LevelHUD : MonoBehaviour
    {
        [Header("Story")]
        [SerializeField] private TMP_Text timerText; // run time + current section
        [Header("Time Trial")]
        [SerializeField] private TMP_Text bigTimerText;
        [SerializeField] private TMP_Text splitsText;
        [SerializeField] private TMP_Text splitPopup;
        [Header("Both")]
        [SerializeField] private TMP_Text alarmText;
        [SerializeField] private Image fade;
        [SerializeField] private TMP_Text causeText;
        [SerializeField, Min(0.05f)] private float fadeInTime = 0.45f;
        [SerializeField, Min(0f)] private float blackHold = 0.15f;
        [SerializeField, Min(0.5f)] private float splitPopupTime = 2.5f;

        private LevelManager _level;
        private AlarmBase _alarm;
        private RunTracker _tracker;
        private string _section = "";
        private readonly StringBuilder _splits = new StringBuilder();

        private float _fade, _fadeTarget, _fadeSpeed = 4f, _holdUntil;
        private float _popupUntil;
        private Color _flashColor;
        private float _flashT = 1f, _flashTime = 0.5f;

        /// <summary>A quick full-screen colour flash (victory) that fades out.</summary>
        public void Flash(Color color, float seconds)
        {
            _flashColor = color;
            _flashTime = Mathf.Max(0.05f, seconds);
            _flashT = 0f;
        }

        /// <summary>True from a respawn request until the screen is clear again.</summary>
        public bool IsFading => _fade > 0.001f || _fadeTarget > 0f;
        public float FadeAlpha => _fade;
        public string CauseShown => causeText != null && causeText.alpha > 0.01f ? causeText.text : "";

        private void Start()
        {
            _level = LevelManager.Instance;
            _alarm = FindAnyObjectByType<AlarmBase>();
            if (_level != null)
            {
                _tracker = _level.GetComponent<RunTracker>();
                _level.OnCheckpoint += HandleCheckpoint;
                _level.OnRespawnStarting += HandleRespawnStarting;
                _level.OnRespawn += HandleRespawn;
                if (_level.Current != null) HandleCheckpoint(_level.Current);
            }
            if (_tracker != null) _tracker.OnSplit += HandleSplit;

            bool tt = GameSession.IsTimeTrial;
            if (timerText != null) timerText.gameObject.SetActive(!tt);
            if (bigTimerText != null) bigTimerText.gameObject.SetActive(tt);
            if (splitsText != null) { splitsText.gameObject.SetActive(tt); splitsText.text = ""; }
            if (splitPopup != null) { splitPopup.gameObject.SetActive(tt); splitPopup.alpha = 0f; }
            if (alarmText != null)
            {
                alarmText.text = "";
                if (tt) alarmText.rectTransform.anchoredPosition += new Vector2(0f, -120f); // below the big timer
            }
            if (causeText != null) causeText.alpha = 0f;

            // Alarm levels open with their name where the split pop-up goes.
            int alarm = GameSession.CurrentAlarm;
            if (tt && alarm > 0 && splitPopup != null)
            {
                splitPopup.text = $"<size=60%>ALARM {alarm}</size>\n{GameSession.AlarmLevels[alarm - 1].Title}";
                _popupUntil = Time.unscaledTime + splitPopupTime + 0.5f;
            }
        }

        private void OnDestroy()
        {
            if (_level != null)
            {
                _level.OnCheckpoint -= HandleCheckpoint;
                _level.OnRespawnStarting -= HandleRespawnStarting;
                _level.OnRespawn -= HandleRespawn;
            }
            if (_tracker != null) _tracker.OnSplit -= HandleSplit;
        }

        private void HandleCheckpoint(Checkpoint cp) =>
            _section = cp.section != null ? $"{cp.section.index} · {cp.section.displayName}" : "";

        private void HandleRespawnStarting(RespawnReason reason)
        {
            _fadeTarget = 1f;
            _fadeSpeed = 1f / Mathf.Max(0.05f, _level != null ? _level.RespawnFadeOut : 0.25f);
            _holdUntil = float.MaxValue; // stay black until the teleport
            if (causeText != null)
            {
                causeText.text = reason switch
                {
                    RespawnReason.Fell => "FELL",
                    RespawnReason.AlarmTimeout => "ALARM RAN OUT",
                    _ => "BACK TO CHECKPOINT",
                };
                causeText.color = reason == RespawnReason.Restart ? new Color(0.85f, 0.9f, 1f) : new Color(1f, 0.35f, 0.3f);
            }
        }

        private void HandleRespawn(RespawnReason reason, Checkpoint cp)
        {
            _fade = 1f;
            _fadeTarget = 0f;
            _fadeSpeed = 1f / fadeInTime;
            _holdUntil = Time.unscaledTime + blackHold;
        }

        private void HandleSplit(RunTracker.SectionStats s, float runTime)
        {
            if (!GameSession.IsTimeTrial) return;
            _splits.AppendLine($"<color=#9AA3B5>{s.index}</color>  {s.name}  <b>{FormatTime(runTime)}</b>  <size=80%><color=#9AA3B5>+{FormatTime(s.time)}</color></size>");
            if (splitsText != null) splitsText.text = _splits.ToString();
            if (splitPopup != null)
            {
                splitPopup.text = $"<size=60%>SECTION {s.index} · {s.name.ToUpperInvariant()}</size>\n{FormatTime(runTime)}";
                _popupUntil = Time.unscaledTime + splitPopupTime;
            }
        }

        private void Update()
        {
            if (_level != null)
            {
                if (timerText != null && timerText.gameObject.activeSelf)
                    timerText.text = $"{FormatTime(_level.RunTime)}\n<size=70%>{_section}</size>";
                if (bigTimerText != null && bigTimerText.gameObject.activeSelf)
                    bigTimerText.text = FormatTime(_level.RunTime);
            }

            if (splitPopup != null && splitPopup.gameObject.activeSelf)
            {
                float left = _popupUntil - Time.unscaledTime;
                splitPopup.alpha = Mathf.Clamp01(left / 0.5f);
            }

            if (alarmText != null)
            {
                if (_alarm != null && _alarm.IsRunning)
                {
                    bool urgent = _alarm.TimeLeft < _alarm.UrgentAt;
                    alarmText.text = $"ALARM  {FormatTime(_alarm.TimeLeft, false)}";
                    float a = urgent ? 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 10f) : 1f;
                    alarmText.color = new Color(1f, 0.2f, 0.15f, a);
                }
                else
                {
                    alarmText.text = "";
                }
            }

            if (Time.unscaledTime >= _holdUntil || _fadeTarget > _fade)
                _fade = Mathf.MoveTowards(_fade, _fadeTarget, Time.unscaledDeltaTime * _fadeSpeed);
            if (_flashT < 1f) _flashT = Mathf.Min(1f, _flashT + Time.unscaledDeltaTime / _flashTime);
            if (fade != null)
            {
                if (_flashT < 1f && _fade <= 0.001f)
                    fade.color = new Color(_flashColor.r, _flashColor.g, _flashColor.b, _flashColor.a * (1f - _flashT) * (1f - _flashT));
                else
                    fade.color = new Color(0f, 0f, 0f, _fade);
            }
            if (causeText != null) causeText.alpha = _fade;
        }

        public static string FormatTime(float t, bool tenths = true)
        {
            t = Mathf.Max(0f, t);
            if (!tenths)
            {
                int whole = Mathf.CeilToInt(t - 0.0001f);
                return $"{whole / 60}:{whole % 60:00}";
            }
            int tenthsTotal = Mathf.FloorToInt(t * 10f);
            int m = tenthsTotal / 600;
            float s = (tenthsTotal - m * 600) / 10f;
            return $"{m}:{s:00.0}";
        }
    }
}
