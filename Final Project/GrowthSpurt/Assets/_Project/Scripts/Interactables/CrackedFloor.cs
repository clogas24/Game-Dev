using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// Breaks when Big LANDS on it hard enough. Walking onto it, or growing on it, doesn't count; Small and
    /// Normal never break it. Default 4 m/s = any Big landing from a jump (measured ~6.7 m/s) but not a
    /// step down off a low ledge (~3.8 m/s from 0.3 m).
    /// </summary>
    public class CrackedFloor : BreakableSlab
    {
        [Header("Rule")]
        [Tooltip("Minimum landing speed (m/s). Measured: Big jump ~6.7, Big 6 m drop 16.8, slam ~20.")]
        [Min(0f)] public float minImpactSpeed = 4f;

        private SizeShifter _subscribed;

        protected virtual bool RequiresSlam => false;

        protected override void LayoutDetails(Transform d)
        {
            float w = size.x, l = size.y;
            Strip(d, "Crack0", new Vector3(-w * 0.15f, 0.004f, -l * 0.1f), new Vector3(w * 0.6f, 0.008f, 0.06f), 25f, detailMaterial);
            Strip(d, "Crack1", new Vector3(w * 0.2f, 0.004f, l * 0.15f), new Vector3(w * 0.5f, 0.008f, 0.05f), -40f, detailMaterial);
            Strip(d, "Crack2", new Vector3(0f, 0.004f, -l * 0.25f), new Vector3(w * 0.35f, 0.008f, 0.05f), 75f, detailMaterial);
            Strip(d, "Crack3", new Vector3(-w * 0.3f, 0.004f, l * 0.28f), new Vector3(w * 0.3f, 0.008f, 0.04f), -15f, detailMaterial);
            Strip(d, "Crack4", new Vector3(w * 0.3f, 0.004f, -l * 0.3f), new Vector3(w * 0.25f, 0.008f, 0.04f), 60f, detailMaterial);
        }

        private void Update()
        {
            // Subscribe lazily: the player may enable after us, and may be replaced on scene reload.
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

        private void HandleLanded(PlayerSize size, float impactSpeed)
        {
            if (IsBroken || size != PlayerSize.Big || impactSpeed < minImpactSpeed) return;
            var p = _subscribed;
            if (p == null || !CapsuleOverTop(p)) return;
            if (RequiresSlam && !(p.IsSlamming || p.LastLandingWasSlam)) return;
            Break(Vector3.down * Mathf.Min(impactSpeed * 0.4f, 8f));
        }
    }
}
