using System.Collections.Generic;
using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// One short hint for one beat of a twist section, shown once per run after the player fails that beat
    /// <see cref="failuresNeeded"/> times in the CURRENT run (Story Mode only, never in Time Trial).
    ///
    /// What counts as a failure of this beat:
    ///  - a death (fall / alarm) or Restart from Checkpoint in this hint's section while the player is inside
    ///    <see cref="area"/> (an empty area = anywhere in the section);
    ///  - landing on <see cref="intactSlab"/> without breaking it (e.g. the reinforced floor without a slam);
    ///  - <see cref="timedPlate"/> running out before the player got through <see cref="timedDoor"/>;
    ///  - landing on the raised end of <see cref="seesaw"/> without launching the crate.
    /// The beat-specific failures are also reported to RunTracker (in memory only).
    /// </summary>
    public class AdaptiveHint : MonoBehaviour
    {
        public static readonly List<AdaptiveHint> All = new List<AdaptiveHint>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => All.Clear();

        [Tooltip("Defaults to the LevelSection this object is under.")]
        public LevelSection section;
        [Min(1)] public int failuresNeeded = 2;
        [Tooltip("{grow} {shrink} {jump} {sprint} ... become key names for the current device.")]
        [TextArea(1, 3)] public string hint = "Grow while you're in the air";
        [Min(1f)] public float showSeconds = 10f;

        [Header("Deaths / restarts count inside this box (local; zero size = whole section)")]
        public Vector3 areaCenter;
        public Vector3 area;

        [Header("Beat failures (optional)")]
        public BreakableSlab intactSlab;
        public PressurePlate timedPlate;
        public Door timedDoor;
        public Seesaw seesaw;

        public int Failures { get; private set; }
        public bool Shown { get; private set; }

        private LevelManager _level;
        private SizeShifter _player;
        private int _landingCheckFrames;
        private Vector3 _landingPos;

        private void Awake()
        {
            if (section == null) section = GetComponentInParent<LevelSection>();
        }

        private void OnEnable()
        {
            All.Add(this);
            if (timedPlate != null) timedPlate.Changed += HandlePlateChanged;
        }

        private void OnDisable()
        {
            All.Remove(this);
            if (timedPlate != null) timedPlate.Changed -= HandlePlateChanged;
            if (_level != null) _level.OnRespawnStarting -= HandleRespawnStarting;
            if (_player != null) _player.OnLanded -= HandleLanded;
            _level = null;
            _player = null;
        }

        private bool InMySection =>
            _level != null && _level.Current != null && section != null && _level.Current.section == section && !_level.IsComplete;

        private void Update()
        {
            if (_level == null && LevelManager.Instance != null)
            {
                _level = LevelManager.Instance;
                _level.OnRespawnStarting += HandleRespawnStarting;
            }
            var p = SizeShifter.Active;
            if (p != _player)
            {
                if (_player != null) _player.OnLanded -= HandleLanded;
                _player = p;
                if (_player != null) _player.OnLanded += HandleLanded;
            }

            // Landing results are checked a frame later, after the floor / seesaw has reacted to the same landing.
            if (_landingCheckFrames > 0 && --_landingCheckFrames == 0) EvaluateLanding();
        }

        private void HandleRespawnStarting(RespawnReason reason)
        {
            if (!InMySection || _player == null) return;
            if (area != Vector3.zero && !GSVolume.Contains(transform, areaCenter, area, GSVolume.PlayerCenter(_player))) return;
            AddFailure(false);
        }

        private void HandleLanded(PlayerSize size, float impact)
        {
            if (!InMySection || (intactSlab == null && seesaw == null)) return;
            _landingPos = _player.transform.position;
            _landingCheckFrames = 2;
        }

        private void EvaluateLanding()
        {
            if (!InMySection) return;
            if (intactSlab != null && !intactSlab.IsBroken)
            {
                Vector3 l = GSVolume.ToLocal(intactSlab.transform, _landingPos);
                if (Mathf.Abs(l.x) <= intactSlab.size.x * 0.5f && Mathf.Abs(l.z) <= intactSlab.size.y * 0.5f && l.y > -0.3f && l.y < 1.2f)
                    AddFailure(true);
            }
            if (seesaw != null && !seesaw.HasLaunched)
            {
                // raised end A is local -X of the seesaw
                Vector3 l = GSVolume.ToLocal(seesaw.transform, _landingPos);
                if (l.x < -0.3f && l.x > -seesaw.plankLength * 0.5f - 0.6f && Mathf.Abs(l.z) < seesaw.plankWidth * 0.5f + 0.6f && l.y > -0.2f && l.y < 2f)
                    AddFailure(true);
            }
        }

        private void HandlePlateChanged(PressurePlate plate, bool active)
        {
            if (active || !InMySection || _player == null || _level.IsRespawning) return;
            // Timed plate ran out: did the player get through the door in time?
            if (timedDoor != null && GSVolume.ToLocal(timedDoor.transform, _player.transform.position).z > 0f) return;
            AddFailure(true);
        }

        private void AddFailure(bool reportToTracker)
        {
            Failures++;
            if (reportToTracker) RunTracker.Instance?.RecordFail(section.index);
            if (Shown || GameSession.IsTimeTrial || Failures < failuresNeeded) return;
            var flow = LevelFlow.Instance;
            if (flow == null || flow.Hint == null) return;
            Shown = true;
            flow.Hint.Show("<size=70%><color=#9FE8FF>HINT</color></size>\n" + hint, this, showSeconds);
        }

        private void OnDrawGizmosSelected()
        {
            if (area != Vector3.zero) GSVolume.DrawBox(transform, areaCenter, area, new Color(0.4f, 0.8f, 1f));
        }
    }
}
