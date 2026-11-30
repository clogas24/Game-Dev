using UnityEngine;
using UnityEngine.SceneManagement;

namespace GrowthSpurt
{
    public enum GameMode
    {
        /// <summary>Intro card, contextual prompts, adaptive hints.</summary>
        Story,
        /// <summary>Same level: no intro, no prompts or hints, big run timer and live splits.</summary>
        TimeTrial,
    }

    /// <summary>
    /// The choice made on the main menu, carried into the level. Memory only: nothing here is saved, and it's
    /// reset when the game starts (domain reload is off in the editor, hence the SubsystemRegistration reset).
    /// </summary>
    public static class GameSession
    {
        public const string MainMenuScene = "MainMenu";
        public const string FirstLevelScene = "L01_Escape";

        public static GameMode Mode { get; private set; } = GameMode.Story;

        // The intro card plays when Story starts from the menu, or when the level is the first scene loaded
        // (pressing Play on L01 in the editor). Play Again / Restart Level skip it.
        private static bool _introPending = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Mode = GameMode.Story;
            _introPending = true;
        }

        public static bool IsTimeTrial => Mode == GameMode.TimeTrial;

        /// <summary>True once per Story start; the level calls this to decide whether to show the intro.</summary>
        public static bool ConsumeIntro()
        {
            bool show = _introPending && Mode == GameMode.Story;
            _introPending = false;
            return show;
        }

        /// <summary>Main menu: start a fresh run in this mode (Story shows the intro card).</summary>
        public static void StartRun(GameMode mode)
        {
            Mode = mode;
            _introPending = mode == GameMode.Story;
            Load(FirstLevelScene);
        }

        /// <summary>Restart Level / Play Again: same mode, fresh run, no intro.</summary>
        public static void RestartLevel()
        {
            _introPending = false;
            var scene = SceneManager.GetActiveScene();
            Load(scene.name == MainMenuScene ? FirstLevelScene : scene.name);
        }

        public static void ReturnToMenu()
        {
            _introPending = false;
            Load(MainMenuScene);
        }

        private static void Load(string sceneName)
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SceneManager.LoadScene(sceneName);
        }
    }
}
