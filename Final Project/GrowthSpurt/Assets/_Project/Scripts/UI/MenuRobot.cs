using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// Main-menu showpiece: the K-7 robot idles on its pedestal and cycles Small -> Normal -> Big -> Normal ...
    /// with the same eased scale change, squash and stretch and cyan flash as in play. Visual only (no controller).
    /// </summary>
    public class MenuRobot : MonoBehaviour
    {
        [SerializeField] private float[] scales = { 0.4f, 1f, 2.2f };
        [SerializeField, Min(0.5f)] private float holdTime = 2.4f;
        [SerializeField, Min(0.05f)] private float changeTime = 0.3f;
        [SerializeField] private Transform skeleton;
        [SerializeField] private Light flash;

        private static readonly int[] Order = { 1, 2, 1, 0 };
        private Animator _animator;
        private int _step;
        private float _timer, _from = 1f, _to = 1f, _t = 1f, _flashT = 1f, _squash = 1f;
        private int _dir;

        private static readonly int Grounded = Animator.StringToHash("Grounded");
        private static readonly int Speed = Animator.StringToHash("Speed");
        private static readonly int MotionSpeed = Animator.StringToHash("MotionSpeed");

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            if (skeleton == null) skeleton = transform.Find("Skeleton");
            transform.localScale = Vector3.one * scales[1];
        }

        private void Update()
        {
            if (_animator != null)
            {
                _animator.SetBool(Grounded, true);
                _animator.SetFloat(Speed, 0f);
                _animator.SetFloat(MotionSpeed, 1f);
                _animator.speed = 1f / Mathf.Max(0.3f, transform.localScale.y); // slower idle when big (like in play)
            }

            _timer += Time.unscaledDeltaTime;
            if (_timer >= holdTime)
            {
                _timer = 0f;
                _step = (_step + 1) % Order.Length;
                _from = transform.localScale.y;
                _to = scales[Order[_step]];
                _dir = _to > _from ? 1 : -1;
                _t = 0f;
                _squash = 0f;
                _flashT = 0f;
                if (flash != null) flash.enabled = true;
                GSFX.Glow(transform.position + Vector3.up * _to * 0.8f, new Color(0.35f, 1f, 0.85f), 20, _to * 0.6f, 2f, 0.12f);
            }

            if (_t < 1f)
            {
                _t = Mathf.Min(1f, _t + Time.unscaledDeltaTime / changeTime);
                transform.localScale = Vector3.one * Mathf.Lerp(_from, _to, Mathf.SmoothStep(0f, 1f, _t));
            }

            if (skeleton != null)
            {
                _squash = Mathf.Min(1f, _squash + Time.unscaledDeltaTime / 0.5f);
                float k = _squash;
                float s = k < 1f ? Mathf.Sin(k * Mathf.PI * 2.5f) * Mathf.Exp(-k * 4f) : 0f;
                float y = 1f + 0.2f * s * _dir;
                float xz = 1f / Mathf.Sqrt(y);
                skeleton.localScale = new Vector3(xz, y, xz);
            }

            if (flash != null && _flashT < 1f)
            {
                _flashT = Mathf.Min(1f, _flashT + Time.unscaledDeltaTime / 0.4f);
                flash.intensity = 6f * (1f - _flashT) * (1f - _flashT);
                if (_flashT >= 1f) flash.enabled = false;
            }
        }
    }
}
