using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// Walking into the volume makes this the respawn point (only moving forward: a higher <see cref="order"/>
    /// than the current one). Respawning puts the player on the SpawnPoint child with its facing and
    /// <see cref="spawnSize"/>, and resets every interactable in <see cref="section"/>.
    /// Local space: origin = spawn point on the floor, facing +Z.
    /// </summary>
    public class Checkpoint : GSLayoutBehaviour
    {
        [Header("Rule")]
        [Tooltip("Progress order. Only a higher order replaces the current checkpoint.")]
        public int order;
        public PlayerSize spawnSize = PlayerSize.Normal;
        [Tooltip("Interactables under this section are reset when the player respawns here.")]
        public LevelSection section;

        [Header("Volume (local)")]
        public Vector3 triggerSize = new Vector3(8f, 6f, 3f);

        [Header("Look")]
        public Material padMaterial;
        public Material lightMaterial;

        public bool IsActivated { get; private set; }
        public Vector3 SpawnPosition => transform.position + Vector3.up * 0.05f;
        public Quaternion SpawnRotation => Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

        private Renderer _pad, _light;

        public override void Layout()
        {
            _pad = RendererOf(Box("Pad", new Vector3(0f, 0.006f, 0f), new Vector3(2.2f, 0.012f, 2.2f), padMaterial, false));
            _light = RendererOf(Box("Beacon", new Vector3(triggerSize.x * 0.5f - 0.35f, 1.2f, 0f), new Vector3(0.25f, 2.4f, 0.25f), lightMaterial, false));
            Paint();
        }

        private void Update()
        {
            if (IsActivated) return;
            var p = SizeShifter.Active;
            if (p == null) return;
            if (GSVolume.Contains(transform, new Vector3(0f, triggerSize.y * 0.5f, 0f), triggerSize, GSVolume.PlayerCenter(p)))
                LevelManager.Instance?.ActivateCheckpoint(this);
        }

        /// <summary>Called by LevelManager when this becomes the respawn point.</summary>
        public void MarkActivated()
        {
            IsActivated = true;
            _pulse = 1f;
            Paint();
            if (Application.isPlaying && Time.timeSinceLevelLoad > 1f)
            {
                GameAudio.Play2D(Sfx.Checkpoint, 0.8f);
                GSFX.Glow(transform.position + Vector3.up * 0.3f, new Color(0.35f, 1f, 0.55f), 36, 1.2f, 3.5f, 0.16f);
            }
        }

        private float _pulse;

        // Activation glow: the pad and beacon flare up, then settle to the "active" look.
        private void LateUpdate()
        {
            if (_pulse <= 0f) return;
            _pulse = Mathf.Max(0f, _pulse - Time.deltaTime / 1.2f);
            Color c = new Color(0.3f, 1f, 0.5f);
            GSTint.Set(_pad, c, 0.5f + 4f * _pulse);
            GSTint.Set(_light, c, 1.5f + 6f * _pulse);
        }

        private void Paint()
        {
            Color c = IsActivated ? new Color(0.3f, 1f, 0.5f) : new Color(0.55f, 0.6f, 0.65f);
            GSTint.Set(_pad, c, IsActivated ? 0.5f : 0f);
            GSTint.Set(_light, c, IsActivated ? 1.5f : 0.1f);
        }

        private void OnDrawGizmos()
        {
            GSVolume.DrawBox(transform, new Vector3(0f, triggerSize.y * 0.5f, 0f), triggerSize, new Color(0.3f, 1f, 0.5f));
            Gizmos.color = Color.green;
            Gizmos.DrawRay(transform.position + Vector3.up, transform.forward * 1.5f);
        }
    }
}
