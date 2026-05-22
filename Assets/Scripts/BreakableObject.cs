using UnityEngine;

namespace HVR.VRL.Gameplay
{
    public class BreakableObject : MonoBehaviour
    {
        [SerializeField] private float _impactBreakWindow = 0.1f;

        private BreakablePart[] _parts;
        private JointEntry[] _joints;
        private int _breakableRemaining;
        private bool _hasBroken;
        private bool _held;
        private bool _isProtected;
        private float _exposedUntil;

        private struct JointEntry
        {
            public Joint Joint;
            public float NormalBreakForce;
            public float NormalBreakTorque;
        }

        private void Awake()
        {
            _parts = GetComponentsInChildren<BreakablePart>();
            var components = GetComponentsInChildren<Joint>();
            _joints = new JointEntry[components.Length];
            for (var i = 0; i < components.Length; i++)
            {
                var j = components[i];
                _joints[i] = new JointEntry
                {
                    Joint = j,
                    NormalBreakForce = j.breakForce,
                    NormalBreakTorque = j.breakTorque,
                };
                if (!float.IsInfinity(j.breakForce))
                {
                    _breakableRemaining++;
                }
            }
        }

        private void OnEnable()
        {
            foreach (var part in _parts)
            {
                part.JointSevered += OnJointSevered;
                part.Grabbed += OnGrabbed;
                part.Released += OnReleased;
                part.EnvironmentHit += OnEnvironmentHit;
            }
        }

        private void OnDisable()
        {
            foreach (var part in _parts)
            {
                part.JointSevered -= OnJointSevered;
                part.Grabbed -= OnGrabbed;
                part.Released -= OnReleased;
                part.EnvironmentHit -= OnEnvironmentHit;
            }
        }

        private void Update()
        {
            var shouldProtect = _held && Time.time >= _exposedUntil;
            if (shouldProtect == _isProtected) return;
            _isProtected = shouldProtect;
            ApplyThresholds(shouldProtect);
        }

        private void OnGrabbed()
        {
            _held = true;
            _exposedUntil = 0f;
        }

        private void OnReleased()
        {
            _held = false;
        }

        private void OnEnvironmentHit()
        {
            if (!_held) return;
            _exposedUntil = Time.time + _impactBreakWindow;
        }

        private void ApplyThresholds(bool protect)
        {
            foreach (var entry in _joints)
            {
                if (entry.Joint == null) continue;
                if (protect)
                {
                    entry.Joint.breakForce = Mathf.Infinity;
                    entry.Joint.breakTorque = Mathf.Infinity;
                }
                else
                {
                    entry.Joint.breakForce = entry.NormalBreakForce;
                    entry.Joint.breakTorque = entry.NormalBreakTorque;
                }
            }
        }

        private void OnJointSevered(BreakablePart part)
        {
            _breakableRemaining = Mathf.Max(0, _breakableRemaining - 1);
            if (_hasBroken) return;
            if (_breakableRemaining > 0) return;
            _hasBroken = true;
            Debug.Log("Victory");
        }
    }
}
