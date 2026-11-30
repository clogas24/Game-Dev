using UnityEngine;
using UnityEngine.InputSystem;

namespace GrowthSpurt
{
    /// <summary>
    /// Receives the level actions from PlayerInput (Send Messages):
    /// "Restart" (R / gamepad Select): respawn at the last checkpoint with that section reset, so a stuck puzzle is
    /// never a soft-lock. "Pause" (Esc / gamepad Start): open or close the pause menu.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerLevelInput : MonoBehaviour
    {
        public void OnRestart(InputValue value)
        {
            if (!value.isPressed || LevelFlow.BlocksGameplayInput) return;
            LevelManager.Instance?.RequestRestart();
        }

        public void OnPause(InputValue value)
        {
            if (value.isPressed) LevelFlow.Instance?.OnPausePressed();
        }
    }
}
