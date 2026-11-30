using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GrowthSpurt
{
    /// <summary>
    /// End of the level: this run's total time, deaths and size switches (from the in-memory RunTracker; no best
    /// times, nothing saved). Buttons: Play Again (same mode), Time Trial, Main Menu.
    /// </summary>
    public class VictoryScreen : UIPanel
    {
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text stats;
        [SerializeField] private Button playAgain;
        [SerializeField] private Button timeTrial;
        [SerializeField] private Button mainMenu;

        protected override void Awake()
        {
            base.Awake();
            Bind(playAgain, GameSession.RestartLevel);
            Bind(timeTrial, () => GameSession.StartRun(GameMode.TimeTrial));
            Bind(mainMenu, GameSession.ReturnToMenu);
        }

        public void Show(float time, int deaths, int sizeSwitches)
        {
            if (title != null) title.text = GameSession.IsTimeTrial ? "ESCAPED  <size=45%>TIME TRIAL</size>" : "ESCAPED";
            if (stats != null)
                stats.text = $"Time  <b>{LevelHUD.FormatTime(time)}</b>\n" +
                             $"Deaths  <b>{deaths}</b>\n" +
                             $"Size switches  <b>{sizeSwitches}</b>";
            Show();
        }
    }
}
