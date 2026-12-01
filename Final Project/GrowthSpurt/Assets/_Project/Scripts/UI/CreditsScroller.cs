using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GrowthSpurt
{
    /// <summary>
    /// Scrolls the credits with the keyboard (Up/Down, W/S, Page Up/Down), gamepad (left stick, D-pad) or the
    /// mouse wheel (ScrollRect handles the wheel). Starts at the top every time the panel opens.
    /// </summary>
    public class CreditsScroller : MonoBehaviour
    {
        [SerializeField] private ScrollRect scroll;
        [Tooltip("Screen heights per second.")]
        [SerializeField] private float speed = 0.6f;

        private CanvasGroup _group;
        private bool _wasVisible;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            if (scroll == null) scroll = GetComponentInChildren<ScrollRect>(true);
        }

        private void Update()
        {
            bool visible = _group == null || _group.alpha > 0.5f;
            if (visible && !_wasVisible && scroll != null) scroll.verticalNormalizedPosition = 1f;
            _wasVisible = visible;
            if (!visible || scroll == null || scroll.content == null) return;

            float input = 0f;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.upArrowKey.isPressed || kb.wKey.isPressed) input += 1f;
                if (kb.downArrowKey.isPressed || kb.sKey.isPressed) input -= 1f;
                if (kb.pageUpKey.wasPressedThisFrame) input += 12f;
                if (kb.pageDownKey.wasPressedThisFrame) input -= 12f;
            }
            var pad = Gamepad.current;
            if (pad != null) input += pad.leftStick.ReadValue().y + pad.dpad.ReadValue().y;
            if (Mathf.Abs(input) < 0.1f) return;

            float viewport = scroll.viewport != null ? scroll.viewport.rect.height : 600f;
            float content = Mathf.Max(1f, scroll.content.rect.height - viewport);
            float delta = input * speed * viewport * Time.unscaledDeltaTime / content;
            scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + delta);
        }
    }
}
