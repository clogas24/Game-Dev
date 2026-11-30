using UnityEngine;
using UnityEngine.InputSystem;

namespace GrowthSpurt
{
    /// <summary>
    /// Receives the "Restart" action (R / gamepad Select) from PlayerInput (Send Messages): respawn at the last
    /// checkpoint with that section reset, so a stuck puzzle is never a soft-lock. On the ESCAPED screen it replays the level.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerLevelInput : MonoBehaviour
    {
        public void OnRestart(InputValue value)
        {
            if (value.isPressed) LevelManager.Instance?.RequestRestart();
        }
    }
}
