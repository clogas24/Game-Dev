using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GrowthSpurt
{
    /// <summary>
    /// Main menu: Story Mode, Time Trial, Settings, Credits, Quit. Keyboard, mouse and gamepad (Esc / B = Back).
    /// Time Trial opens the level select (Alarm 1-3, all available; nothing is saved, so no locks or best times).
    /// Credits are read from a TextAsset so they can be filled in without touching the scene.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [SerializeField] private UIPanel mainPanel;
        [SerializeField] private SettingsPanel settings;
        [SerializeField] private UIPanel credits;
        [SerializeField] private TMP_Text creditsBody;
        [SerializeField] private TextAsset creditsText;

        [SerializeField] private Button story;
        [SerializeField] private Button timeTrial;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button creditsButton;
        [SerializeField] private Button quit;
        [SerializeField] private Button creditsBack;

        [Header("Time Trial level select")]
        [SerializeField] private UIPanel levelSelect;
        [Tooltip("Alarm 1, 2, 3 in order. Labels are filled in from GameSession.AlarmLevels.")]
        [SerializeField] private Button[] alarmButtons = new Button[0];
        [SerializeField] private Button levelSelectBack;

        [Header("Backdrop")]
        [Tooltip("Sways the menu camera slowly from side to side.")]
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private float swayDegrees = 10f;
        [SerializeField] private float swaySpeed = 0.15f;

        private void Awake()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Bind(story, () => GameSession.StartRun(GameMode.Story));
            Bind(timeTrial, OpenLevelSelect);
            for (int i = 0; i < alarmButtons.Length; i++)
            {
                int number = i + 1;
                Bind(alarmButtons[i], () => GameSession.StartTimeTrial(number));
            }
            Bind(levelSelectBack, BackToMain);
            Bind(settingsButton, OpenSettings);
            Bind(creditsButton, OpenCredits);
            Bind(quit, Quit);
            Bind(creditsBack, BackToMain);
            if (settings != null) settings.Closed += BackToMain;
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            GameSettings.ApplyAll();
            if (creditsBody != null)
                creditsBody.text = creditsText != null ? creditsText.text : "Credits coming soon.";
            if (settings != null && settings.IsOpen) settings.Hide();
            if (credits != null && credits.IsOpen) credits.Hide();
            if (levelSelect != null && levelSelect.IsOpen) levelSelect.Hide();
            LabelAlarmButtons();
            if (GameSession.ConsumeOpenLevelSelect() && levelSelect != null) OpenLevelSelect();
            else mainPanel.Show();
            GameAudio.PlayMusic(MusicTrack.Menu);
        }

        private void Update()
        {
            if (cameraPivot != null)
                cameraPivot.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.unscaledTime * swaySpeed) * swayDegrees, 0f);

            if (!UIPanel.CancelPressed()) return;
            if (settings != null && settings.IsOpen) settings.Close();
            else if (credits != null && credits.IsOpen) BackToMain();
            else if (levelSelect != null && levelSelect.IsOpen) BackToMain();
        }

        /// <summary>Time Trial: pick Alarm 1-3. (Without the panel in the scene, it starts Alarm 1.)</summary>
        public void OpenLevelSelect()
        {
            if (levelSelect == null)
            {
                GameSession.StartTimeTrial(1);
                return;
            }
            mainPanel.Hide();
            levelSelect.Show();
        }

        private void LabelAlarmButtons()
        {
            var levels = GameSession.AlarmLevels;
            for (int i = 0; i < alarmButtons.Length && i < levels.Length; i++)
            {
                var label = alarmButtons[i] != null ? alarmButtons[i].GetComponentInChildren<TMP_Text>(true) : null;
                if (label == null) continue;
                string difficulty = i == 0 ? "EASY" : i == levels.Length - 1 ? "HARD" : "MEDIUM";
                label.text = $"<b>ALARM {i + 1}</b>  {levels[i].Title}   <size=62%><color=#FF6A55>{difficulty}</color></size>\n" +
                             $"<size=58%><color=#A9B4C4>{levels[i].Blurb}</color></size>";
            }
        }

        public void OpenSettings()
        {
            mainPanel.Hide();
            settings.Show();
        }

        public void OpenCredits()
        {
            mainPanel.Hide();
            credits.Show();
        }

        private void BackToMain()
        {
            if (levelSelect != null && levelSelect.IsOpen) levelSelect.Hide();
            if (credits != null && credits.IsOpen) credits.Hide();
            if (settings != null && settings.IsOpen) settings.Hide();
            mainPanel.Show();
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private static void Bind(Button b, UnityEngine.Events.UnityAction action)
        {
            if (b == null) return;
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(() => GameAudio.PlayUI(Sfx.UIClick));
            b.onClick.AddListener(action);
        }
    }
}
