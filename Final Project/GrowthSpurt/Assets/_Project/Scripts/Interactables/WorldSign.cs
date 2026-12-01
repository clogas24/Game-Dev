using TMPro;
using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// Greybox hint text in the world ("Q - Shrink"). Readable from the -Z side (looking +Z) unless
    /// <see cref="billboard"/> turns it to face the camera.
    /// </summary>
    public class WorldSign : GSLayoutBehaviour
    {
        [TextArea(1, 4)] public string text = "Q - SHRINK";
        [Min(0.5f)] public float fontSize = 4f;
        public Color color = Color.white;
        [Tooltip("Turn (yaw only) to face the camera every frame.")]
        public bool billboard;
        [Tooltip("Teaching signs are hidden in Time Trial (prompts and hints are too). Turn off for wayfinding signs (EXIT, LOCKED).")]
        public bool hideInTimeTrial = true;

        private void Start()
        {
            if (hideInTimeTrial && GameSession.IsTimeTrial) gameObject.SetActive(false);
        }

        private TextMeshPro _tmp;
        private Transform _cam;

        public override void Layout()
        {
            _tmp = Text("Text", Vector3.zero, Quaternion.identity, text, fontSize, color);
            _tmp.outlineWidth = 0.2f;
            _tmp.outlineColor = new Color32(15, 18, 28, 255);
        }

        private void LateUpdate()
        {
            if (!billboard) return;
            if (_cam == null && Camera.main != null) _cam = Camera.main.transform;
            if (_cam == null) return;
            Vector3 d = transform.position - _cam.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(d);
        }
    }
}
