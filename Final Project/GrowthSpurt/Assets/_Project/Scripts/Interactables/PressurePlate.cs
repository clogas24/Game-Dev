using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace GrowthSpurt
{
    /// <summary>
    /// Floor plate that reads the total weight on it: the player's SizeShifter.Weight (1/2/3) plus every
    /// crate (PushCrate, mass mapped by GSWeight: &lt;=15 kg = 1, &lt;=30 kg = 2, more = 3). Debris doesn't count.
    /// The plate is flush with the floor and has no collider of its own, so crates slide onto it freely.
    /// </summary>
    public class PressurePlate : GSLayoutBehaviour, IResettable
    {
        public enum Mode
        {
            [Tooltip("Active only while enough weight is on it.")] Hold,
            [Tooltip("Stays active forever once pressed (until a checkpoint reset).")] Latch,
            [Tooltip("Stays active for releaseDelay seconds after the weight leaves.")] Timed,
        }

        [Header("Rule")]
        [Min(1)] public int requiredWeight = 2;
        public Mode mode = Mode.Hold;
        [Tooltip("Timed mode: seconds the plate stays active after the weight drops below requiredWeight.")]
        [Min(0f)] public float releaseDelay = 4f;

        [Header("Shape")]
        public Vector2 size = new Vector2(3f, 3f);
        [Tooltip("How far above the plate weight is detected.")]
        [Min(0.1f)] public float sensorHeight = 0.6f;

        [Header("Look")]
        public Material baseMaterial;
        public Material topMaterial;
        public Color idleColor = new Color(0.95f, 0.72f, 0.2f);
        public Color tooLightColor = new Color(0.95f, 0.45f, 0.15f);
        public Color activeColor = new Color(0.3f, 0.95f, 0.45f);

        [Header("Events")]
        public UnityEvent OnActivated = new UnityEvent();
        public UnityEvent OnDeactivated = new UnityEvent();
        /// <summary>(plate, isActive)</summary>
        public event Action<PressurePlate, bool> Changed;

        public bool IsActive { get; private set; }
        public int CurrentWeight { get; private set; }
        /// <summary>Timed mode: true while the weight is gone but the plate is still holding.</summary>
        public bool IsCountingDown => mode == Mode.Timed && IsActive && _releaseTimer >= 0f;
        /// <summary>1 = just released, 0 = about to switch off.</summary>
        public float CountdownRemaining01 => IsCountingDown && releaseDelay > 0f ? Mathf.Clamp01(_releaseTimer / releaseDelay) : 0f;

        private const float TopIdle = 0.03f, TopPressed = 0.008f;
        private float _releaseTimer = -1f;
        private Transform _top;
        private Renderer _topRenderer;
        private readonly Collider[] _hits = new Collider[24];
        private readonly HashSet<Rigidbody> _bodies = new HashSet<Rigidbody>();

        public override void Layout()
        {
            Box("Base", new Vector3(0f, 0.004f, 0f), new Vector3(size.x + 0.24f, 0.008f, size.y + 0.24f), baseMaterial, false);
            _top = Box("Top", new Vector3(0f, TopIdle * 0.5f, 0f), new Vector3(size.x, TopIdle, size.y), topMaterial, false);
            _topRenderer = RendererOf(_top);
            string modeText = mode == Mode.Timed ? $"TIMED {releaseDelay:0.#}s" : mode.ToString().ToUpperInvariant();
            Text("Label", new Vector3(0f, TopIdle + 0.01f, 0f), Quaternion.Euler(90f, 0f, 0f),
                 $"{GSWeight.Describe(requiredWeight)}\n<size=55%>{modeText}</size>", Mathf.Min(size.x, size.y) * 1.6f,
                 new Color(0.1f, 0.1f, 0.12f));
        }

        private void Update()
        {
            CurrentWeight = MeasureWeight();
            bool heavyEnough = CurrentWeight >= requiredWeight;

            switch (mode)
            {
                case Mode.Hold:
                    SetActive(heavyEnough);
                    break;
                case Mode.Latch:
                    if (heavyEnough) SetActive(true);
                    break;
                case Mode.Timed:
                    if (heavyEnough)
                    {
                        _releaseTimer = -1f;
                        SetActive(true);
                    }
                    else if (IsActive)
                    {
                        if (_releaseTimer < 0f) _releaseTimer = releaseDelay;
                        _releaseTimer -= Time.deltaTime;
                        if (_releaseTimer <= 0f)
                        {
                            _releaseTimer = -1f;
                            SetActive(false);
                        }
                    }
                    break;
            }

            UpdateVisual();
        }

        private int MeasureWeight()
        {
            int weight = 0;
            var player = SizeShifter.Active;
            if (player != null && PlayerOnPlate(player)) weight += player.Weight;

            _bodies.Clear();
            Vector3 center = transform.TransformPoint(new Vector3(0f, sensorHeight * 0.5f + 0.02f, 0f));
            Vector3 half = new Vector3(size.x * 0.5f, sensorHeight * 0.5f, size.y * 0.5f);
            int n = Physics.OverlapBoxNonAlloc(center, half, _hits, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                // Only crates count: debris from a broken floor landing on a plate must not press it.
                Rigidbody rb = _hits[i].attachedRigidbody;
                if (rb != null && !rb.isKinematic && rb.GetComponent<PushCrate>() != null && _bodies.Add(rb))
                    weight += GSWeight.FromMass(rb.mass);
            }
            return weight;
        }

        private bool PlayerOnPlate(SizeShifter p)
        {
            Vector3 local = GSVolume.ToLocal(transform, p.transform.position);
            float reach = p.Radius * 0.5f; // standing half on the plate counts
            return Mathf.Abs(local.x) <= size.x * 0.5f + reach &&
                   Mathf.Abs(local.z) <= size.y * 0.5f + reach &&
                   local.y > -0.3f && local.y < sensorHeight;
        }

        private void SetActive(bool active)
        {
            if (IsActive == active) return;
            IsActive = active;
            if (Time.timeSinceLevelLoad > 0.5f)
                GameAudio.Play(active ? Sfx.PlatePress : Sfx.PlateRelease, transform.position);
            Changed?.Invoke(this, active);
            if (active) OnActivated.Invoke();
            else OnDeactivated.Invoke();
        }

        private void UpdateVisual()
        {
            if (_top == null) return;
            float h = CurrentWeight > 0 || IsActive ? TopPressed : TopIdle;
            _top.localPosition = new Vector3(0f, h * 0.5f, 0f);
            _top.localScale = new Vector3(size.x, h, size.y);

            Color c = IsActive ? activeColor : CurrentWeight > 0 ? tooLightColor : idleColor;
            float glow = IsActive ? 0.6f : 0f;
            if (IsCountingDown && Mathf.Repeat(Time.time * 4f, 1f) > 0.5f) c = tooLightColor;
            GSTint.Set(_topRenderer, c, glow);
        }

        public void ResetState()
        {
            IsActive = false;
            CurrentWeight = 0;
            _releaseTimer = -1f;
            Changed?.Invoke(this, false);
            UpdateVisual();
        }

        private void OnDrawGizmosSelected() =>
            GSVolume.DrawBox(transform, new Vector3(0f, sensorHeight * 0.5f, 0f), new Vector3(size.x, sensorHeight, size.y), Color.yellow);
    }
}
