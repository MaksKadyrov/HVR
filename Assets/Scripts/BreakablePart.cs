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
        public BreakableObject Root { get; private set; }
        public Rigidbody Body { get; private set; }
        public XRGrabInteractable Grab { get; private set; }

        public event Action<BreakablePart> Grabbed;
        public event Action<BreakablePart> Released;
        public event Action<BreakablePart> JointSevered;

        private void Awake()
        {
            Grab = GetComponent<XRGrabInteractable>();
            Body = GetComponent<Rigidbody>();
            Root = GetComponentInParent<BreakableObject>();
        }

        private void OnEnable()
        {
            Grab.selectEntered.AddListener(OnSelectEntered);
            Grab.selectExited.AddListener(OnSelectExited);
        }

        private void OnDisable()
        {
            Grab.selectEntered.RemoveListener(OnSelectEntered);
            Grab.selectExited.RemoveListener(OnSelectExited);
        }

        private void OnSelectEntered(SelectEnterEventArgs args) => Grabbed?.Invoke(this);
        private void OnSelectExited(SelectExitEventArgs args) => Released?.Invoke(this);
        private void OnJointBreak(float breakForce) => JointSevered?.Invoke(this);
    }
}
