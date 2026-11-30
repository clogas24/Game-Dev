using System;
using StarterAssets;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GrowthSpurt
{
    public enum RespawnReason
    {
        Fell,          // kill zone / fell out of the world
        Restart,       // player pressed Restart (R)
        AlarmTimeout,  // finale timer ran out
    }

    /// <summary>
    /// Owns the run: current checkpoint, respawning (reset the checkpoint's section, then teleport the player at the
    /// checkpoint's size and facing), the run timer, and finishing the level. One per level scene.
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

        public Checkpoint Current { get; private set; }
        public bool IsComplete { get; private set; }
        /// <summary>Seconds since the run started (stops at the exit).</summary>
        public float RunTime { get; private set; }
        public SizeShifter Player => player;

        public event Action<Checkpoint> OnCheckpoint;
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
            if (player != null && player.transform.position.y < killBelowY) KillPlayer();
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

        /// <summary>Restart key: back to the checkpoint, or replay the level from the ESCAPED screen.</summary>
        public void RequestRestart()
        {
            if (IsComplete) ReloadLevel();
            else Respawn(RespawnReason.Restart);
        }

        public void Respawn(RespawnReason reason)
        {
            if (IsComplete || player == null || Current == null) return;
            if (Time.time < _lastRespawn + respawnCooldown) return;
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

            // 3) Snap the camera instead of swooping across the level.
            if (followCamera != null)
                followCamera.OnTargetObjectWarped(followCamera.Follow, player.transform.position - before);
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

        public void ReloadLevel()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
            else SceneManager.LoadScene(scene.name);
        }
    }
}
