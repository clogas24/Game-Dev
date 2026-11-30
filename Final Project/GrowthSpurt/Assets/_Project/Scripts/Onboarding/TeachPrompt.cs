using System.Collections.Generic;
using StarterAssets;
using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// Contextual prompt at a teach moment ("Press [Q] to SHRINK"). When the player first enters the volume the
    /// prompt appears on screen and STAYS until the player actually performs <see cref="action"/> (optionally at a
    /// given size), then fades. Once done it never comes back this run. Story Mode only (never in Time Trial).
    /// One prompt is on screen at a time. If the player reaches the next teach moment before doing the current
    /// prompt's action, the new prompt takes over; the old one waits in the queue, still listening for its action,
    /// and comes back once the screen is free if the player hasn't done it by then.
    /// Local space: the volume is centred on (0, size.y/2, 0).
    /// </summary>
    public class TeachPrompt : MonoBehaviour
    {
        public static readonly List<TeachPrompt> All = new List<TeachPrompt>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => All.Clear();

        public enum State { Waiting, Queued, Showing, Done }

        [Tooltip("The action that dismisses the prompt.")]
        public GameAction action = GameAction.Jump;
        [Tooltip("Only count the action at this size (e.g. jump as BIG on cracked floors).")]
        public bool requireSize;
        public PlayerSize requiredSize = PlayerSize.Big;
        [Tooltip("{move} {look} {jump} {sprint} {grow} {shrink} {restart} {pause} become key names for the current device.")]
        [TextArea(1, 3)] public string text = "Press {jump} to JUMP";
        public Vector3 size = new Vector3(8f, 6f, 4f);
        [Tooltip("Stay on screen at least this long, even if the action happens right away.")]
        [Min(0f)] public float minShowTime = 1f;

        public State Current { get; private set; }

        private SizeShifter _player;
        private StarterAssetsInputs _inputs;
        private bool _performed, _wasShown;
        private float _shownAt, _held;

        private float ShownFor => Time.unscaledTime - _shownAt;
        private bool Listening => Current == State.Showing || (Current == State.Queued && _wasShown);

        private void OnEnable() => All.Add(this);

        private void OnDisable()
        {
            All.Remove(this);
            Unsubscribe();
        }

        private void Subscribe(SizeShifter p)
        {
            if (p == _player) return;
            Unsubscribe();
            _player = p;
            if (_player == null) return;
            _inputs = _player.GetComponent<StarterAssetsInputs>();
            _player.OnSizeChanged += HandleSizeChanged;
        }

        private void Unsubscribe()
        {
            if (_player != null) _player.OnSizeChanged -= HandleSizeChanged;
            _player = null;
            _inputs = null;
        }

        private void HandleSizeChanged(PlayerSize from, PlayerSize to)
        {
            if (!Listening) return;
            if ((action == GameAction.Grow && to > from) || (action == GameAction.Shrink && to < from))
                if (!requireSize || to == requiredSize) _performed = true;
        }

        private void Update()
        {
            if (Current == State.Done) return;
            var flow = LevelFlow.Instance;
            if (GameSession.IsTimeTrial || flow == null || flow.Prompt == null)
                return;
            Subscribe(SizeShifter.Active);
            if (_player == null) return;

            switch (Current)
            {
                case State.Waiting:
                    if (GSVolume.Contains(transform, new Vector3(0f, size.y * 0.5f, 0f), size, GSVolume.PlayerCenter(_player)))
                        Current = State.Queued;
                    break;

                case State.Queued:
                    if (_wasShown)
                    {
                        // Pushed aside by a newer prompt: the action still counts while waiting.
                        if (!LevelFlow.BlocksGameplayInput) DetectAction();
                        if (_performed) { Current = State.Done; break; }
                    }
                    if (LevelFlow.BlocksGameplayInput) break;
                    var owner = flow.Prompt.Owner as TeachPrompt;
                    bool free = !flow.Prompt.IsVisible;
                    // A new teach moment takes over from an older prompt that has had its minimum time on screen.
                    bool takeOver = !_wasShown && owner != null && owner != this && owner.Current == State.Showing && owner.ShownFor >= owner.minShowTime;
                    if (free || takeOver)
                    {
                        if (takeOver) owner.Park();
                        flow.Prompt.Show(text, this);
                        Current = State.Showing;
                        _shownAt = Time.unscaledTime;
                        if (!_wasShown) { _performed = false; _held = 0f; }
                        _wasShown = true;
                    }
                    break;

                case State.Showing:
                    if (!LevelFlow.BlocksGameplayInput) DetectAction();
                    if (_performed && Time.unscaledTime - _shownAt >= minShowTime)
                    {
                        flow.Prompt.Hide(this);
                        Current = State.Done;
                    }
                    break;
            }
        }

        private bool SizeOk => !requireSize || _player.CurrentSize == requiredSize;

        private void DetectAction()
        {
            if (_inputs == null || _performed) return;
            bool doing = false;
            switch (action)
            {
                case GameAction.Move: doing = _inputs.move.sqrMagnitude > 0.25f; break;
                case GameAction.Look: doing = _inputs.look.sqrMagnitude > 0.0001f; break;
                case GameAction.Sprint: doing = _inputs.sprint && _inputs.move.sqrMagnitude > 0.25f; break;
                case GameAction.Jump:
                    // a jump press, or actually leaving the ground upwards
                    if (SizeOk && (_inputs.jump || (!_player.IsGrounded && _player.Motor.VerticalVelocity > 0.5f))) _performed = true;
                    return;
                default: return; // Grow / Shrink come from OnSizeChanged
            }
            _held = doing && SizeOk ? _held + Time.deltaTime : 0f;
            if (_held >= 0.2f) _performed = true;
        }

        private void Park() => Current = State.Queued;

        /// <summary>Test / debug: mark as done without showing.</summary>
        public void ForceDone()
        {
            if (Current == State.Showing) LevelFlow.Instance?.Prompt?.Hide(this);
            Current = State.Done;
        }

        private void OnDrawGizmos() => GSVolume.DrawBox(transform, new Vector3(0f, size.y * 0.5f, 0f), size, new Color(1f, 0.85f, 0.3f));
    }
}
