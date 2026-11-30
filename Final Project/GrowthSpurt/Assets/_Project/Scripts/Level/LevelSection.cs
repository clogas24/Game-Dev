using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// One section of a level. Everything resettable under this object is put back when the player respawns at
    /// this section's checkpoint. RunTracker reports stats per section using <see cref="index"/> and <see cref="displayName"/>.
    /// </summary>
    public class LevelSection : MonoBehaviour
    {
        [Min(1)] public int index = 1;
        public string displayName = "Section";

        public void ResetSection()
        {
            foreach (var r in GetComponentsInChildren<IResettable>(true))
                r.ResetState();
        }
    }
}
