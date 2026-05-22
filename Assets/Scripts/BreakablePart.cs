using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace HVR.VRL.Gameplay
{
    [RequireComponent(typeof(XRGrabInteractable))]
    [RequireComponent(typeof(Rigidbody))]
    public class BreakablePart : MonoBehaviour
    {
        [SerializeField] private float _minImpactVelocity = 1.5f;

        public BreakableObject Root => _root;

        public event Action<BreakablePart> JointSevered;
        public event Action Grabbed;
        public event Action Released;
        public event Action EnvironmentHit;

        private XRGrabInteractable _grabInteractable;
        private BreakableObject _root;

        private void Awake()
        {
            _grabInteractable = GetComponent<XRGrabInteractable>();
            _root = GetComponentInParent<BreakableObject>();
        }

        private void OnEnable()
        {
            _grabInteractable.selectEntered.AddListener(OnSelectEntered);
            _grabInteractable.selectExited.AddListener(OnSelectExited);
        }

        private void OnDisable()
        {
            _grabInteractable.selectEntered.RemoveListener(OnSelectEntered);
            _grabInteractable.selectExited.RemoveListener(OnSelectExited);
        }

        private void OnSelectEntered(SelectEnterEventArgs args)
        {
            Grabbed?.Invoke();
        }

        private void OnSelectExited(SelectExitEventArgs args)
        {
            Released?.Invoke();
        }

        private void OnJointBreak(float breakForce)
        {
            JointSevered?.Invoke(this);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision.relativeVelocity.magnitude < _minImpactVelocity) return;

            var otherPart = collision.collider.GetComponentInParent<BreakablePart>();
            if (otherPart != null && otherPart.Root == _root) return;

            EnvironmentHit?.Invoke();
        }
    }
}
