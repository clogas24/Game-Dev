using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GrowthSpurt
{
    /// <summary>
    /// A menu panel: shows/hides with a CanvasGroup and keeps a UI element selected while it's open, so keyboard
    /// and gamepad navigation always work (a mouse click on empty space would otherwise drop the selection).
    /// All timing is unscaled, so panels work while the game is paused.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class UIPanel : MonoBehaviour
    {
        [SerializeField] protected Selectable firstSelected;

        public bool IsOpen { get; private set; }

        private CanvasGroup _group;
        private GameObject _lastSelected;

        protected CanvasGroup Group => _group != null ? _group : _group = GetComponent<CanvasGroup>();

        protected virtual void Awake()
        {
            if (!IsOpen) SetVisible(false);
            // hover / keyboard-select sounds on every control in the panel
            foreach (var s in GetComponentsInChildren<Selectable>(true))
                if (s.GetComponent<UISound>() == null) s.gameObject.AddComponent<UISound>();
        }

        public virtual void Show()
        {
            IsOpen = true;
            SetVisible(true);
            Select(firstSelected);
        }

        public virtual void Hide()
        {
            IsOpen = false;
            SetVisible(false);
            var es = EventSystem.current;
            if (es != null && es.currentSelectedGameObject != null && es.currentSelectedGameObject.transform.IsChildOf(transform))
                es.SetSelectedGameObject(null);
        }

        private void SetVisible(bool on)
        {
            Group.alpha = on ? 1f : 0f;
            Group.interactable = on;
            Group.blocksRaycasts = on;
        }

        public static void Select(Selectable s)
        {
            var es = EventSystem.current;
            if (es == null || s == null) return;
            es.SetSelectedGameObject(null);
            es.SetSelectedGameObject(s.gameObject);
        }

        protected virtual void Update()
        {
            if (!IsOpen) return;
            var es = EventSystem.current;
            if (es == null) return;
            var current = es.currentSelectedGameObject;
            if (current != null && current.transform.IsChildOf(transform))
            {
                _lastSelected = current;
                return;
            }
            // Selection lost (mouse click on nothing): restore it as soon as a key or the gamepad is used.
            if (NavigationPressed())
            {
                var target = _lastSelected != null && _lastSelected.activeInHierarchy ? _lastSelected.GetComponent<Selectable>() : firstSelected;
                Select(target != null ? target : firstSelected);
            }
        }

        private static bool NavigationPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame ||
                               kb.rightArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame ||
                               kb.tabKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
                return true;
            var pad = Gamepad.current;
            return pad != null && (pad.dpad.ReadValue().sqrMagnitude > 0.5f || pad.leftStick.ReadValue().sqrMagnitude > 0.5f ||
                                   pad.buttonSouth.wasPressedThisFrame);
        }

        /// <summary>Esc or gamepad B this frame (menus use it for Back).</summary>
        public static bool CancelPressed()
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            return (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame);
        }

        /// <summary>Gamepad B this frame (in the level, Esc/Start already arrive as the Pause action).</summary>
        public static bool PadBackPressed()
        {
            var pad = Gamepad.current;
            return pad != null && pad.buttonEast.wasPressedThisFrame;
        }

        protected static void Bind(Button b, UnityEngine.Events.UnityAction action)
        {
            if (b == null) return;
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(() => GameAudio.PlayUI(Sfx.UIClick));
            b.onClick.AddListener(action);
        }
    }
}
