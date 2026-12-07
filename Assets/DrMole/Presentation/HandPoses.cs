using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using CommonUsages = UnityEngine.XR.CommonUsages;
using UnityEngine.XR;
using InputDevices = UnityEngine.XR.InputDevices;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace DrMole.Presentation
{
    // World-space hand joints (XR Hands) and left/right controller state (XR input), sampled once per frame.
    public static class HandPoses
    {
        static readonly List<XRHandSubsystem> Found = new List<XRHandSubsystem>();
        static readonly Vector3[] Tips = new Vector3[2];
        static XRHandSubsystem _subsystem;
        static int _frame = -1;
        static int _tipCount;

        static XRHandSubsystem Subsystem
        {
            get
            {
                if (_subsystem != null && _subsystem.running) return _subsystem;
                _subsystem = null;
                Found.Clear();
                SubsystemManager.GetSubsystems(Found);
                foreach (var candidate in Found)
                    if (candidate.running) { _subsystem = candidate; break; }
                return _subsystem;
            }
        }

        // Hand and controller poses are reported in tracking space, which is the camera's parent.
        static Transform Origin => Camera.main != null ? Camera.main.transform.parent : null;

        public static bool TryGetJoint(bool left, XRHandJointID id, out Pose world)
        {
            world = default;
            var subsystem = Subsystem;
            if (subsystem == null) return false;
            var hand = left ? subsystem.leftHand : subsystem.rightHand;
            if (!hand.isTracked || !hand.GetJoint(id).TryGetPose(out var pose)) return false;
            var origin = Origin;
            world = origin != null ? pose.GetTransformedBy(origin) : pose;
            return true;
        }

        // Palm center and the direction the palm faces, from joint positions only: providers differ in joint
        // axis conventions and not all report the Palm joint. With the left palm facing you, index is on your
        // left and little on your right, so index x little points out of the palm; the right hand is mirrored.
        public static bool TryGetPalm(bool left, out Vector3 position, out Vector3 normal)
        {
            position = normal = default;
            if (!TryGetJoint(left, XRHandJointID.Wrist, out var wrist)
                || !TryGetJoint(left, XRHandJointID.IndexProximal, out var index)
                || !TryGetJoint(left, XRHandJointID.LittleProximal, out var little)) return false;
            var toIndex = index.position - wrist.position;
            var toLittle = little.position - wrist.position;
            var cross = left ? Vector3.Cross(toIndex, toLittle) : Vector3.Cross(toLittle, toIndex);
            if (cross.sqrMagnitude < 1e-8f) return false;
            normal = cross.normalized;
            position = TryGetJoint(left, XRHandJointID.Palm, out var palm)
                ? palm.position
                : (wrist.position + index.position + little.position) / 3f;
            return true;
        }

        // Diagnostics for device tuning: which subsystem runs and whether each hand is tracked.
        public static string Describe()
        {
            var subsystem = Subsystem;
            if (subsystem == null) return "no running XRHandSubsystem";
            return $"subsystem={subsystem.subsystemDescriptor?.id} left={subsystem.leftHand.isTracked} right={subsystem.rightHand.isTracked}";
        }

        // Index fingertips of the tracked hands this frame.
        public static int Fingertips(out Vector3[] tips)
        {
            if (_frame != Time.frameCount)
            {
                _frame = Time.frameCount;
                _tipCount = 0;
                if (TryGetJoint(true, XRHandJointID.IndexTip, out var l)) Tips[_tipCount++] = l.position;
                if (TryGetJoint(false, XRHandJointID.IndexTip, out var r)) Tips[_tipCount++] = r.position;
            }
            tips = Tips;
            return _tipCount;
        }

        public static bool TryGetController(bool left, out Pose world)
        {
            world = default;
            var device = InputDevices.GetDeviceAtXRNode(left ? XRNode.LeftHand : XRNode.RightHand);
            if (!device.isValid
                || !device.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) || !tracked
                || !device.TryGetFeatureValue(CommonUsages.devicePosition, out var position)
                || !device.TryGetFeatureValue(CommonUsages.deviceRotation, out var rotation)) return false;
            var pose = new Pose(position, rotation);
            var origin = Origin;
            world = origin != null ? pose.GetTransformedBy(origin) : pose;
            return true;
        }

        static readonly List<XRBaseInteractor> Interactors = new List<XRBaseInteractor>();
        static float _nextInteractorScan = -1f;

        // True while any of that hand's interactors (near/far pinch, grab or poke) holds something.
        public static bool IsHolding(bool left)
        {
            if (Time.unscaledTime >= _nextInteractorScan)
            {
                _nextInteractorScan = Time.unscaledTime + 1f;
                Interactors.Clear();
                Interactors.AddRange(Object.FindObjectsByType<XRBaseInteractor>(FindObjectsSortMode.None));
            }
            var side = left ? InteractorHandedness.Left : InteractorHandedness.Right;
            foreach (var interactor in Interactors)
                if (interactor != null && interactor.isActiveAndEnabled && interactor.handedness == side && interactor.hasSelection)
                    return true;
            return false;
        }

        // The runtime's own system gesture (Meta aim extension) is in progress on that hand. Runtimes without
        // the extension report false; the hand menu's back-of-hand pose avoids their palm gesture anyway.
        public static bool SystemGesture(bool left)
        {
#if ENABLE_VR
            var hand = left ? MetaAimHand.left : MetaAimHand.right;
            if (hand == null || !hand.added) return false;
            return ((MetaAimFlags)(ulong)hand.aimFlags.ReadValue() & MetaAimFlags.SystemGesture) != 0;
#else
            return false;
#endif
        }

        static InputAction _leftMenu;
        static InputAction _rightMenu;

        static readonly List<UnityEngine.XR.InputDevice> EyeDevices = new List<UnityEngine.XR.InputDevice>();

        // Where the user is looking: eye gaze when the headset reports it (the eye-tracking feature must be on),
        // otherwise the head's forward ray. `eyes` says which one it is.
        public static bool TryGetGaze(out Ray gaze, out bool eyes)
        {
            eyes = false;
            gaze = default;
            var cam = Camera.main;
            if (cam == null) return false;
            EyeDevices.Clear();
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.EyeTracking, EyeDevices);
            foreach (var device in EyeDevices)
            {
                if (!device.isValid || !device.TryGetFeatureValue(CommonUsages.eyesData, out Eyes data)
                    || !data.TryGetFixationPoint(out var fixation)) continue;
                var origin = Origin;
                var world = origin != null ? origin.TransformPoint(fixation) : fixation;
                var direction = world - cam.transform.position;
                if (direction.sqrMagnitude < 1e-6f) continue;
                gaze = new Ray(cam.transform.position, direction.normalized);
                eyes = true;
                return true;
            }
            gaze = new Ray(cam.transform.position, cam.transform.forward);
            return true;
        }

        // Menu button through both XR input paths: runtimes differ in which one reports it.
        public static bool MenuButton(bool left)
        {
            var device = InputDevices.GetDeviceAtXRNode(left ? XRNode.LeftHand : XRNode.RightHand);
            if (device.isValid && device.TryGetFeatureValue(CommonUsages.menuButton, out bool pressed) && pressed) return true;
            var action = left ? _leftMenu ??= MenuAction("LeftHand", "<Keyboard>/m") : _rightMenu ??= MenuAction("RightHand", null);
            return action.IsPressed();
        }

        static InputAction MenuAction(string usage, string keyboard)
        {
            var action = new InputAction("DrMole Menu " + usage, InputActionType.Button);
            action.AddBinding($"<XRController>{{{usage}}}/menuButton");
            action.AddBinding($"<XRController>{{{usage}}}/menu");
            action.AddBinding($"<XRController>{{{usage}}}/start");
            if (keyboard != null) action.AddBinding(keyboard);
            action.Enable();
            return action;
        }
    }
}
