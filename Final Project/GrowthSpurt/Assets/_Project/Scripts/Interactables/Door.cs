using System.Collections.Generic;
using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// A wall section with a door opening. The panel slides up into the wall above the opening when ALL of its
    /// plates are active. The opening height is the point: 2.6 m lets Normal (1.8 m) through but not Big (~4 m).
    /// While a Timed plate is counting down, a warning light flashes and a bar above the door shows the time left.
    /// The door never closes on anything standing in the doorway (it waits), so it can't crush or trap.
    /// Local space: origin at the bottom centre of the wall, approach side is -Z.
    /// </summary>
    public class Door : GSLayoutBehaviour, IResettable
    {
        [Header("Control")]
        [Tooltip("All of these must be active for the door to open.")]
        public List<PressurePlate> plates = new List<PressurePlate>();
        [Tooltip("Never opens (e.g. the locked door next to the first vent).")]
        public bool locked;

        [Header("Shape (metres)")]
        [Min(0.5f)] public float wallWidth = 8f;
        [Min(1f)] public float wallHeight = 12f;
        [Min(0.2f)] public float thickness = 1.5f;
        [Min(0.3f)] public float openingWidth = 2f;
        [Tooltip("2.6 m: Normal fits, Big doesn't.")]
        [Min(0.3f)] public float openingHeight = 2.6f;
        [Tooltip("Opening centre along the wall (0 = middle).")]
        public float openingCenterX;

        [Header("Motion")]
        [Min(0.05f)] public float openTime = 0.6f;
        [Min(0.05f)] public float closeTime = 0.45f;

        [Header("Look")]
        public Material wallMaterial;
        public Material panelMaterial;
        public Material frameMaterial;
        public Material lightMaterial;

        public bool IsOpen => _open01 >= 0.99f;
        public float Open01 => _open01;

        private float _open01;
        private bool _wantOpen;
        private int _lastTick = -1;
        private Transform _panel;
        private Collider _panelCollider;
        private Renderer _lightFront, _lightBack;
        private Transform _barFill;
        private Renderer _barFillRenderer;
        private readonly Collider[] _hits = new Collider[16];

        public override void Layout()
        {
            float half = wallWidth * 0.5f;
            float ow = Mathf.Min(openingWidth, wallWidth), oh = Mathf.Min(openingHeight, wallHeight);
            float left = openingCenterX - ow * 0.5f, right = openingCenterX + ow * 0.5f;

            Box("WallLeft", new Vector3((-half + left) * 0.5f, wallHeight * 0.5f, 0f), new Vector3(left + half, wallHeight, thickness), wallMaterial);
            Box("WallRight", new Vector3((right + half) * 0.5f, wallHeight * 0.5f, 0f), new Vector3(half - right, wallHeight, thickness), wallMaterial);
            Box("WallTop", new Vector3(openingCenterX, (oh + wallHeight) * 0.5f, 0f), new Vector3(ow, wallHeight - oh, thickness), wallMaterial);

            _panel = Box("Panel", PanelCenter(), new Vector3(ow - 0.02f, oh, Mathf.Min(0.3f, thickness * 0.5f)), panelMaterial);
            _panelCollider = _panel.GetComponent<Collider>();

            float face = thickness * 0.5f + 0.05f;
            Box("FrameLeft", new Vector3(left - 0.08f, oh * 0.5f + 0.08f, 0f), new Vector3(0.16f, oh + 0.16f, thickness + 0.1f), frameMaterial, false);
            Box("FrameRight", new Vector3(right + 0.08f, oh * 0.5f + 0.08f, 0f), new Vector3(0.16f, oh + 0.16f, thickness + 0.1f), frameMaterial, false);
            Box("FrameTop", new Vector3(openingCenterX, oh + 0.08f, 0f), new Vector3(ow + 0.32f, 0.16f, thickness + 0.1f), frameMaterial, false);

            _lightFront = RendererOf(Box("LightFront", new Vector3(openingCenterX, oh + 0.55f, -face), new Vector3(0.6f, 0.3f, 0.1f), lightMaterial, false));
            _lightBack = RendererOf(Box("LightBack", new Vector3(openingCenterX, oh + 0.55f, face), new Vector3(0.6f, 0.3f, 0.1f), lightMaterial, false));
            Box("BarBack", new Vector3(openingCenterX, oh + 0.28f, -face), new Vector3(ow, 0.12f, 0.06f), frameMaterial, false);
            _barFill = Box("BarFill", new Vector3(openingCenterX, oh + 0.28f, -face - 0.02f), new Vector3(ow, 0.1f, 0.06f), lightMaterial, false);
            _barFillRenderer = RendererOf(_barFill);
            SetBar(0f);
        }

        // Eased (smoothstep) so the panel accelerates and settles instead of sliding linearly.
        private Vector3 PanelCenter() =>
            new Vector3(openingCenterX, Mathf.Min(openingHeight, wallHeight) * (0.5f + Mathf.SmoothStep(0f, 1f, _open01)), 0f);

        private void Update()
        {
            bool want = !locked && plates.Count > 0 && AllPlatesActive();
            if (!want && _open01 > 0f && DoorwayOccupied()) want = true; // never close on someone
            if (want != _wantOpen)
            {
                _wantOpen = want;
                if (Time.timeSinceLevelLoad > 0.5f)
                    GameAudio.Play(want ? Sfx.DoorOpen : Sfx.DoorClose, transform.TransformPoint(new Vector3(openingCenterX, 1.5f, 0f)));
            }

            float speed = want ? 1f / openTime : 1f / closeTime;
            _open01 = Mathf.MoveTowards(_open01, want ? 1f : 0f, speed * Time.deltaTime);
            if (_panel != null) _panel.localPosition = PanelCenter();

            UpdateWarning();
        }

        private bool AllPlatesActive()
        {
            foreach (var p in plates)
                if (p == null || !p.IsActive) return false;
            return true;
        }

        private void UpdateWarning()
        {
            float countdown = -1f;
            foreach (var p in plates)
                if (p != null && p.IsCountingDown) countdown = Mathf.Max(countdown, p.CountdownRemaining01);

            Color c;
            float glow;
            if (countdown >= 0f)
            {
                // flash faster as time runs out
                float rate = Mathf.Lerp(9f, 3f, countdown);
                bool on = Mathf.Repeat(Time.time * rate, 1f) < 0.5f;
                c = on ? new Color(1f, 0.55f, 0.1f) : new Color(0.35f, 0.1f, 0.05f);
                glow = on ? 2f : 0.2f;
                SetBar(countdown);
                // tick every half second, every quarter second near the end
                float left = 0f;
                foreach (var p in plates)
                    if (p != null && p.IsCountingDown) left = Mathf.Max(left, p.CountdownRemaining01 * p.releaseDelay);
                int tick = left < 1.5f ? Mathf.FloorToInt(left * 4f) : Mathf.FloorToInt(left * 2f) + 100;
                if (tick != _lastTick)
                {
                    _lastTick = tick;
                    GameAudio.Play(Sfx.Tick, transform.TransformPoint(new Vector3(openingCenterX, 3f, 0f)), left < 1.5f ? 1f : 0.7f, left < 1.5f ? 1.25f : 1f);
                }
            }
            else
            {
                _lastTick = -1;
                bool open = _open01 > 0.5f;
                c = open ? new Color(0.3f, 1f, 0.45f) : new Color(1f, 0.18f, 0.15f);
                glow = 1.2f;
                SetBar(0f);
            }
            GSTint.Set(_lightFront, c, glow);
            GSTint.Set(_lightBack, c, glow);
        }

        private void SetBar(float fraction)
        {
            if (_barFill == null) return;
            float ow = Mathf.Min(openingWidth, wallWidth);
            float w = Mathf.Max(0.001f, ow * fraction);
            Vector3 p = _barFill.localPosition;
            _barFill.localPosition = new Vector3(openingCenterX - ow * 0.5f + w * 0.5f, p.y, p.z);
            _barFill.localScale = new Vector3(w, 0.1f, 0.06f);
            GSTint.Set(_barFillRenderer, Color.Lerp(new Color(1f, 0.2f, 0.1f), new Color(1f, 0.8f, 0.2f), fraction), 1.5f);
        }

        private bool DoorwayOccupied()
        {
            float ow = Mathf.Min(openingWidth, wallWidth), oh = Mathf.Min(openingHeight, wallHeight);
            Vector3 center = transform.TransformPoint(new Vector3(openingCenterX, oh * 0.5f, 0f));
            Vector3 half = new Vector3(ow * 0.5f - 0.05f, oh * 0.5f - 0.05f, thickness * 0.5f + 0.35f);
            int n = Physics.OverlapBoxNonAlloc(center, half, _hits, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = _hits[i];
                if (c == _panelCollider || c.transform.IsChildOf(transform)) continue;
                if (c.GetComponent<SizeShifter>() != null) return true;
                if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) return true;
            }
            return false;
        }

        public void ResetState()
        {
            _open01 = 0f;
            _wantOpen = false;
            if (_panel != null) _panel.localPosition = PanelCenter();
            SetBar(0f);
        }

        private void OnDrawGizmosSelected()
        {
            float oh = Mathf.Min(openingHeight, wallHeight);
            GSVolume.DrawBox(transform, new Vector3(openingCenterX, oh * 0.5f, 0f), new Vector3(openingWidth, oh, thickness), Color.cyan);
        }
    }
}
