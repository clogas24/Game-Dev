using System.Collections;
using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// Scripted seesaw (no free physics, so it's the same every time). The plank runs along local X:
    /// end A at -X, end B at +X with a crate on it. When something heavy enough (Big) LANDS on end A, end A
    /// tips down and the crate flies along a fixed arc to <see cref="launchTarget"/> and stays there.
    /// Local space: origin on the floor under the pivot.
    /// </summary>
    public class Seesaw : GSLayoutBehaviour, IResettable
    {
        [Header("Shape (metres)")]
        [Min(1f)] public float plankLength = 5f;
        [Min(0.5f)] public float plankWidth = 2.4f;
        [Min(0.05f)] public float plankThickness = 0.25f;
        [Tooltip("0.35 m pivot + 6° tilt puts the raised end A at ~0.86 m: Big's 1.0 m jump lands on it, nobody steps onto it.")]
        [Min(0.1f)] public float pivotHeight = 0.35f;
        [Tooltip("Plank roll at rest (negative = end B down, crate side).")]
        public float restAngle = -6f;
        [Tooltip("Plank roll after the launch (positive = end A down).")]
        public float tippedAngle = 6f;

        [Header("Rule")]
        [Min(1)] public int requiredWeight = 3;
        [Tooltip("Minimum landing speed. 0 by default: jumping up onto the raised end lands near the jump's apex " +
                 "(~0 m/s), so weight is the real rule. Raise it to demand a drop from higher up.")]
        [Min(0f)] public float minImpactSpeed = 0f;

        [Header("Launch")]
        public PushCrate crate;
        public Transform launchTarget;
        [Min(0.1f)] public float flightTime = 1f;
        [Min(0f)] public float arcHeight = 3.5f;
        [Min(0.05f)] public float tipTime = 0.2f;

        [Header("Look")]
        public Material plankMaterial;
        public Material baseMaterial;
        public Material padMaterial;

        public bool HasLaunched { get; private set; }

        private Transform _plank;
        private Coroutine _routine;
        private SizeShifter _subscribed;

        public override void Layout()
        {
            Box("Pivot", new Vector3(0f, pivotHeight * 0.5f, 0f), new Vector3(0.6f, pivotHeight, plankWidth * 0.8f), baseMaterial);
            _plank = Part("Plank", null, false);
            _plank.localPosition = new Vector3(0f, pivotHeight, 0f);
            if (!Application.isPlaying) _plank.localRotation = Quaternion.Euler(0f, 0f, restAngle);
            Box("PlankMesh", new Vector3(0f, plankThickness * 0.5f, 0f), new Vector3(plankLength, plankThickness, plankWidth), plankMaterial, true, _plank);
            Box("PadA", new Vector3(-plankLength * 0.3f, plankThickness + 0.005f, 0f), new Vector3(plankLength * 0.35f, 0.01f, plankWidth * 0.9f), padMaterial, false, _plank);

            if (launchTarget == null)
            {
                var t = transform.Find("LaunchTarget");
                if (t == null)
                {
                    t = new GameObject("LaunchTarget").transform;
                    t.SetParent(transform, false);
                    t.localPosition = new Vector3(2f, 0.5f, 9f);
                }
                launchTarget = t;
            }
        }

        /// <summary>Where the crate rests on end B at the rest angle (world space).</summary>
        public void GetCrateRestPose(out Vector3 position, out Quaternion rotation)
        {
            if (_plank == null) Layout();
            Quaternion plankRot = transform.rotation * Quaternion.Euler(0f, 0f, restAngle);
            Vector3 pivot = transform.TransformPoint(new Vector3(0f, pivotHeight, 0f));
            float half = crate != null ? crate.transform.lossyScale.y * 0.5f : 0.5f;
            position = pivot + plankRot * new Vector3(plankLength * 0.5f - 0.75f, plankThickness + half, 0f);
            rotation = plankRot;
        }

        /// <summary>Editor: put the crate on end B and make it kinematic (call after assigning the crate).</summary>
        public void PlaceCrate()
        {
            if (crate == null) return;
            GetCrateRestPose(out var pos, out var rot);
            crate.transform.SetPositionAndRotation(pos, rot);
            var rb = crate.GetComponent<Rigidbody>();
            rb.isKinematic = true;
        }

        private void Update()
        {
            var p = SizeShifter.Active;
            if (p == _subscribed) return;
            if (_subscribed != null) _subscribed.OnLanded -= HandleLanded;
            _subscribed = p;
            if (_subscribed != null) _subscribed.OnLanded += HandleLanded;
        }

        private void OnDisable()
        {
            if (_subscribed != null) _subscribed.OnLanded -= HandleLanded;
            _subscribed = null;
        }

        private void HandleLanded(PlayerSize size, float impact)
        {
            var p = _subscribed;
            if (HasLaunched || p == null || p.Weight < requiredWeight || impact < minImpactSpeed) return;
            // feet over the end-A half of the plank?
            Vector3 local = Quaternion.Inverse(_plank.rotation) * (p.transform.position - _plank.position);
            if (local.x > -0.3f || local.x < -plankLength * 0.5f - p.Radius) return;
            // Big's wide capsule often lands on the plank's edge with its feet just past it: allow a full radius.
            if (Mathf.Abs(local.z) > plankWidth * 0.5f + p.Radius || local.y < -0.6f || local.y > 1.2f) return;
            Launch();
        }

        public void Launch()
        {
            if (HasLaunched) return;
            HasLaunched = true;
            _routine = StartCoroutine(LaunchRoutine());
        }

        private IEnumerator LaunchRoutine()
        {
            Quaternion from = Quaternion.Euler(0f, 0f, restAngle), to = Quaternion.Euler(0f, 0f, tippedAngle);
            Vector3 start = crate != null ? crate.transform.position : Vector3.zero;
            Quaternion startRot = crate != null ? crate.transform.rotation : Quaternion.identity;
            Vector3 end = launchTarget.position;
            Quaternion endRot = launchTarget.rotation;
            if (crate != null) crate.Body.isKinematic = true;
            GameAudio.Play(Sfx.SeesawThunk, transform.position);

            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / tipTime;
                _plank.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }

            t = 0f;
            while (crate != null && t < 1f)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / flightTime);
                Vector3 pos = Vector3.Lerp(start, end, t) + Vector3.up * (arcHeight * 4f * t * (1f - t));
                crate.Body.MovePosition(pos);
                crate.Body.MoveRotation(Quaternion.Slerp(startRot, endRot, t));
                crate.transform.SetPositionAndRotation(pos, Quaternion.Slerp(startRot, endRot, t));
                yield return null;
            }
            // Lands exactly on the target and stays (kinematic) so it's a reliable step.
            if (crate != null)
            {
                crate.transform.SetPositionAndRotation(end, endRot);
                GameAudio.Play(Sfx.CrateLand, end);
                GSFX.Ring(end - Vector3.up * 0.45f, new Color(0.8f, 0.78f, 0.72f, 0.8f), 16, 3f, 0.35f);
            }
            _routine = null;
        }

        public void ResetState()
        {
            if (_routine != null) StopCoroutine(_routine);
            _routine = null;
            HasLaunched = false;
            if (_plank != null) _plank.localRotation = Quaternion.Euler(0f, 0f, restAngle);
            if (crate != null)
            {
                GetCrateRestPose(out var pos, out var rot);
                crate.Body.isKinematic = true;
                crate.transform.SetPositionAndRotation(pos, rot);
            }
        }

        private void Start() => ResetState();

        private void OnDrawGizmosSelected()
        {
            if (launchTarget == null) return;
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireCube(launchTarget.position, Vector3.one);
        }
    }
}
