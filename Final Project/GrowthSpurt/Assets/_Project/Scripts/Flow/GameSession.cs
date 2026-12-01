using UnityEngine;
using UnityEngine.SceneManagement;

namespace GrowthSpurt
{
    public enum GameMode
    {
        /// <summary>L01_Escape: the tutorial campaign with the alarm finale. Intro card, prompts, adaptive hints.</summary>
        Story,
        /// <summary>The three alarm levels (picked on the level select): no intro, prompts or hints; big run timer and splits.</summary>
        TimeTrial,
    }

    /// <summary>One Time Trial alarm level (scene name, title, a line for the level select).</summary>
    public readonly struct AlarmLevel
    {
        public readonly string Scene;
        public readonly string Title;
        public readonly string Blurb;

        public AlarmLevel(string scene, string title, string blurb)
        {
            Scene = scene;
            Title = title;
            Blurb = blurb;
        }
    }

    /// <summary>
    /// The choice made on the main menu, carried into the level. Memory only: nothing here is saved, and it's
    /// reset when the game starts (domain reload is off in the editor, hence the SubsystemRegistration reset).
    /// </summary>
    public static class GameSession
    {
        public const string MainMenuScene = "MainMenu";
        public const string FirstLevelScene = "L01_Escape";

        /// <summary>Time Trial levels, in order (Alarm 1-3). All of them can be picked from the start.</summary>
        public static readonly AlarmLevel[] AlarmLevels =
        {
            new AlarmLevel("L02_Alarm1", "LOCKDOWN", "Sprint, vent, updraft, latch door, timed door, first wind."),
            new AlarmLevel("L03_Alarm2", "CONTAINMENT BREACH", "Mid-air slam, crate lock, crosswind over glass, seesaw climb."),
            new AlarmLevel("L04_Alarm3", "MELTDOWN", "Everything at once, with less time on every clock."),
        };

        public static GameMode Mode { get; private set; } = GameMode.Story;

        // The intro card plays when Story starts from the menu, or when the level is the first scene loaded
        // (pressing Play on L01 in the editor). Play Again / Restart Level skip it.
        private static bool _introPending = true;
        // The main menu opens straight on the Time Trial level select (Victory > Level Select / Time Trial).
        private static bool _openLevelSelect;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Mode = GameMode.Story;
            _introPending = true;
            _openLevelSelect = false;
        }

        public static bool IsTimeTrial => Mode == GameMode.TimeTrial;

        /// <summary>1-3 for an alarm level, 0 for anything else.</summary>
        public static int AlarmNumberOf(string sceneName)
        {
            for (int i = 0; i < AlarmLevels.Length; i++)
                if (AlarmLevels[i].Scene == sceneName) return i + 1;
            return 0;
        }

        /// <summary>The alarm level that's loaded now (1-3), or 0.</summary>
        public static int CurrentAlarm => AlarmNumberOf(SceneManager.GetActiveScene().name);

        /// <summary>
        /// Called by the level when it loads: alarm levels are always Time Trial and L01 is always Story, so
        /// pressing Play on any level scene in the editor gets the right mode too.
        /// </summary>
        public static void SyncWithScene(string sceneName)
        {
            if (AlarmNumberOf(sceneName) > 0) Mode = GameMode.TimeTrial;
            else if (sceneName == FirstLevelScene) Mode = GameMode.Story;
        }

        /// <summary>True once per Story start; the level calls this to decide whether to show the intro.</summary>
        public static bool ConsumeIntro()
        {
            bool show = _introPending && Mode == GameMode.Story;
            _introPending = false;
            return show;
        }

        /// <summary>True once after a "Level Select" button: the main menu should open on the level select.</summary>
        public static bool ConsumeOpenLevelSelect()
        {
            bool open = _openLevelSelect;
            _openLevelSelect = false;
            return open;
        }

        /// <summary>Main menu: Story starts L01 with the intro card; Time Trial starts Alarm 1.</summary>
        public static void StartRun(GameMode mode)
        {
            if (mode == GameMode.TimeTrial)
            {
                StartTimeTrial(1);
                return;
            }
            Mode = GameMode.Story;
            _introPending = true;
            Load(FirstLevelScene);
        }

        /// <summary>Level select / Next Alarm: start alarm level <paramref name="number"/> (1-3).</summary>
        public static void StartTimeTrial(int number)
        {
            number = Mathf.Clamp(number, 1, AlarmLevels.Length);
            Mode = GameMode.TimeTrial;
            _introPending = false;
            Load(AlarmLevels[number - 1].Scene);
        }

        /// <summary>Restart Level / Play Again: same scene and mode, fresh run, no intro.</summary>
        public static void RestartLevel()
        {
            _introPending = false;
            var scene = SceneManager.GetActiveScene();
            Load(scene.name == MainMenuScene ? FirstLevelScene : scene.name);
        }

        public static void ReturnToMenu() => ReturnToMenu(false);

        /// <summary>Back to the main menu; <paramref name="levelSelect"/> opens it on the Time Trial level select.</summary>
        public static void ReturnToMenu(bool levelSelect)
        {
            _introPending = false;
            _openLevelSelect = levelSelect;
            Load(MainMenuScene);
        }

        private static void Load(string sceneName)
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SceneFader.Load(sceneName); // fade out, async load, fade in
        }
    }
}
