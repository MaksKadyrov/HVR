using System.Collections.Generic;
using UnityEngine;

namespace HVR.VRL.Gameplay
{
    public class BreakableObject : MonoBehaviour
    {
        [SerializeField] private float _minImpactVelocity = 1.5f;
        [SerializeField] private float _sweepPadding = 0.02f;

        private BreakablePart[] _parts;
        private Dictionary<BreakablePart, List<BreakablePart>> _adjacency;
        private int _breakableJointCount;
        private bool _hasBroken;

        private BreakablePart _activePart;
        private readonly List<HeldPart> _heldGroup = new();
        private bool _hasPrevSample;
        private bool _rebuildPending;

        private struct HeldPart
        {
            public BreakablePart Part;
            public Vector3 LocalOffset;
            public Quaternion LocalRotation;
            public Vector3 PrevPosition;
            public Quaternion PrevRotation;
        }

        private void Awake()
        {
            _parts = GetComponentsInChildren<BreakablePart>();
            _adjacency = new Dictionary<BreakablePart, List<BreakablePart>>(_parts.Length);
            foreach (var part in _parts)
            {
                part.GetComponent<Rigidbody>().collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                _adjacency[part] = new List<BreakablePart>();
            }

            foreach (var part in _parts)
            {
                foreach (var j in part.GetComponents<Joint>())
                {
                    if (j.connectedBody == null) continue;
                    var other = j.connectedBody.GetComponent<BreakablePart>();
                    if (other == null || other.Root != this) continue;
                    AddEdge(part, other);
                    if (!float.IsInfinity(j.breakForce))
                    {
                        _breakableJointCount++;
                    }
                }
            }
        }

        private void AddEdge(BreakablePart a, BreakablePart b)
        {
            var listA = _adjacency[a];
            if (!listA.Contains(b))
            {
                listA.Add(b);
            }
            var listB = _adjacency[b];
            if (!listB.Contains(a))
            {
                listB.Add(a);
            }
        }

        private void RefreshAdjacency()
        {
            foreach (var list in _adjacency.Values)
            {
                list.Clear();
            }
            foreach (var p in _parts)
            {
                foreach (var j in p.GetComponents<Joint>())
                {
                    if (j.connectedBody == null) continue;
                    var other = j.connectedBody.GetComponent<BreakablePart>();
                    if (other == null || other.Root != this) continue;
                    AddEdge(p, other);
                }
            }
        }

        private void OnEnable()
        {
            foreach (var part in _parts)
            {
                part.Grabbed += OnGrabbed;
                part.Released += OnReleased;
                part.JointSevered += OnJointSevered;
            }
        }

        private void OnDisable()
        {
            foreach (var part in _parts)
            {
                part.Grabbed -= OnGrabbed;
                part.Released -= OnReleased;
                part.JointSevered -= OnJointSevered;
            }
        }

        private void OnGrabbed(BreakablePart part)
        {
            if (_activePart != null && _activePart != part)
            {
                ReleaseAll(includeActive: true);
            }
            _activePart = part;
            BuildHeldGroup();
            FreezeFollowersKinematic();
        }

        private void OnReleased(BreakablePart part)
        {
            if (part != _activePart) return;
            ReleaseAll(includeActive: true);
            _activePart = null;
            _rebuildPending = false;
        }

        private void OnJointSevered(BreakablePart part)
        {
            _breakableJointCount = Mathf.Max(0, _breakableJointCount - 1);
            RefreshAdjacency();
            if (_hasBroken || _breakableJointCount > 0) return;
            _hasBroken = true;
            Debug.Log("Victory");
        }

        private void FixedUpdate()
        {
            if (_rebuildPending)
            {
                _rebuildPending = false;
                if (_activePart != null)
                {
                    BuildHeldGroup();
                    FreezeFollowersKinematic();
                }
            }

            if (_activePart == null || _heldGroup.Count == 0) return;

            SyncFollowerTransforms();

            if (DetectImpact())
            {
                ReleaseAll(includeActive: false);
                _rebuildPending = true;
                return;
            }

            StorePrevSample();
        }

        private void BuildHeldGroup()
        {
            _heldGroup.Clear();
            _hasPrevSample = false;

            var visited = new HashSet<BreakablePart> { _activePart };
            var queue = new Queue<BreakablePart>();
            queue.Enqueue(_activePart);
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                foreach (var neighbor in _adjacency[current])
                {
                    if (visited.Add(neighbor))
                    {
                        queue.Enqueue(neighbor);
                    }
                }
            }

            var activeT = _activePart.transform;
            foreach (var p in visited)
            {
                _heldGroup.Add(new HeldPart
                {
                    Part = p,
                    LocalOffset = activeT.InverseTransformPoint(p.transform.position),
                    LocalRotation = Quaternion.Inverse(activeT.rotation) * p.transform.rotation,
                    PrevPosition = p.transform.position,
                    PrevRotation = p.transform.rotation,
                });
            }
        }

        private void FreezeFollowersKinematic()
        {
            foreach (var hp in _heldGroup)
            {
                if (hp.Part == _activePart) continue;
                hp.Part.Body.linearVelocity = Vector3.zero;
                hp.Part.Body.angularVelocity = Vector3.zero;
                hp.Part.Body.isKinematic = true;
            }
        }

        private void SyncFollowerTransforms()
        {
            var activeT = _activePart.transform;
            foreach (var hp in _heldGroup)
            {
                if (hp.Part == null || hp.Part == _activePart) continue;
                hp.Part.Body.position = activeT.TransformPoint(hp.LocalOffset);
                hp.Part.Body.rotation = activeT.rotation * hp.LocalRotation;
            }
        }

        private bool DetectImpact()
        {
            if (!_hasPrevSample) return false;
            var dt = Time.fixedDeltaTime;
            foreach (var hp in _heldGroup)
            {
                if (hp.Part == null) continue;
                var displacement = hp.Part.transform.position - hp.PrevPosition;
                var distance = displacement.magnitude;
                if (distance / dt < _minImpactVelocity) continue;
                var dir = displacement / distance;
                if (!hp.Part.Body.SweepTest(dir, out var hit, distance + _sweepPadding, QueryTriggerInteraction.Ignore)) continue;
                var otherPart = hit.collider.GetComponentInParent<BreakablePart>();
                if (otherPart != null && otherPart.Root == this) continue;
                return true;
            }
            return false;
        }

        private void StorePrevSample()
        {
            for (var i = 0; i < _heldGroup.Count; i++)
            {
                var hp = _heldGroup[i];
                if (hp.Part == null) continue;
                hp.PrevPosition = hp.Part.transform.position;
                hp.PrevRotation = hp.Part.transform.rotation;
                _heldGroup[i] = hp;
            }
            _hasPrevSample = true;
        }

        private void ReleaseAll(bool includeActive)
        {
            var dt = Mathf.Max(Time.fixedDeltaTime, 1e-5f);
            foreach (var hp in _heldGroup)
            {
                if (hp.Part == null) continue;
                if (!includeActive && hp.Part == _activePart) continue;
                var (linear, angular) = ComputeVelocity(in hp, dt);
                hp.Part.Body.isKinematic = false;
                hp.Part.Body.linearVelocity = linear;
                hp.Part.Body.angularVelocity = angular;
            }
            _heldGroup.Clear();
        }

        private (Vector3 linear, Vector3 angular) ComputeVelocity(in HeldPart hp, float dt)
        {
            if (!_hasPrevSample) return (Vector3.zero, Vector3.zero);
            var lin = (hp.Part.transform.position - hp.PrevPosition) / dt;
            var deltaRot = hp.Part.transform.rotation * Quaternion.Inverse(hp.PrevRotation);
            deltaRot.ToAngleAxis(out var angle, out var axis);
            if (angle > 180f)
            {
                angle -= 360f;
            }
            if (float.IsNaN(angle) || float.IsInfinity(angle) || axis.sqrMagnitude < 1e-8f) return (lin, Vector3.zero);
            var ang = axis.normalized * (angle * Mathf.Deg2Rad / dt);
            return (lin, ang);
        }
    }
}
