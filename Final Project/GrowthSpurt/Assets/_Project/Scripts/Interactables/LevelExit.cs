using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>Walk in to finish the run (LevelManager shows the ESCAPED screen). Local origin on the floor.</summary>
    public class LevelExit : GSLayoutBehaviour
    {
        public Vector3 size = new Vector3(8f, 5f, 4f);
        public Material frameMaterial;
        public Material glowMaterial;

        private Renderer _glow;

        public override void Layout()
        {
            float w = size.x, h = size.y;
            Box("PostLeft", new Vector3(-w * 0.5f + 0.2f, h * 0.5f, size.z * 0.5f), new Vector3(0.4f, h, 0.4f), frameMaterial, false);
            Box("PostRight", new Vector3(w * 0.5f - 0.2f, h * 0.5f, size.z * 0.5f), new Vector3(0.4f, h, 0.4f), frameMaterial, false);
            Box("Lintel", new Vector3(0f, h - 0.2f, size.z * 0.5f), new Vector3(w, 0.4f, 0.4f), frameMaterial, false);
            _glow = RendererOf(Box("Glow", new Vector3(0f, 0.01f, 0f), new Vector3(w - 0.8f, 0.02f, size.z), glowMaterial, false));
            Text("Label", new Vector3(0f, h + 0.6f, size.z * 0.5f), Quaternion.identity, "EXIT", 6f, new Color(0.4f, 1f, 0.6f));
        }

        private void Update()
        {
            GSTint.Set(_glow, new Color(0.3f, 1f, 0.5f), Mathf.Lerp(0.5f, 2f, 0.5f + 0.5f * Mathf.Sin(Time.time * 2.5f)));
            var p = SizeShifter.Active;
            if (p != null && GSVolume.Contains(transform, new Vector3(0f, size.y * 0.5f, 0f), size, GSVolume.PlayerCenter(p)))
                LevelManager.Instance?.CompleteLevel();
        }

        private void OnDrawGizmos() => GSVolume.DrawBox(transform, new Vector3(0f, size.y * 0.5f, 0f), size, Color.green);
    }
}
