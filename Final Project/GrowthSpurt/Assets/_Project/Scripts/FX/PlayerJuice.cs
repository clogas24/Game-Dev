using Unity.Cinemachine;
using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// The player's game feel:
    /// - Size change: squash and stretch on the robot's skeleton (anticipate, overshoot, settle), a cyan flash
    ///   (point light) with a burst of motes, and a short camera FOV pulse (wider when growing, tighter when shrinking).
    /// - Big landing: a dust ring and a Cinemachine Impulse shake, much stronger for a slam.
    /// The collider and gameplay scale are SizeShifter's; this only moves visuals.
    /// </summary>
    [RequireComponent(typeof(SizeShifter))]
    public class PlayerJuice : MonoBehaviour
    {
        [Header("Squash & stretch")]
        [Tooltip("Visual root that gets squashed (the robot's Skeleton).")]
        [SerializeField] private Transform visualRoot;
        [SerializeField, Min(0.05f)] private float squashTime = 0.5f;
        [SerializeField, Range(0f, 0.5f)] private float squashAmount = 0.22f;

        [Header("Flash")]
        [SerializeField] private Color growColor = new Color(0.35f, 1f, 0.85f);
        [SerializeField] private Color shrinkColor = new Color(0.45f, 0.75f, 1f);
        [SerializeField, Min(0f)] private float flashIntensity = 6f;

        [Header("Camera")]
        [SerializeField] private float fovPulse = 6f;
        [SerializeField, Min(0.05f)] private float fovPulseTime = 0.45f;
        [SerializeField] private CinemachineImpulseSource impulse;
        [Tooltip("Impulse force for a Big landing at 10 m/s; a slam is doubled.")]
        [SerializeField] private float landShake = 0.35f;

        private SizeShifter _shifter;
        private Vector3 _visualHome = Vector3.one;
        private float _squashT = 1f;
        private int _squashDir;
        private Light _flash;
        private float _flashT = 1f;
        private CinemachineCamera _cam;
        private float _baseFov, _fovT = 1f, _fovSign;
        private LevelManager _level;

        private void Awake()
        {
            _shifter = GetComponent<SizeShifter>();
            if (visualRoot == null) visualRoot = transform.Find("Skeleton");
            if (visualRoot != null) _visualHome = visualRoot.localScale;
            if (impulse == null) impulse = GetComponent<CinemachineImpulseSource>();

            var lightGo = new GameObject("SizeFlash");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = Vector3.up;
            _flash = lightGo.AddComponent<Light>();
            _flash.type = LightType.Point;
            _flash.shadows = LightShadows.None;
            _flash.intensity = 0f;
            _flash.enabled = false;
        }

        private void OnEnable()
        {
            _shifter.OnSizeChanged += HandleSizeChanged;
            _shifter.OnLanded += HandleLanded;
        }

        private void OnDisable()
        {
            _shifter.OnSizeChanged -= HandleSizeChanged;
            _shifter.OnLanded -= HandleLanded;
        }

        private void Start()
        {
            _cam = FindAnyObjectByType<CinemachineCamera>();
            if (_cam != null)
            {
                _baseFov = _cam.Lens.FieldOfView;
                if (_cam.GetComponent<CinemachineImpulseListener>() == null) _cam.gameObject.AddComponent<CinemachineImpulseListener>();
            }
            _level = LevelManager.Instance;
        }

        private void HandleSizeChanged(PlayerSize from, PlayerSize to)
        {
            if (Time.timeSinceLevelLoad < 0.2f || (_level != null && _level.IsRespawning)) return;
            bool grow = to > from;
            _squashDir = grow ? 1 : -1;
            _squashT = 0f;
            _flashT = 0f;
            _flash.color = grow ? growColor : shrinkColor;
            _flash.range = 3f + 3f * (int)to;
            _flash.enabled = true;
            _fovT = 0f;
            _fovSign = grow ? 1f : -1f;
            var profile = _shifter.GetProfile(to);
            float h = 1.8f * (profile != null ? profile.scale : 1f);
            GSFX.Glow(transform.position + Vector3.up * h * 0.4f, grow ? growColor : shrinkColor, grow ? 28 : 18, h * 0.45f, grow ? 3f : 1.5f, 0.12f + 0.05f * (int)to);
        }

        private void HandleLanded(PlayerSize size, float impact)
        {
            if (size != PlayerSize.Big && !_shifter.LastLandingWasSlam) return;
            bool slam = _shifter.LastLandingWasSlam;
            float strength = Mathf.Clamp01(impact / 10f) * (slam ? 2f : 1f);
            if (strength < 0.15f) return;
            GSFX.Ring(transform.position, new Color(0.75f, 0.75f, 0.72f, 0.8f), slam ? 40 : 22, slam ? 9f : 5f, slam ? 0.55f : 0.4f);
            if (impulse != null) impulse.GenerateImpulseWithForce(landShake * strength * (slam ? 2f : 1f));
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;

            // Squash & stretch: y follows a damped curve, x/z keep the volume (1/sqrt(y)).
            if (visualRoot != null)
            {
                if (_squashT < 1f)
                {
                    _squashT = Mathf.Min(1f, _squashT + dt / squashTime);
                    float t = _squashT;
                    // anticipation (opposite direction) for the first 20 %, then a decaying overshoot
                    float s = t < 0.2f
                        ? -Mathf.Sin(t / 0.2f * Mathf.PI) * 0.5f
                        : Mathf.Sin((t - 0.2f) / 0.8f * Mathf.PI * 2.5f) * Mathf.Exp(-(t - 0.2f) * 5f);
                    float y = 1f + s * squashAmount * _squashDir;
                    float xz = 1f / Mathf.Sqrt(Mathf.Max(0.3f, y));
                    visualRoot.localScale = Vector3.Scale(_visualHome, new Vector3(xz, y, xz));
                }
                else if (visualRoot.localScale != _visualHome)
                {
                    visualRoot.localScale = _visualHome;
                }
            }

            // Flash: quick bright pop, fades out.
            if (_flashT < 1f)
            {
                _flashT = Mathf.Min(1f, _flashT + dt / 0.35f);
                _flash.intensity = flashIntensity * (1f - _flashT) * (1f - _flashT);
                _flash.transform.localPosition = Vector3.up * 0.9f;
                if (_flashT >= 1f) _flash.enabled = false;
            }

            // FOV pulse.
            if (_cam != null && _fovT < 1f)
            {
                _fovT = Mathf.Min(1f, _fovT + dt / fovPulseTime);
                _cam.Lens.FieldOfView = _baseFov + _fovSign * fovPulse * Mathf.Sin(_fovT * Mathf.PI) * (1f - _fovT * 0.5f);
                if (_fovT >= 1f) _cam.Lens.FieldOfView = _baseFov;
            }
        }
    }
}
