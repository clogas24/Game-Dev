using System.Collections.Generic;
using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// Holds a total weight up to maxWeight (default 2 = Normal) and shatters as soon as more is standing on it,
    /// e.g. Big (weight 3), growing to Big on it, or a heavy crate. The player counts only when their feet are
    /// actually over the glass, so brushing the edge with Big's wide capsule doesn't break it.
    /// </summary>
    public class GlassFloor : BreakableSlab
    {
        [Header("Rule")]
        [Tooltip("Heaviest total weight it holds. 2 = Normal is fine, Big (3) breaks it.")]
        [Min(0)] public int maxWeight = 2;
        [Tooltip("Seconds of overload before it shatters (a short creak).")]
        [Min(0f)] public float breakDelay = 0.08f;

        private float _overload;
        private readonly Collider[] _hits = new Collider[16];
        private readonly HashSet<Rigidbody> _bodies = new HashSet<Rigidbody>();

        protected override void LayoutDetails(Transform d)
        {
            float w = size.x, l = size.y, t = 0.06f;
            Strip(d, "FrameN", new Vector3(0f, 0.01f, l * 0.5f - t * 0.5f), new Vector3(w, 0.03f, t), 0f, detailMaterial);
            Strip(d, "FrameS", new Vector3(0f, 0.01f, -l * 0.5f + t * 0.5f), new Vector3(w, 0.03f, t), 0f, detailMaterial);
            Strip(d, "FrameE", new Vector3(w * 0.5f - t * 0.5f, 0.01f, 0f), new Vector3(t, 0.03f, l), 0f, detailMaterial);
            Strip(d, "FrameW", new Vector3(-w * 0.5f + t * 0.5f, 0.01f, 0f), new Vector3(t, 0.03f, l), 0f, detailMaterial);
            Strip(d, "Mullion", new Vector3(0f, 0.01f, 0f), new Vector3(t, 0.03f, l), 0f, detailMaterial);
        }

        private void Update()
        {
            if (IsBroken) return;

            int weight = 0;
            var p = SizeShifter.Active;
            if (p != null && p.IsGrounded && FeetOnTop(p, 0.05f)) weight += p.Weight;

            _bodies.Clear();
            Vector3 center = transform.TransformPoint(new Vector3(0f, 0.3f, 0f));
            Vector3 half = new Vector3(size.x * 0.5f, 0.28f, size.y * 0.5f);
            int n = Physics.OverlapBoxNonAlloc(center, half, _hits, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var rb = _hits[i].attachedRigidbody; // crates only, never debris
                if (rb != null && !rb.isKinematic && rb.GetComponent<PushCrate>() != null && _bodies.Add(rb))
                    weight += GSWeight.FromMass(rb.mass);
            }

            if (weight > maxWeight)
            {
                _overload += Time.deltaTime;
                if (_overload >= breakDelay) Break(Vector3.down * 3f);
            }
            else
            {
                _overload = 0f;
            }
        }

        protected override void BreakFX()
        {
            Vector3 c = transform.position;
            GameAudio.Play(Sfx.GlassShatter, c);
            GSFX.Burst(c, new Color(0.7f, 0.92f, 1f, 0.9f), 70, 5f, 0.1f, Vector3.down * 1.5f, Mathf.Min(size.x, size.y) * 0.45f);
        }

        public override void ResetState()
        {
            base.ResetState();
            _overload = 0f;
        }
    }
}
