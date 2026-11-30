using UnityEngine;
using UnityEngine.UI;

namespace GrowthSpurt
{
    /// <summary>Pause menu buttons. <see cref="LevelFlow"/> owns pausing; this just forwards the clicks.</summary>
    public class PauseMenu : UIPanel
    {
        [SerializeField] private Button resume;
        [SerializeField] private Button restartCheckpoint;
        [SerializeField] private Button restartLevel;
        [SerializeField] private Button settings;
        [SerializeField] private Button mainMenu;

        protected override void Awake()
        {
            base.Awake();
            Bind(resume, () => LevelFlow.Instance?.Resume());
            Bind(restartCheckpoint, () => LevelFlow.Instance?.RestartFromCheckpoint());
            Bind(restartLevel, () => LevelFlow.Instance?.RestartLevel());
            Bind(settings, () => LevelFlow.Instance?.OpenSettings());
            Bind(mainMenu, () => LevelFlow.Instance?.ToMainMenu());
        }
    }
}
