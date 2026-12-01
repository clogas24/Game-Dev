using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace GrowthSpurt
{
    /// <summary>
    /// End of the level: this run's total time, deaths and size switches (from the in-memory RunTracker; no best
    /// times, nothing saved). Buttons: Play Again (same level and mode), a middle button, Main Menu.
    /// The middle button depends on where you are: Story > "Time Trial" (menu, level select), Alarm 1-2 >
    /// "Next Alarm", Alarm 3 > "Level Select".
    /// </summary>
    public class VictoryScreen : UIPanel
    {
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text stats;
        [SerializeField] private Button playAgain;
        [FormerlySerializedAs("timeTrial")]
        [SerializeField] private Button next;
        [SerializeField] private Button mainMenu;

        protected override void Awake()
        {
            base.Awake();
            Bind(playAgain, GameSession.RestartLevel);
            Bind(next, OnNext);
            Bind(mainMenu, GameSession.ReturnToMenu);
        }

        public void Show(float time, int deaths, int sizeSwitches)
        {
            int alarm = GameSession.IsTimeTrial ? GameSession.CurrentAlarm : 0;
            if (title != null)
                title.text = alarm > 0
                    ? $"CLEARED  <size=45%>ALARM {alarm} · {GameSession.AlarmLevels[alarm - 1].Title}</size>"
                    : "ESCAPED";
            if (stats != null)
                stats.text = $"Time  <b>{LevelHUD.FormatTime(time)}</b>\n" +
                             $"Deaths  <b>{deaths}</b>\n" +
                             $"Size switches  <b>{sizeSwitches}</b>";
            SetLabel(next, NextLabel(alarm));
            Show();
        }

        private static string NextLabel(int alarm)
        {
            if (alarm == 0) return "Time Trial";
            return alarm < GameSession.AlarmLevels.Length ? "Next Alarm" : "Level Select";
        }

        private static void OnNext()
        {
            int alarm = GameSession.IsTimeTrial ? GameSession.CurrentAlarm : 0;
            if (alarm > 0 && alarm < GameSession.AlarmLevels.Length) GameSession.StartTimeTrial(alarm + 1);
            else GameSession.ReturnToMenu(true); // Story or the last alarm: pick a level
        }

        private static void SetLabel(Button b, string text)
        {
            if (b == null) return;
            var label = b.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = text;
        }
    }
}
