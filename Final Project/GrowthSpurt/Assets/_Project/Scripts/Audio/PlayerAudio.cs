using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// The player's sounds, pitched by size (Big deep, Small high), without touching ThirdPersonController:
    /// its FootstepAudioVolume is 0 and its footstep clip list is empty (set by the GS_Player builder), and this
    /// component receives the same OnFootstep / OnLand animation events and plays our clips through the mixer.
    /// Also: size whooshes, the refused-grow buzz, landing thuds by impact speed, and the respawn whoosh.
    /// </summary>
    [RequireComponent(typeof(SizeShifter))]
    public class PlayerAudio : MonoBehaviour
    {
        /// <summary>Set when Starter Assets is about to make a PlayClipAtPoint source (GameAudio routes it).</summary>
        public static bool StarterOneShotPending;

        [SerializeField] private float[] footstepPitch = { 1.55f, 1f, 0.62f };
        [SerializeField] private float[] footstepVolume = { 0.45f, 0.65f, 1f };
        [Tooltip("Ignore a second footstep event this soon after one (blend trees fire both feet of two clips).")]
        [SerializeField, Min(0f)] private float minStepInterval = 0.14f;

        private SizeShifter _shifter;
        private float _lastStep = -1f;
        private LevelManager _level;

        private void Awake() => _shifter = GetComponent<SizeShifter>();

        private void OnEnable()
        {
            _shifter.OnSizeChanged += HandleSizeChanged;
            _shifter.OnGrowBlocked += HandleGrowBlocked;
            _shifter.OnLanded += HandleLanded;
        }

        private void OnDisable()
        {
            _shifter.OnSizeChanged -= HandleSizeChanged;
            _shifter.OnGrowBlocked -= HandleGrowBlocked;
            _shifter.OnLanded -= HandleLanded;
            if (_level != null) _level.OnRespawnStarting -= HandleRespawnStarting;
            _level = null;
        }

        private void Update()
        {
            if (_level == null && LevelManager.Instance != null)
            {
                _level = LevelManager.Instance;
                _level.OnRespawnStarting += HandleRespawnStarting;
            }
        }

        private int SizeIndex => Mathf.Clamp((int)_shifter.CurrentSize, 0, 2);

        // Animation events (same names ThirdPersonController uses).
        private void OnFootstep(AnimationEvent e)
        {
            if (e.animatorClipInfo.weight <= 0.5f || !_shifter.IsGrounded) return;
            if (Time.time - _lastStep < minStepInterval) return;
            _lastStep = Time.time;
            int i = SizeIndex;
            GameAudio.Play(Sfx.Footstep, transform.position, footstepVolume[i], footstepPitch[i]);
        }

        private void OnLand(AnimationEvent e)
        {
            if (e.animatorClipInfo.weight > 0.5f) StarterOneShotPending = true; // the real landing sound comes from HandleLanded
        }

        private void HandleLanded(PlayerSize size, float impact)
        {
            int i = (int)size;
            if (_shifter.LastLandingWasSlam)
            {
                GameAudio.Play(Sfx.Slam, transform.position, 1f, 0.9f);
                GameAudio.Play(Sfx.LandHeavy, transform.position, 1f, 0.7f);
            }
            else if (size == PlayerSize.Big)
            {
                GameAudio.Play(Sfx.LandHeavy, transform.position, Mathf.Clamp01(0.5f + impact / 16f), 0.8f);
            }
            else
            {
                GameAudio.Play(Sfx.Land, transform.position, Mathf.Clamp01(0.35f + impact / 14f) * footstepVolume[i], footstepPitch[i]);
            }
        }

        private void HandleSizeChanged(PlayerSize from, PlayerSize to)
        {
            if (!enabled || Time.timeSinceLevelLoad < 0.2f) return;
            if (_level != null && _level.IsRespawning) return; // the respawn's instant size set is silent
            bool grow = to > from;
            float pitch = to == PlayerSize.Small ? 1.25f : to == PlayerSize.Big ? 0.8f : 1f;
            GameAudio.Play(grow ? Sfx.Grow : Sfx.Shrink, transform.position, 1f, pitch);
        }

        private void HandleGrowBlocked(PlayerSize _) => GameAudio.Play(Sfx.GrowBlocked, transform.position);

        private void HandleRespawnStarting(RespawnReason reason) => GameAudio.Play2D(Sfx.Respawn);
    }
}
