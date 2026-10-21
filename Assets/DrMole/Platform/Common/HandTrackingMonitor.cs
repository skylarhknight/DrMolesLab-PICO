using System;
using System.Collections.Generic;
using DrMole.Application;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace DrMole.Platform.Common
{
    // Reports hand-tracking availability and loss from the XR Hands subsystem, which both the
    // PICO loader and OpenXR (Quest) provide. Loss timestamps let release handlers cancel instead of commit.
    public sealed class HandTrackingMonitor : MonoBehaviour, ITrackingMonitor
    {
        const float DiscoveryTimeout = 5f;

        XRHandSubsystem _subsystem;
        double _lastLoss = double.NegativeInfinity;
        float _startTime;
        static readonly List<XRHandSubsystem> Found = new List<XRHandSubsystem>();

        public event Action TrackingLost;

        public double Now => Time.realtimeSinceStartupAsDouble;

        public CapabilityState Hands
        {
            get
            {
                if (_subsystem != null)
                    return _subsystem.running
                        ? new CapabilityState(Availability.Available)
                        : new CapabilityState(Availability.NotReady, "Hand tracking is starting.");
                return Time.realtimeSinceStartup - _startTime < DiscoveryTimeout
                    ? new CapabilityState(Availability.Unknown, "Looking for hand tracking.")
                    : new CapabilityState(Availability.Unavailable, "Hand tracking is off or not supported on this device.");
            }
        }

        public bool AnyHandTracked =>
            _subsystem != null && (_subsystem.leftHand.isTracked || _subsystem.rightHand.isTracked);

        public bool LostSince(double time) => _lastLoss >= time;

        void Awake() => _startTime = Time.realtimeSinceStartup;

        void Update()
        {
            if (_subsystem != null && _subsystem.running) return;
            Found.Clear();
            SubsystemManager.GetSubsystems(Found);
            foreach (var candidate in Found)
            {
                if (!candidate.running) continue;
                Attach(candidate);
                break;
            }
        }

        void Attach(XRHandSubsystem subsystem)
        {
            Detach();
            _subsystem = subsystem;
            _subsystem.trackingLost += OnLost;
        }

        void Detach()
        {
            if (_subsystem == null) return;
            _subsystem.trackingLost -= OnLost;
            _subsystem = null;
        }

        void OnLost(XRHand hand)
        {
            _lastLoss = Now;
            TrackingLost?.Invoke();
        }

        // Focus loss is treated like tracking loss: previews cancel and nothing commits.
        void OnApplicationFocus(bool focused)
        {
            if (focused) return;
            _lastLoss = Now;
            TrackingLost?.Invoke();
        }

        void OnDestroy() => Detach();
    }
}
