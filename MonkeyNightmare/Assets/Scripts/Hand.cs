using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Hands;

namespace Mines
{
    // Input, tracking and contact state for one hand. XR poses are in tracking space
    // until Rig maps them to the player's world-space shoulder and floor position.
    public sealed class Hand
    {
        public readonly Transform palm;
        public Vector3 velocity;
        public bool tracked, grip, gripDown, gripUp, trigger, triggerDown, primaryDown, secondaryDown, busy;

        readonly bool left;
        InputDevice controller;
        static readonly InputFeatureUsage<Quaternion> Aim = new InputFeatureUsage<Quaternion>("PointerRotation");
        bool pressedPrimary, pressedSecondary, pinch, gesture;
        internal bool optical, fresh;
        internal Pose sample;
        internal Vector3 offset, lastOffset;
        internal Quaternion rotation = Quaternion.identity;
        internal Collider support;
        internal Vector3 anchor, normal;

        internal Hand(Transform root, bool isLeft)
        {
            left = isLeft;
            palm = Art.Group(root, left ? "Left grip" : "Right grip", Vector3.zero);
        }

        public void Buzz(float strength, float seconds)
        {
            if (!optical && controller.isValid && controller.TryGetHapticCapabilities(out HapticCapabilities caps)
                && caps.supportsImpulse)
                controller.SendHapticImpulse(0, Mathf.Clamp01(strength), Mathf.Max(.008f, seconds));
        }

        internal void Buttons(bool valid, bool squeeze = false, bool click = false, bool primary = false, bool secondary = false)
        {
            fresh = valid && !tracked;
            tracked = valid;
            gripDown = squeeze && !grip;
            // Occluding a tracked hand should never count as intentionally dropping equipment.
            gripUp = valid && grip && !squeeze;
            if (valid) grip = squeeze;
            triggerDown = click && !trigger;
            trigger = click;
            primaryDown = primary && !pressedPrimary;
            secondaryDown = secondary && !pressedSecondary;
            pressedPrimary = primary;
            pressedSecondary = secondary;
            if (!valid) support = null;
        }

        internal void Read(XRHandSubsystem skeleton)
        {
            optical = false;
            controller = InputDevices.GetDeviceAtXRNode(left ? XRNode.LeftHand : XRNode.RightHand);
            if (controller.isValid && (controller.characteristics & InputDeviceCharacteristics.HandTracking) == 0
                && (!controller.TryGetFeatureValue(CommonUsages.isTracked, out bool valid) || valid)
                && controller.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 p)
                && controller.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion r))
            {
                controller.TryGetFeatureValue(CommonUsages.grip, out float squeeze);
                controller.TryGetFeatureValue(CommonUsages.gripButton, out bool squeezed);
                controller.TryGetFeatureValue(CommonUsages.trigger, out float click);
                controller.TryGetFeatureValue(CommonUsages.triggerButton, out bool clicked);
                controller.TryGetFeatureValue(CommonUsages.primaryButton, out bool primary);
                controller.TryGetFeatureValue(CommonUsages.secondaryButton, out bool secondary);
                if (controller.TryGetFeatureValue(Aim, out Quaternion aim) && Quaternion.Dot(aim, aim) > .9f)
                    r = aim;
                sample = new Pose(p, r);
                pinch = gesture = false;
                Buttons(true, squeezed || squeeze > (grip ? .41f : .62f), clicked || click > (trigger ? .45f : .68f),
                        primary, secondary);
                return;
            }

            if (skeleton != null && skeleton.running && ReadPalm(left ? skeleton.leftHand : skeleton.rightHand)) return;
            Buttons(false);
        }

        bool ReadPalm(XRHand hand)
        {
            if (!hand.isTracked || !hand.GetJoint(XRHandJointID.Palm).TryGetPose(out Pose pose)
                || !hand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out Pose thumb)
                || !hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out Pose index)
                || !hand.GetJoint(XRHandJointID.MiddleTip).TryGetPose(out Pose middle)) return false;

            optical = true;
            // Derive the dorsal normal from knuckles so the two wrists share one convention.
            if (hand.GetJoint(XRHandJointID.IndexProximal).TryGetPose(out Pose a)
                && hand.GetJoint(XRHandJointID.LittleProximal).TryGetPose(out Pose b))
            {
                Vector3 forward = (a.position + b.position) * .5f - hand.rootPose.position;
                Vector3 right = (left ? 1f : -1f) * (a.position - b.position);
                Vector3 dorsal = Vector3.Cross(forward, right);
                if (dorsal.sqrMagnitude > .000001f)
                    pose.rotation = Quaternion.LookRotation(forward, dorsal);
            }
            sample = pose;
            bool select = Vector3.Distance(thumb.position, index.position) < (pinch ? .043f : .026f);
            bool hold = Vector3.Distance(thumb.position, middle.position) < (grip ? .044f : .027f);
            // Latch on closing the pinch, so rotating the wrist cannot generate a second action.
            if (!pinch && select) gesture = (pose.rotation * Vector3.up).y < -.53f;
            pinch = select;
            Buttons(true, hold, select && !gesture, select && gesture);
            return true;
        }
    }
}
