using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// A volume that blows along its local +Z on a fixed cycle: calm, warning (flashing lights), gust.
    /// Small is blown hard, Normal a lot, Big not at all (Big is anchored). Pushes through
    /// ThirdPersonController.AddExternalVelocity, so walls still stop the player.
    /// Local space: origin at the centre of the volume.
    /// </summary>
    public class WindGust : GSLayoutBehaviour, IResettable
    {
        public enum Phase { Calm, Warning, Gust }

        [Header("Volume (local, wind blows along +Z)")]
        public Vector3 size = new Vector3(10f, 7f, 8f);

        [Header("Cycle (seconds)")]
        [Min(0f)] public float calmTime = 2.5f;
        [Min(0f)] public float warningTime = 1f;
        [Min(0.1f)] public float gustTime = 2f;
        [Tooltip("Shifts this gust's cycle, so neighbouring gusts can alternate.")]
        public float phaseOffset;
        [Min(0.01f)] public float rampTime = 0.25f;

        [Header("Push per size (m/s)")]
        public float smallPush = 10f;
        public float normalPush = 6f;
        public float bigPush = 0f;

        [Header("Look")]
        public Material lightMaterial;
        public Material particleMaterial;
        [Min(1)] public int lightCount = 3;

        public Phase CurrentPhase { get; private set; }
        /// <summary>Seconds until the current phase ends.</summary>
        public float PhaseTimeLeft { get; private set; }
        /// <summary>0..1 gust strength right now (ramps in and out).</summary>
        public float Strength { get; private set; }

        private float _cycleStart;
        private ParticleSystem _particles;
        private Renderer[] _lights;
        private Phase _lastPhase = Phase.Calm;

        public float CycleLength => calmTime + warningTime + gustTime;

        protected override void Awake()
        {
            base.Awake();
            _cycleStart = Time.time;
        }

        public override void Layout()
        {
            _lights = new Renderer[lightCount];
            for (int i = 0; i < lightCount; i++)
            {
                float x = lightCount == 1 ? 0f : Mathf.Lerp(-size.x * 0.4f, size.x * 0.4f, i / (float)(lightCount - 1));
                _lights[i] = RendererOf(Box($"Light{i}", new Vector3(x, size.y * 0.5f - 0.5f, -size.z * 0.5f + 0.05f),
                                            new Vector3(0.5f, 0.5f, 0.1f), lightMaterial, false));
            }

            var pt = Part("Particles", null, false);
            pt.localPosition = new Vector3(0f, 0f, -size.z * 0.5f);
            pt.localRotation = Quaternion.identity; // emits along +Z
            _particles = pt.GetComponent<ParticleSystem>();
            if (_particles == null) _particles = pt.gameObject.AddComponent<ParticleSystem>();
            var main = _particles.main;
            main.loop = true;
            main.startSpeed = 16f;
            main.startLifetime = size.z / 16f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
            main.startColor = new Color(1f, 1f, 1f, 0.55f);
            main.maxParticles = 400;
            var emission = _particles.emission;
            emission.rateOverTime = 0f;
            var shape = _particles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(size.x, size.y, 0.1f);
            var renderer = _particles.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 6f;
            if (particleMaterial != null) renderer.sharedMaterial = particleMaterial;
        }

        private void Update()
        {
            float cycle = Mathf.Max(0.01f, CycleLength);
            float t = Mathf.Repeat(Time.time - _cycleStart + phaseOffset, cycle);

            if (t < calmTime)
            {
                CurrentPhase = Phase.Calm;
                PhaseTimeLeft = calmTime - t;
            }
            else if (t < calmTime + warningTime)
            {
                CurrentPhase = Phase.Warning;
                PhaseTimeLeft = calmTime + warningTime - t;
            }
            else
            {
                CurrentPhase = Phase.Gust;
                float g = t - calmTime - warningTime;
                PhaseTimeLeft = gustTime - g;
            }

            if (CurrentPhase != _lastPhase)
            {
                _lastPhase = CurrentPhase;
                if (CurrentPhase == Phase.Warning) GameAudio.Play(Sfx.WindWarning, transform.position);
                else if (CurrentPhase == Phase.Gust) GameAudio.Play(Sfx.WindGust, transform.position);
            }

            float target = CurrentPhase == Phase.Gust ? 1f : 0f;
            if (CurrentPhase == Phase.Gust && PhaseTimeLeft < rampTime) target = PhaseTimeLeft / rampTime;
            Strength = Mathf.MoveTowards(Strength, target, Time.deltaTime / rampTime);

            UpdateLook();
            PushPlayer();
        }

        private void UpdateLook()
        {
            Color c;
            float glow;
            switch (CurrentPhase)
            {
                case Phase.Warning:
                    bool on = Mathf.Repeat(Time.time * 6f, 1f) < 0.5f;
                    c = on ? new Color(1f, 0.6f, 0.1f) : new Color(0.3f, 0.15f, 0.05f);
                    glow = on ? 2.5f : 0.2f;
                    break;
                case Phase.Gust:
                    c = new Color(1f, 0.25f, 0.15f);
                    glow = 2f;
                    break;
                default:
                    c = new Color(0.3f, 0.8f, 0.4f);
                    glow = 0.6f;
                    break;
            }
            if (_lights != null)
                foreach (var r in _lights) GSTint.Set(r, c, glow);

            if (_particles != null)
            {
                var emission = _particles.emission;
                emission.rateOverTime = Strength * 6f * size.x * size.y;
            }
        }

        private void PushPlayer()
        {
            var p = SizeShifter.Active;
            if (p == null || Strength <= 0f) return;
            if (!GSVolume.Contains(transform, Vector3.zero, size, GSVolume.PlayerCenter(p))) return;
            float push = p.CurrentSize == PlayerSize.Small ? smallPush : p.CurrentSize == PlayerSize.Big ? bigPush : normalPush;
            if (push > 0f) p.Motor.AddExternalVelocity(transform.forward * (push * Strength));
        }

        /// <summary>Restart the cycle from the beginning of the calm phase.</summary>
        public void ResetState()
        {
            _cycleStart = Time.time;
            Strength = 0f;
            _lastPhase = Phase.Calm;
        }

        private void OnDrawGizmos()
        {
            GSVolume.DrawBox(transform, Vector3.zero, size, new Color(1f, 1f, 1f, 0.6f));
            Gizmos.color = Color.white;
            Gizmos.DrawRay(transform.position, transform.forward * size.z * 0.5f);
        }
    }
}
