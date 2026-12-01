using System.Collections;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GrowthSpurt
{
    /// <summary>
    /// The level's states: Intro card (Story only) -> Playing -> Paused / Settings -> Victory.
    /// Owns time scale and the cursor: time stops while the intro or the pause menu is up, and the cursor is
    /// free in menus and locked while playing. One per level scene (on the GS_GameUI prefab).
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class LevelFlow : MonoBehaviour
    {
        public enum State { Intro, Playing, Paused, Settings, Victory }

        public static LevelFlow Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        /// <summary>Gameplay buttons (grow, shrink, restart) are ignored in the intro, pause menu and victory screen.</summary>
        public static bool BlocksGameplayInput => Instance != null && Instance.CurrentState != State.Playing;

        [SerializeField] private IntroCard intro;
        [SerializeField] private PauseMenu pause;
        [SerializeField] private SettingsPanel settings;
        [SerializeField] private VictoryScreen victory;
        [SerializeField] private ScreenMessage prompt;
        [SerializeField] private ScreenMessage hint;
        [Tooltip("Celebration time before the victory screen appears (unscaled seconds).")]
        [SerializeField, Min(0f)] private float victoryDelay = 1.6f;

        public State CurrentState { get; private set; } = State.Playing;
        public GameMode Mode => GameSession.Mode;
        public ScreenMessage Prompt => prompt;
        public ScreenMessage Hint => hint;
        public IntroCard Intro => intro;
        public PauseMenu Pause => pause;
        public SettingsPanel Settings => settings;
        public VictoryScreen Victory => victory;

        private LevelManager _level;
        private SizeShifter _player;
        private StarterAssetsInputs _inputs;
        private PlayerInput _playerInput;

        private void Awake()
        {
            Instance = this;
            GameSession.SyncWithScene(gameObject.scene.name); // alarm levels are Time Trial, L01 is Story
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            GameSettings.Changed -= ApplyLookSettings;
        }

        private void Start()
        {
            _level = LevelManager.Instance;
            _player = _level != null ? _level.Player : FindAnyObjectByType<SizeShifter>();
            if (_player != null)
            {
                _inputs = _player.GetComponent<StarterAssetsInputs>();
                _playerInput = _player.GetComponent<PlayerInput>();
            }
            if (_level != null) _level.OnComplete += HandleComplete;
            if (settings != null) settings.Closed += HandleSettingsClosed;
            if (intro != null) intro.Finished += HandleIntroFinished;

            GameSettings.ApplyAll();
            ApplyLookSettings();
            GameSettings.Changed += ApplyLookSettings;
            GameAudio.PlayMusic(GameSession.IsTimeTrial ? MusicTrack.Finale : MusicTrack.Level); // alarm levels: alarm music throughout

            if (GameSession.ConsumeIntro() && intro != null)
            {
                CurrentState = State.Intro;
                Time.timeScale = 0f;
                SetCursorFree(true);
                intro.Show();
            }
            else
            {
                EnterPlaying();
            }
        }

        private void ApplyLookSettings() => GameSettings.ApplyLook(_playerInput);

        private void Update()
        {
            // Gamepad B backs out of the pause menu / settings (Esc and Start arrive through the Pause action).
            if ((CurrentState == State.Paused || CurrentState == State.Settings) && UIPanel.PadBackPressed())
                OnPausePressed();
        }

        // ------------------------------------------------------------------ intro

        private void HandleIntroFinished()
        {
            if (CurrentState != State.Intro) return;
            EnterPlaying();
            StartCoroutine(ClearJumpNextFrame()); // the key that skipped the card shouldn't also jump
        }

        // ------------------------------------------------------------------ pause

        /// <summary>Esc / gamepad Start.</summary>
        public void OnPausePressed()
        {
            switch (CurrentState)
            {
                case State.Playing: PauseGame(); break;
                case State.Paused: Resume(); break;
                case State.Settings: settings.Close(); break; // back to the pause menu
            }
        }

        public void PauseGame()
        {
            if (CurrentState != State.Playing) return;
            CurrentState = State.Paused;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            SetCursorFree(true);
            if (pause != null) pause.Show();
        }

        public void Resume()
        {
            if (CurrentState != State.Paused && CurrentState != State.Settings) return;
            if (settings != null && settings.IsOpen) settings.Hide();
            if (pause != null) pause.Hide();
            EnterPlaying();
            StartCoroutine(ClearJumpNextFrame());
        }

        public void OpenSettings()
        {
            if (CurrentState != State.Paused || settings == null) return;
            CurrentState = State.Settings;
            pause.Hide();
            settings.Show();
        }

        private void HandleSettingsClosed()
        {
            if (CurrentState != State.Settings) return;
            CurrentState = State.Paused;
            pause.Show();
        }

        public void RestartFromCheckpoint()
        {
            Resume();
            _level?.Respawn(RespawnReason.Restart);
        }

        public void RestartLevel() => GameSession.RestartLevel();

        public void ToMainMenu() => GameSession.ReturnToMenu();

        // ------------------------------------------------------------------ victory

        private void HandleComplete(float time)
        {
            if (pause != null && pause.IsOpen) pause.Hide();
            if (settings != null && settings.IsOpen) settings.Hide();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            CurrentState = State.Victory;
            if (prompt != null) prompt.Hide();
            if (hint != null) hint.Hide();
            StartCoroutine(ShowVictory(time));
        }

        private IEnumerator ShowVictory(float time)
        {
            // Celebration: music out, jingle, flash, confetti around the robot.
            GameAudio.StopMusic(0.6f);
            GameAudio.Play2D(Sfx.Victory);
            FindAnyObjectByType<LevelHUD>()?.Flash(new Color(1f, 1f, 1f, 0.75f), 0.6f);
            if (_player != null)
            {
                GSFX.Confetti(_player.transform.position, 140, 3.5f);
                GSFX.Glow(_player.transform.position + Vector3.up, new Color(0.45f, 1f, 0.65f), 40, 1.5f, 3f, 0.2f);
            }
            yield return new WaitForSecondsRealtime(victoryDelay * 0.5f);
            if (_player != null) GSFX.Confetti(_player.transform.position + Vector3.up * 2f, 80, 4f);
            yield return new WaitForSecondsRealtime(victoryDelay * 0.5f);
            SetCursorFree(true);
            var tracker = RunTracker.Instance;
            if (victory != null)
                victory.Show(time, tracker != null ? tracker.TotalDeaths : 0, tracker != null ? tracker.TotalSizeSwitches : 0);
        }

        // ------------------------------------------------------------------ helpers

        private void EnterPlaying()
        {
            CurrentState = State.Playing;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SetCursorFree(false);
        }

        private IEnumerator ClearJumpNextFrame()
        {
            if (_inputs != null) _inputs.jump = false;
            yield return null;
            if (_inputs != null) _inputs.jump = false;
        }

        /// <summary>Free = visible, unlocked, camera look off (menus). Otherwise locked and hidden for play.</summary>
        private void SetCursorFree(bool free)
        {
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
            if (_inputs != null)
            {
                _inputs.cursorLocked = !free;
                _inputs.cursorInputForLook = !free;
                _inputs.look = Vector2.zero;
                if (free)
                {
                    _inputs.jump = false;
                    _inputs.sprint = false;
                }
            }
            if (_player != null && _player.Motor != null) _player.Motor.LockCameraPosition = free;
        }
    }
}
