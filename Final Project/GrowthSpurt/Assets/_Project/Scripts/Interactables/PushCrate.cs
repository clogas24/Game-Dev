using System.Collections.Generic;
using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// A pushable crate. SizeShifter decides who can push it (push strength vs mass: light 10 kg = any size,
    /// heavy 60 kg = Big only); plates weigh it by mass. Remembers its start pose for checkpoint resets.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(BoxCollider))]
    public class PushCrate : MonoBehaviour, IResettable
    {
        public static readonly List<PushCrate> All = new List<PushCrate>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => All.Clear();

        public Rigidbody Body { get; private set; }
        public int Weight => GSWeight.FromMass(Body != null ? Body.mass : GetComponent<Rigidbody>().mass);

        private Vector3 _startPosition;
        private Quaternion _startRotation;
        private bool _startKinematic;
        private AudioSource _scrape;

        private void Awake()
        {
            Body = GetComponent<Rigidbody>();
            _startPosition = transform.position;
            _startRotation = transform.rotation;
            _startKinematic = Body.isKinematic;
        }

        private void Start()
        {
            var assets = GSAssets.Instance;
            if (assets != null) _scrape = GameAudio.CreateLoop(assets.crateScrape, transform, 0f, 18f);
        }

        // Scrape loop follows the sliding speed (heavier crate = lower pitch).
        private void Update()
        {
            if (_scrape == null) return;
            float speed = 0f;
            if (!Body.isKinematic)
            {
                Vector3 v = Body.linearVelocity;
                speed = new Vector2(v.x, v.z).magnitude;
            }
            float target = Mathf.Clamp01((speed - 0.15f) / 1.2f) * 0.6f;
            _scrape.volume = Mathf.MoveTowards(_scrape.volume, target, Time.deltaTime * 3f);
            _scrape.pitch = (Body.mass > 30f ? 0.75f : 1.1f) + speed * 0.05f;
            if (_scrape.volume > 0.01f && !_scrape.isPlaying) _scrape.Play();
            else if (_scrape.volume <= 0.01f && _scrape.isPlaying) _scrape.Pause();
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        public void ResetState()
        {
            if (!Body.isKinematic)
            {
                Body.linearVelocity = Vector3.zero;
                Body.angularVelocity = Vector3.zero;
            }
            Body.isKinematic = true;
            transform.SetPositionAndRotation(_startPosition, _startRotation);
            Body.position = _startPosition;
            Body.rotation = _startRotation;
            Body.isKinematic = _startKinematic;
        }
    }
}
