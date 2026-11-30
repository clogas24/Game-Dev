using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// A wall section with a low duct only Small fits through (Small is 0.72 m tall, Normal 1.8 m).
    /// Geometry plus a cue: a grate frame and a pulsing cyan strip above the opening on both faces.
    /// Local space: origin at the bottom centre of the wall.
    /// </summary>
    public class Vent : GSLayoutBehaviour
    {
        [Header("Shape (metres)")]
        [Min(0.5f)] public float wallWidth = 4f;
        [Min(1f)] public float wallHeight = 12f;
        [Tooltip("Wall thickness = duct length.")]
        [Min(0.2f)] public float thickness = 1.5f;
        [Min(0.3f)] public float openingWidth = 0.8f;
        [Tooltip("0.9 m: Small (0.72 m) fits, Normal (1.8 m) doesn't.")]
        [Min(0.3f)] public float openingHeight = 0.9f;
        public float openingCenterX;

        [Header("Look")]
        public Material wallMaterial;
        public Material grateMaterial;
        public Material cueMaterial;
        public Color cueColor = new Color(0.2f, 0.9f, 1f);

        private Renderer _cueFront, _cueBack;

        public override void Layout()
        {
            float half = wallWidth * 0.5f;
            float ow = Mathf.Min(openingWidth, wallWidth), oh = Mathf.Min(openingHeight, wallHeight);
            float left = openingCenterX - ow * 0.5f, right = openingCenterX + ow * 0.5f;

            Box("WallLeft", new Vector3((-half + left) * 0.5f, wallHeight * 0.5f, 0f), new Vector3(left + half, wallHeight, thickness), wallMaterial);
            Box("WallRight", new Vector3((right + half) * 0.5f, wallHeight * 0.5f, 0f), new Vector3(half - right, wallHeight, thickness), wallMaterial);
            Box("WallTop", new Vector3(openingCenterX, (oh + wallHeight) * 0.5f, 0f), new Vector3(ow, wallHeight - oh, thickness), wallMaterial);

            // Grate frame sticking out of both faces (visual only)
            float depth = thickness + 0.12f;
            Box("GrateLeft", new Vector3(left - 0.06f, oh * 0.5f, 0f), new Vector3(0.12f, oh + 0.12f, depth), grateMaterial, false);
            Box("GrateRight", new Vector3(right + 0.06f, oh * 0.5f, 0f), new Vector3(0.12f, oh + 0.12f, depth), grateMaterial, false);
            Box("GrateTop", new Vector3(openingCenterX, oh + 0.06f, 0f), new Vector3(ow + 0.24f, 0.12f, depth), grateMaterial, false);
            Box("GrateSlat", new Vector3(openingCenterX, oh - 0.02f, 0f), new Vector3(ow, 0.04f, depth), grateMaterial, false);

            float face = thickness * 0.5f + 0.07f;
            _cueFront = RendererOf(Box("CueFront", new Vector3(openingCenterX, oh + 0.3f, -face), new Vector3(ow + 0.24f, 0.12f, 0.04f), cueMaterial, false));
            _cueBack = RendererOf(Box("CueBack", new Vector3(openingCenterX, oh + 0.3f, face), new Vector3(ow + 0.24f, 0.12f, 0.04f), cueMaterial, false));
        }

        private void Update()
        {
            float glow = Mathf.Lerp(0.6f, 2.2f, 0.5f + 0.5f * Mathf.Sin(Time.time * 3f));
            GSTint.Set(_cueFront, cueColor, glow);
            GSTint.Set(_cueBack, cueColor, glow);
        }
    }
}
