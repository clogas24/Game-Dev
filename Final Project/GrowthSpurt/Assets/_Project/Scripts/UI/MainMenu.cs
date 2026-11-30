using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GrowthSpurt
{
    /// <summary>
    /// Main menu: Story Mode, Time Trial, Settings, Credits, Quit. Keyboard, mouse and gamepad (Esc / B = Back).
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
            Bind(timeTrial, () => GameSession.StartRun(GameMode.TimeTrial));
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
            mainPanel.Show();
        }

        private void Update()
        {
            if (cameraPivot != null)
                cameraPivot.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.unscaledTime * swaySpeed) * swayDegrees, 0f);

            if (!UIPanel.CancelPressed()) return;
            if (settings != null && settings.IsOpen) settings.Close();
            else if (credits != null && credits.IsOpen) BackToMain();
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
            b.onClick.AddListener(action);
        }
    }
}
