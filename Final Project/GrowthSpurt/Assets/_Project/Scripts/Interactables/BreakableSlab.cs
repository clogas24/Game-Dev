using UnityEngine;
using UnityEngine.Events;

namespace GrowthSpurt
{
    /// <summary>
    /// Base for floor slabs that break (cracked, reinforced, glass). The slab's TOP is at this transform's
    /// origin and it extends down by <see cref="thickness"/>. Breaking hides the slab (renderer + collider) and
    /// throws debris; ResetState puts it back.
    /// </summary>
    public abstract class BreakableSlab : GSLayoutBehaviour, IResettable
    {
        [Header("Shape (metres)")]
        [Tooltip("X = width, Y = depth (along Z).")]
        public Vector2 size = new Vector2(8f, 6f);
        [Min(0.05f)] public float thickness = 0.5f;

        [Header("Debris")]
        [Min(1)] public int debrisPerSide = 4;
        [Min(0.5f)] public float debrisLifetime = 4f;

        [Header("Look")]
        public Material slabMaterial;
        public Material detailMaterial;

        [Header("Events")]
        public UnityEvent OnBroken = new UnityEvent();

        public bool IsBroken { get; private set; }

        protected Transform Slab { get; private set; }
        private Collider _slabCollider;
        private Renderer _slabRenderer;
        private Transform _details;
        private Transform _debris;

        public override void Layout()
        {
            Slab = Box("Slab", new Vector3(0f, -thickness * 0.5f, 0f), new Vector3(size.x, thickness, size.y), slabMaterial);
            _slabCollider = Slab.GetComponent<Collider>();
            _slabRenderer = Slab.GetComponent<Renderer>();
            _details = Part("Details", null, false);
            _details.localPosition = Vector3.zero;
            LayoutDetails(_details);
        }

        /// <summary>Decoration (cracks, hazard stripes, frame) under the "Details" child. No colliders.</summary>
        protected abstract void LayoutDetails(Transform details);

        /// <summary>Player feet inside the slab's top rectangle (inset metres), near the top surface.</summary>
        protected bool FeetOnTop(SizeShifter p, float inset)
        {
            Vector3 local = GSVolume.ToLocal(transform, p.transform.position);
            return Mathf.Abs(local.x) <= size.x * 0.5f - inset &&
                   Mathf.Abs(local.z) <= size.y * 0.5f - inset &&
                   local.y > -0.4f && local.y < 0.6f;
        }

        /// <summary>Player capsule overlapping the slab's top rectangle at all (for landings).</summary>
        protected bool CapsuleOverTop(SizeShifter p)
        {
            Vector3 local = GSVolume.ToLocal(transform, p.transform.position);
            float r = p.Radius * 0.7f;
            return Mathf.Abs(local.x) <= size.x * 0.5f + r &&
                   Mathf.Abs(local.z) <= size.y * 0.5f + r &&
                   local.y > -0.4f && local.y < 0.8f;
        }

        public void Break(Vector3 push)
        {
            if (IsBroken) return;
            IsBroken = true;
            if (_slabCollider != null) _slabCollider.enabled = false;
            if (_slabRenderer != null) _slabRenderer.enabled = false;
            if (_details != null) _details.gameObject.SetActive(false);

            if (_debris == null)
            {
                _debris = new GameObject("DebrisRoot").transform;
                _debris.SetParent(transform, false);
            }
            GSDebris.Spawn(_debris, transform.TransformPoint(new Vector3(0f, -thickness * 0.5f, 0f)), transform.rotation,
                           new Vector3(size.x, thickness, size.y), DebrisMaterial, debrisPerSide, 1, debrisPerSide, push, debrisLifetime);
            BreakFX();
            OnBroken.Invoke();
        }

        protected virtual Material DebrisMaterial => slabMaterial;

        /// <summary>Sound and particles when it breaks.</summary>
        protected virtual void BreakFX()
        {
            Vector3 c = transform.position;
            GameAudio.Play(Sfx.FloorSmash, c);
            GSFX.Burst(c, new Color(0.85f, 0.6f, 0.35f), 40, 6f, 0.14f, Vector3.down * 2f, Mathf.Min(size.x, size.y) * 0.4f);
            GSFX.Ring(c + Vector3.up * 0.2f, new Color(0.8f, 0.78f, 0.72f, 0.8f), 30, 5f, 0.6f);
        }

        public virtual void ResetState()
        {
            IsBroken = false;
            if (_slabCollider != null) _slabCollider.enabled = true;
            if (_slabRenderer != null) _slabRenderer.enabled = true;
            if (_details != null) _details.gameObject.SetActive(true);
            if (_debris != null)
            {
                Destroy(_debris.gameObject);
                _debris = null;
            }
        }

        // Thin decoration strip lying on the top surface.
        protected Transform Strip(Transform parent, string partName, Vector3 center, Vector3 size, float yaw, Material material)
        {
            var t = Box(partName, center, size, material, false, parent);
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }
    }
}
