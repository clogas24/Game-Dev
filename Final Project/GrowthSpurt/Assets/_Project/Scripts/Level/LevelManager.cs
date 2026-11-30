using System;
using System.Collections;
using StarterAssets;
using Unity.Cinemachine;
using UnityEngine;

namespace GrowthSpurt
{
    public enum RespawnReason
    {
        Fell,          // kill zone / fell out of the world
        Restart,       // player pressed Restart (R)
        AlarmTimeout,  // finale timer ran out
    }

    /// <summary>
    /// Owns the run: current checkpoint, respawning (fade out, reset the checkpoint's section, teleport the player
    /// at the checkpoint's size and facing with the camera pointing the same way, fade in), the run timer, and
    /// finishing the level. One per level scene.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class LevelManager : MonoBehaviour
    {
        public static LevelManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [SerializeField] private SizeShifter player;
        [SerializeField] private Checkpoint firstCheckpoint;
        [SerializeField] private CinemachineCamera followCamera;
        [SerializeField] private SizeCameraZoom cameraZoom;
        [Tooltip("Safety net: falling below this height counts as a fall.")]
        [SerializeField] private float killBelowY = -80f;
        [Tooltip("Ignore a second respawn request this soon after one (s).")]
        [SerializeField] private float respawnCooldown = 0.3f;
        [Tooltip("Seconds the screen takes to go black before the teleport (the HUD fades back in after it).")]
        [SerializeField, Min(0f)] private float respawnFadeOut = 0.25f;
        [Tooltip("Camera pitch after a respawn (degrees, positive looks down a little).")]
        [SerializeField] private float respawnCameraPitch = 10f;

        public Checkpoint Current { get; private set; }
        public bool IsComplete { get; private set; }
        /// <summary>Seconds since the run started (stops at the exit).</summary>
        public float RunTime { get; private set; }
        public SizeShifter Player => player;
        /// <summary>From a respawn request until the teleport is done (the screen is fading out).</summary>
        public bool IsRespawning { get; private set; }
        public float RespawnFadeOut => respawnFadeOut;

        public event Action<Checkpoint> OnCheckpoint;
        /// <summary>A respawn was requested; the screen fades out for <see cref="RespawnFadeOut"/> seconds.</summary>
        public event Action<RespawnReason> OnRespawnStarting;
        /// <summary>The player has been teleported back (fade back in now).</summary>
        public event Action<RespawnReason, Checkpoint> OnRespawn;
        public event Action<float> OnComplete;

        private float _lastRespawn = -10f;

        private void Awake()
        {
            Instance = this;
            if (player == null) player = FindAnyObjectByType<SizeShifter>();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            if (firstCheckpoint != null) ActivateCheckpoint(firstCheckpoint);
        }

        private void Update()
        {
            if (!IsComplete) RunTime += Time.deltaTime;
            if (player != null && !IsRespawning && player.transform.position.y < killBelowY) KillPlayer();
        }

        public void ActivateCheckpoint(Checkpoint cp)
        {
            if (cp == null || IsComplete) return;
            if (Current != null && cp.order <= Current.order) return;
            Current = cp;
            cp.MarkActivated();
            OnCheckpoint?.Invoke(cp);
        }

        public void KillPlayer() => Respawn(RespawnReason.Fell);

        /// <summary>Restart key: back to the checkpoint, or replay the level from the victory screen.</summary>
        public void RequestRestart()
        {
            if (IsComplete) ReloadLevel();
            else Respawn(RespawnReason.Restart);
        }

        /// <summary>Fade out, then put the player back at the current checkpoint with its section reset.</summary>
        public void Respawn(RespawnReason reason)
        {
            if (IsComplete || IsRespawning || player == null || Current == null) return;
            if (Time.time < _lastRespawn + respawnCooldown) return;
            _lastRespawn = Time.time;

            OnRespawnStarting?.Invoke(reason);
            if (respawnFadeOut <= 0f || !isActiveAndEnabled)
            {
                IsRespawning = true;
                DoRespawn(reason);
                IsRespawning = false;
                return;
            }
            StartCoroutine(RespawnRoutine(reason));
        }

        private IEnumerator RespawnRoutine(RespawnReason reason)
        {
            IsRespawning = true;
            // Freeze the player while the screen goes black.
            var inputs = player.GetComponent<StarterAssetsInputs>();
            if (inputs != null) { inputs.jump = false; inputs.sprint = false; }
            player.Motor.enabled = false;
            yield return new WaitForSeconds(respawnFadeOut);
            if (!IsComplete)
            {
                player.Motor.enabled = true;
                DoRespawn(reason);
            }
            IsRespawning = false;
        }

        private void DoRespawn(RespawnReason reason)
        {
            if (IsComplete || player == null || Current == null) return;
            _lastRespawn = Time.time;

            // 1) Put the section's puzzle back (crates, plates, doors, floors...).
            if (Current.section != null) Current.section.ResetSection();

            // 2) Teleport at the checkpoint's size and facing.
            var cc = player.Controller;
            Vector3 before = player.transform.position;
            cc.enabled = false;
            player.SetSizeImmediate(Current.spawnSize);
            player.transform.SetPositionAndRotation(Current.SpawnPosition, Current.SpawnRotation);
            cc.enabled = true;
            player.Motor.VerticalVelocity = 0f;
            player.NotifyTeleported();
            var inputs = player.GetComponent<StarterAssetsInputs>();
            if (inputs != null) inputs.jump = false;

            // 3) Point the camera along the checkpoint's facing and snap it there instead of swooping across the level.
            player.Motor.SetCameraYawPitch(Current.SpawnRotation.eulerAngles.y, respawnCameraPitch);
            var camTarget = player.Motor.CinemachineCameraTarget;
            if (camTarget != null)
                camTarget.transform.rotation = Quaternion.Euler(respawnCameraPitch + player.Motor.CameraAngleOverride,
                                                                Current.SpawnRotation.eulerAngles.y, 0f);
            if (followCamera != null)
            {
                followCamera.OnTargetObjectWarped(followCamera.Follow, player.transform.position - before);
                followCamera.PreviousStateIsValid = false;
            }
            if (cameraZoom != null) cameraZoom.Snap();

            OnRespawn?.Invoke(reason, Current);
        }

        public void CompleteLevel()
        {
            if (IsComplete) return;
            IsComplete = true;
            if (player != null)
            {
                // freeze the player where they are
                var inputs = player.GetComponent<StarterAssetsInputs>();
                if (inputs != null)
                {
                    inputs.move = Vector2.zero;
                    inputs.jump = false;
                    inputs.sprint = false;
                }
                player.Motor.enabled = false;
                var shiftInput = player.GetComponent<SizeShiftInput>();
                if (shiftInput != null) shiftInput.enabled = false;
            }
            OnComplete?.Invoke(RunTime);
        }

        /// <summary>Restart Level: reload the scene in the same mode (fresh run, no intro).</summary>
        public void ReloadLevel() => GameSession.RestartLevel();
    }
}
