using TMPro;
using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// A fading on-screen message box (used for the contextual prompts and the adaptive hints). Text may contain
    /// {jump}/{grow}/... tokens; they're re-filled every frame so the key names follow the last device used.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class ScreenMessage : MonoBehaviour
    {
        [SerializeField] private TMP_Text text;
        [SerializeField, Min(0.01f)] private float fadeIn = 0.25f;
        [SerializeField, Min(0.01f)] private float fadeOut = 0.5f;

        public bool IsShowing => _target > 0f;
        public bool IsVisible => _alpha > 0.01f;
        public string RawText { get; private set; }
        public object Owner { get; private set; }

        private CanvasGroup _group;
        private float _alpha, _target, _hideAt = -1f;
        private bool _lastPad;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;
        }

        /// <summary>Show text (optionally hide after <paramref name="duration"/> seconds; 0 = until Hide).</summary>
        public void Show(string raw, object owner = null, float duration = 0f)
        {
            RawText = raw;
            Owner = owner;
            _target = 1f;
            _hideAt = duration > 0f ? Time.unscaledTime + duration : -1f;
            Refresh(true);
        }

        public void Hide(object owner = null)
        {
            if (owner != null && owner != Owner) return;
            _target = 0f;
            _hideAt = -1f;
        }

        private void Refresh(bool force)
        {
            bool pad = InputGlyphs.UsingGamepad;
            if (text != null && (force || pad != _lastPad)) text.text = InputGlyphs.Format(RawText);
            _lastPad = pad;
        }

        private void Update()
        {
            if (_hideAt > 0f && Time.unscaledTime >= _hideAt) Hide();
            Refresh(false);
            float rate = _target > _alpha ? 1f / fadeIn : 1f / fadeOut;
            _alpha = Mathf.MoveTowards(_alpha, _target, Time.unscaledDeltaTime * rate);
            if (_group != null) _group.alpha = _alpha;
            if (_alpha <= 0f && _target <= 0f) Owner = null;
        }
    }
}
