using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GrowthSpurt
{
    /// <summary>
    /// Hover sound for a menu control: mouse pointer enter, or keyboard/gamepad selection. Toggles also click
    /// when changed. Added automatically to every control under a UIPanel. (Button clicks are played by UIPanel.Bind.)
    /// </summary>
    [RequireComponent(typeof(Selectable))]
    public class UISound : MonoBehaviour, IPointerEnterHandler, ISelectHandler
    {
        private static float _lastHover;
        private static GameObject _lastObject;

        private void Awake()
        {
            if (TryGetComponent(out Toggle t)) t.onValueChanged.AddListener(_ => GameAudio.PlayUI(Sfx.UIClick));
        }

        public void OnPointerEnter(PointerEventData eventData) => Hover();
        public void OnSelect(BaseEventData eventData) => Hover();

        private void Hover()
        {
            var s = GetComponent<Selectable>();
            if (s == null || !s.IsInteractable()) return;
            // one hover per control (pointer enter + select on the same frame), and not a burst when a panel opens
            if (_lastObject == gameObject && Time.unscaledTime - _lastHover < 0.25f) return;
            if (Time.unscaledTime - _lastHover < 0.04f) return;
            _lastHover = Time.unscaledTime;
            _lastObject = gameObject;
            GameAudio.PlayUI(Sfx.UIHover, 0.8f);
        }
    }
}
