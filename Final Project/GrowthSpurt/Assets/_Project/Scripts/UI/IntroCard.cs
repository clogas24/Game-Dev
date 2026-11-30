using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GrowthSpurt
{
    /// <summary>
    /// Story Mode's opening card: a few lines of background that fade in one after another. Any key, click or
    /// gamepad button skips it. The game is paused (timeScale 0) while it's up, so all timing here is unscaled.
    /// </summary>
    public class IntroCard : UIPanel
    {
        [SerializeField] private TMP_Text[] lines = new TMP_Text[0];
        [SerializeField] private TMP_Text continueText;
        [SerializeField, Min(0.1f)] private float lineInterval = 1.4f;
        [SerializeField, Min(0.05f)] private float lineFade = 0.6f;
        [Tooltip("Ignore presses this soon after opening (the key that started the game).")]
        [SerializeField, Min(0f)] private float inputGrace = 0.4f;
        [Tooltip("Close by itself this long after the last line appears.")]
        [SerializeField, Min(1f)] private float autoCloseAfter = 8f;

        public event Action Finished;

        private float _t;

        public override void Show()
        {
            _t = 0f;
            base.Show();
            Animate();
        }

        /// <summary>Close the card now (any press does this).</summary>
        public void Skip()
        {
            if (!IsOpen) return;
            Hide();
            Finished?.Invoke();
        }

        protected override void Update()
        {
            base.Update();
            if (!IsOpen) return;
            _t += Time.unscaledDeltaTime;
            Animate();
            float allShown = lines.Length * lineInterval + lineFade;
            if ((_t > inputGrace && AnyPress()) || _t > allShown + autoCloseAfter) Skip();
        }

        private void Animate()
        {
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i] == null) continue;
                float a = Mathf.Clamp01((_t - i * lineInterval) / lineFade);
                lines[i].alpha = a;
            }
            if (continueText != null)
            {
                continueText.text = InputGlyphs.UsingGamepad ? "Press any button to skip" : "Press any key to skip";
                continueText.alpha = 0.55f + 0.35f * Mathf.Sin(_t * 3f);
            }
        }

        private static bool AnyPress()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame) return true;
            var mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)) return true;
            var pad = Gamepad.current;
            return pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame ||
                                   pad.startButton.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame);
        }
    }
}
