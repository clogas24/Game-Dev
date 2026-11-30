using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// Pit volume: the player respawns at the last checkpoint; a crate that falls in goes back to its start,
    /// so a crate can never be lost. Local space: origin at the centre of the volume.
    /// </summary>
    public class KillZone : MonoBehaviour
    {
        public Vector3 size = new Vector3(8f, 4f, 8f);

        private void Update()
        {
            var p = SizeShifter.Active;
            if (p != null && GSVolume.Contains(transform, Vector3.zero, size, p.transform.position))
                LevelManager.Instance?.KillPlayer();

            for (int i = PushCrate.All.Count - 1; i >= 0; i--)
            {
                var crate = PushCrate.All[i];
                if (crate != null && GSVolume.Contains(transform, Vector3.zero, size, crate.transform.position))
                    crate.ResetState();
            }
        }

        private void OnDrawGizmos() => GSVolume.DrawBox(transform, Vector3.zero, size, new Color(1f, 0.15f, 0.1f));
    }
}
