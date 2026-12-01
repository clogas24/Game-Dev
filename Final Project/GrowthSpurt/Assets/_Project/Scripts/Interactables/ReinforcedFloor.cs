using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// Like CrackedFloor, but ONLY a mid-air slam breaks it (grow to Big while airborne, then land), and the
    /// landing must be fast. Default 12 m/s: a slam from an updraft lands at ~20 m/s, while growing to Big
    /// during an ordinary Normal jump lands at only ~8-9 m/s. A plain Big landing (even a 6 m drop at 16.8 m/s)
    /// never breaks it, because it isn't a slam. Dark steel with hazard stripes so it reads differently.
    /// </summary>
    public class ReinforcedFloor : CrackedFloor
    {
        protected override bool RequiresSlam => true;

        protected override void BreakFX()
        {
            base.BreakFX();
            GameAudio.Play(Sfx.Slam, transform.position, 1f, 0.8f);
            GSFX.Burst(transform.position, new Color(1f, 0.8f, 0.3f), 30, 9f, 0.08f, Vector3.up * 2f);
        }

        private void Reset() => minImpactSpeed = 12f;

        protected override void LayoutDetails(Transform d)
        {
            float w = size.x, l = size.y;
            for (int i = 0; i < 5; i++)
            {
                float z = Mathf.Lerp(-l * 0.4f, l * 0.4f, i / 4f);
                Strip(d, $"Hazard{i}", new Vector3(0f, 0.004f, z), new Vector3(w * 0.9f, 0.008f, 0.3f), 30f, detailMaterial);
            }
            float bx = w * 0.5f - 0.3f, bz = l * 0.5f - 0.3f;
            Strip(d, "Bolt0", new Vector3(-bx, 0.03f, -bz), new Vector3(0.25f, 0.06f, 0.25f), 0f, detailMaterial);
            Strip(d, "Bolt1", new Vector3(bx, 0.03f, -bz), new Vector3(0.25f, 0.06f, 0.25f), 0f, detailMaterial);
            Strip(d, "Bolt2", new Vector3(-bx, 0.03f, bz), new Vector3(0.25f, 0.06f, 0.25f), 0f, detailMaterial);
            Strip(d, "Bolt3", new Vector3(bx, 0.03f, bz), new Vector3(0.25f, 0.06f, 0.25f), 0f, detailMaterial);
        }
    }
}
