using System;
using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// Fan + vertical lift column. Each size has its own response: Small rides to the top, Normal only floats
    /// about a metre, Big isn't lifted at all. Lift works by steering ThirdPersonController.VerticalVelocity
    /// toward a target speed, fading out near the column top so Small hovers there and can drift off sideways.
    /// Local space: origin at the floor in the middle of the fan.
    /// </summary>
    public class Updraft : GSLayoutBehaviour, IResettable
    {
        [Serializable]
        public struct LiftResponse
        {
            [Tooltip("Upward speed (m/s) this size is pulled toward.")] public float targetUpSpeed;
            [Tooltip("How hard (m/s²) it pulls toward that speed. Gravity is 15 (Normal/Small) or 24 (Big).")] public float acceleration;
            [Tooltip("Highest point above the fan this size is lifted to (m). 0 = the whole column.")] public float maxHeight;
        }

        [Header("Column")]
        public Vector2 footprint = new Vector2(2.5f, 2.5f);
        [Min(1f)] public float height = 7.5f;
        [Tooltip("Lift fades out over this many metres below the top, so riders settle into a hover.")]
        [Min(0.1f)] public float topFade = 1.5f;
        public bool isOn = true;

        [Header("Per size")]
        public LiftResponse small = new LiftResponse { targetUpSpeed = 7f, acceleration = 45f, maxHeight = 0f };
        public LiftResponse normal = new LiftResponse { targetUpSpeed = 1.2f, acceleration = 20f, maxHeight = 1.2f };
        public LiftResponse big = new LiftResponse { targetUpSpeed = 0f, acceleration = 0f, maxHeight = 0f };

        [Header("Look")]
        public Material housingMaterial;
        public Material bladeMaterial;
        public Material particleMaterial;
        [Min(0f)] public float bladeSpeed = 720f;

        private Transform _blades;
        private ParticleSystem _particles;
        private bool _startOn;

        public bool PlayerInside { get; private set; }

        private AudioSource _hum;
        private bool _wasLifting;
        private float _spin = 1f;

        protected override void Awake()
        {
            base.Awake();
            _startOn = isOn;
        }

        private void Start()
        {
            var assets = GSAssets.Instance;
            if (assets == null) return;
            _hum = GameAudio.CreateLoop(assets.fanHum, transform, 0.55f, 22f);
            if (_hum != null)
            {
                _hum.transform.localPosition = new Vector3(0f, 0.5f, 0f);
                if (isOn) _hum.Play();
            }
        }

        public override void Layout()
        {
            Box("Housing", new Vector3(0f, 0.01f, 0f), new Vector3(footprint.x + 0.3f, 0.02f, footprint.y + 0.3f), housingMaterial, false);
            Box("RimNorth", new Vector3(0f, 0.06f, footprint.y * 0.5f + 0.1f), new Vector3(footprint.x + 0.4f, 0.12f, 0.2f), housingMaterial, false);
            Box("RimSouth", new Vector3(0f, 0.06f, -footprint.y * 0.5f - 0.1f), new Vector3(footprint.x + 0.4f, 0.12f, 0.2f), housingMaterial, false);
            Box("RimEast", new Vector3(footprint.x * 0.5f + 0.1f, 0.06f, 0f), new Vector3(0.2f, 0.12f, footprint.y), housingMaterial, false);
            Box("RimWest", new Vector3(-footprint.x * 0.5f - 0.1f, 0.06f, 0f), new Vector3(0.2f, 0.12f, footprint.y), housingMaterial, false);

            _blades = Part("Blades", null, false);
            _blades.localPosition = new Vector3(0f, 0.05f, 0f);
            float span = Mathf.Min(footprint.x, footprint.y) * 0.9f;
            for (int i = 0; i < 3; i++)
            {
                var blade = Box($"Blade{i}", Vector3.zero, new Vector3(span, 0.03f, 0.28f), bladeMaterial, false, _blades);
                blade.localRotation = Quaternion.Euler(0f, i * 60f, 8f);
            }

            var pt = Part("Particles", null, false);
            pt.localPosition = new Vector3(0f, 0.1f, 0f);
            pt.localRotation = Quaternion.Euler(-90f, 0f, 0f); // emit up
            _particles = pt.GetComponent<ParticleSystem>();
            if (_particles == null) _particles = pt.gameObject.AddComponent<ParticleSystem>();
            ConfigureParticles();
        }

        private void ConfigureParticles()
        {
            var main = _particles.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startSpeed = 6f;
            main.startLifetime = height / 6f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
            main.startColor = new Color(0.7f, 0.95f, 1f, 0.6f);
            main.maxParticles = 300;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var emission = _particles.emission;
            emission.rateOverTime = 18f * footprint.x * footprint.y;
            var shape = _particles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(footprint.x, footprint.y, 0.1f);
            var renderer = _particles.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 3f;
            if (particleMaterial != null) renderer.sharedMaterial = particleMaterial;
        }

        private LiftResponse ResponseFor(PlayerSize size) =>
            size == PlayerSize.Small ? small : size == PlayerSize.Big ? big : normal;

        private void Update()
        {
            // Blades spin up while lifting someone (speed per state: off / idle / lifting).
            _spin = Mathf.MoveTowards(_spin, !isOn ? 0f : _wasLifting ? 1.6f : 1f, Time.deltaTime * 2f);
            if (_blades != null) _blades.Rotate(0f, bladeSpeed * _spin * Time.deltaTime, 0f, Space.Self);
            if (_hum != null) _hum.pitch = 0.85f + 0.25f * _spin;

            PlayerInside = false;
            var p = SizeShifter.Active;
            if (!isOn || p == null) { _wasLifting = false; return; }

            Vector3 local = GSVolume.ToLocal(transform, p.transform.position);
            if (Mathf.Abs(local.x) > footprint.x * 0.5f || Mathf.Abs(local.z) > footprint.y * 0.5f) { _wasLifting = false; return; }
            if (local.y < -0.5f || local.y > height + 0.5f) { _wasLifting = false; return; }
            PlayerInside = true;

            LiftResponse r = ResponseFor(p.CurrentSize);
            bool lifting = r.acceleration > 0f && r.targetUpSpeed > 0f;
            if (lifting && !_wasLifting) GameAudio.Play(Sfx.UpdraftEnter, p.transform.position, p.CurrentSize == PlayerSize.Small ? 1f : 0.6f);
            _wasLifting = lifting;
            if (r.acceleration <= 0f) return;
            float ceiling = r.maxHeight > 0f ? Mathf.Min(r.maxHeight, height) : height;
            if (local.y > ceiling) return;

            float target = r.targetUpSpeed * Mathf.Clamp01((ceiling - local.y) / topFade);
            var motor = p.Motor;
            float v = motor.VerticalVelocity;
            // ThirdPersonController pins vertical velocity to -2 while grounded; a small upward kick gets us off the floor.
            if (p.IsGrounded && target > 0.3f && v < 0.5f) v = 0.5f;
            motor.VerticalVelocity = Mathf.MoveTowards(v, target, r.acceleration * Time.deltaTime);
        }

        public void SetOn(bool on)
        {
            isOn = on;
            if (_hum != null)
            {
                if (on && !_hum.isPlaying) _hum.Play();
                else if (!on) _hum.Stop();
            }
            if (_particles == null) return;
            if (on) _particles.Play();
            else _particles.Stop();
        }

        public void ResetState() => SetOn(_startOn);

        private void OnDrawGizmos() =>
            GSVolume.DrawBox(transform, new Vector3(0f, height * 0.5f, 0f), new Vector3(footprint.x, height, footprint.y), new Color(0.3f, 0.9f, 1f));
    }
}
