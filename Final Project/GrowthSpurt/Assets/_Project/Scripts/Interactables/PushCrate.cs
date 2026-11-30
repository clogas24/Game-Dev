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

        private void Awake()
        {
            Body = GetComponent<Rigidbody>();
            _startPosition = transform.position;
            _startRotation = transform.rotation;
            _startKinematic = Body.isKinematic;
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
