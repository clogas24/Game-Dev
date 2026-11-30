using UnityEngine.InputSystem;

namespace GrowthSpurt
{
    public enum GameAction { Move, Look, Jump, Sprint, Grow, Shrink, Restart, Pause }

    /// <summary>
    /// Button names for prompts and hints, for keyboard+mouse or gamepad depending on the device the player used
    /// last (PlayerInput switches control scheme automatically). Matches the bindings in StarterAssets.inputactions.
    /// In text, "{jump}", "{grow}" etc. are replaced with the right name.
    /// </summary>
    public static class InputGlyphs
    {
        public static bool UsingGamepad
        {
            get
            {
                if (PlayerInput.all.Count > 0 && PlayerInput.all[0] != null)
                    return PlayerInput.all[0].currentControlScheme == "Gamepad";
                return false;
            }
        }

        public static string Name(GameAction a) => UsingGamepad ? Pad(a) : Keyboard(a);

        public static string Keyboard(GameAction a) => a switch
        {
            GameAction.Move => "WASD",
            GameAction.Look => "Mouse",
            GameAction.Jump => "Space",
            GameAction.Sprint => "Shift",
            GameAction.Grow => "E",
            GameAction.Shrink => "Q",
            GameAction.Restart => "R",
            GameAction.Pause => "Esc",
            _ => "?",
        };

        public static string Pad(GameAction a) => a switch
        {
            GameAction.Move => "Left Stick",
            GameAction.Look => "Right Stick",
            GameAction.Jump => "A",
            GameAction.Sprint => "LT",
            GameAction.Grow => "RB",
            GameAction.Shrink => "LB",
            GameAction.Restart => "Select",
            GameAction.Pause => "Start",
            _ => "?",
        };

        /// <summary>"[Q]" styled as a key cap.</summary>
        public static string Key(GameAction a) => $"<b><color=#FFD84D>[{Name(a)}]</color></b>";

        /// <summary>Replace {move} {look} {jump} {sprint} {grow} {shrink} {restart} {pause} with key caps.</summary>
        public static string Format(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0) return text;
            foreach (GameAction a in System.Enum.GetValues(typeof(GameAction)))
                text = text.Replace("{" + a.ToString().ToLowerInvariant() + "}", Key(a));
            return text;
        }
    }
}
