using UnityEngine;
using UnityEngine.Events;

namespace GrowthSpurt
{
    /// <summary>
    /// A wall that breaks when Big runs into it fast enough. Default 3 m/s: Big's sprint is 4.0 m/s and walk is
    /// 2.2 m/s, so Big has to sprint. Uses the player's speed from the frame BEFORE the hit (the collision itself
    /// stops the player). Local space: origin at the bottom centre; the wall is <see cref="size"/>.z thick.
    /// </summary>
    public class CrackedWall : GSLayoutBehaviour, IResettable
    {
        [Header("Shape (metres)")]
        public Vector3 size = new Vector3(8f, 6f, 0.8f);

        [Header("Rule")]
        [Tooltip("Big's speed (m/s) needed to break it. Big walk 2.2, Big sprint 4.0.")]
        [Min(0f)] public float minSpeed = 3f;

        [Header("Look")]
        public Material wallMaterial;
        public Material crackMaterial;

        [Header("Events")]
        public UnityEvent OnBroken = new UnityEvent();

        public bool IsBroken { get; private set; }

        private Collider _wallCollider;
        private Renderer _wallRenderer;
        private Transform _details;
        private Transform _debris;
        private SizeShifter _subscribed;

        public override void Layout()
        {
            var wall = Box("Wall", new Vector3(0f, size.y * 0.5f, 0f), size, wallMaterial);
            _wallCollider = wall.GetComponent<Collider>();
            _wallRenderer = wall.GetComponent<Renderer>();
            _details = Part("Details", null, false);
            _details.localPosition = Vector3.zero;
            float f = size.z * 0.5f + 0.01f;
            for (int side = 0; side < 2; side++)
            {
                float z = side == 0 ? -f : f;
                Crack($"Crack{side}a", new Vector3(-size.x * 0.1f, size.y * 0.45f, z), new Vector3(size.x * 0.55f, 0.07f, 0.02f), 35f);
                Crack($"Crack{side}b", new Vector3(size.x * 0.15f, size.y * 0.3f, z), new Vector3(size.x * 0.45f, 0.06f, 0.02f), -50f);
                Crack($"Crack{side}c", new Vector3(0f, size.y * 0.65f, z), new Vector3(size.x * 0.3f, 0.06f, 0.02f), 80f);
            }
        }

        private void Crack(string partName, Vector3 center, Vector3 s, float roll)
        {
            var t = Box(partName, center, s, crackMaterial, false, _details);
            t.localRotation = Quaternion.Euler(0f, 0f, roll);
        }

        private void Update()
        {
            var p = SizeShifter.Active;
            if (p == _subscribed) return;
            if (_subscribed != null) _subscribed.OnControllerHit -= HandleHit;
            _subscribed = p;
            if (_subscribed != null) _subscribed.OnControllerHit += HandleHit;
        }

        private void OnDisable()
        {
            if (_subscribed != null) _subscribed.OnControllerHit -= HandleHit;
            _subscribed = null;
        }

        private void HandleHit(ControllerColliderHit hit)
        {
            if (IsBroken || hit.collider != _wallCollider) return;
            var p = _subscribed;
            if (p == null || p.CurrentSize != PlayerSize.Big || p.HorizontalSpeed < minSpeed) return;
            Vector3 dir = -hit.normal;
            dir.y = 0f;
            Break(dir.normalized * 6f);
        }

        public void Break(Vector3 push)
        {
            if (!IsBroken)
            {
                Vector3 c = transform.position + Vector3.up * size.y * 0.5f;
                GameAudio.Play(Sfx.WallSmash, c);
                GSFX.Burst(c, new Color(0.85f, 0.6f, 0.35f), 50, 7f, 0.15f, push * 0.5f, size.x * 0.3f);
            }
            if (IsBroken) return;
            IsBroken = true;
            _wallCollider.enabled = false;
            _wallRenderer.enabled = false;
            _details.gameObject.SetActive(false);
            _debris = new GameObject("DebrisRoot").transform;
            _debris.SetParent(transform, false);
            GSDebris.Spawn(_debris, transform.TransformPoint(new Vector3(0f, size.y * 0.5f, 0f)), transform.rotation, size,
                           wallMaterial, 4, 3, 1, push, 4f);
            OnBroken.Invoke();
        }

        public void ResetState()
        {
            IsBroken = false;
            if (_wallCollider != null) _wallCollider.enabled = true;
            if (_wallRenderer != null) _wallRenderer.enabled = true;
            if (_details != null) _details.gameObject.SetActive(true);
            if (_debris != null) Destroy(_debris.gameObject);
            _debris = null;
        }
    }
}
