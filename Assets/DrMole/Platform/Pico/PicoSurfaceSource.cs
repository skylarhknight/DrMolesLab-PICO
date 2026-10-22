using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using DrMole.Application;
using ByteDance.PICO.XR;
using UnityEngine;
using UnityEngine.XR;

namespace DrMole.Platform.Pico
{
    // PICO plane detection (native PXR_Loader only). Plane poses are in tracking space, so they are
    // mapped through the camera's parent. PXR_Manager raises updates from a main-thread coroutine.
    // The SDK checks for an existing grant before prompting, so restarting never re-prompts; a denied
    // SPATIAL_DATA request is final for the session.
    public sealed class PicoSurfaceSource : ISurfaceSource
    {
        readonly Transform _trackingSpace;
        readonly Dictionary<Guid, SurfacePlane> _planes = new Dictionary<Guid, SurfacePlane>();
        readonly List<SurfacePlane> _list = new List<SurfacePlane>();
        CapabilityState _state = new CapabilityState(Availability.Unknown, "Surface detection has not started.");
        bool _running;
        bool _starting;
        bool _stopRequested;
        int _spaceRevision;
        int _cacheRevision;

        public PicoSurfaceSource(Transform trackingSpace)
        {
            _trackingSpace = trackingSpace;
            // Raised from the native event callback, off the Unity main thread: only count here.
            PXR_Plugin.System.RecenterSuccess += () => Interlocked.Increment(ref _spaceRevision);
        }

        public CapabilityState State => _state;
        public IReadOnlyList<SurfacePlane> Planes => _list;
        public int SpaceRevision => Volatile.Read(ref _spaceRevision);

        public void Start()
        {
            _stopRequested = false;
            if (_running || _starting || _state.Availability == Availability.Denied) return;
            if (!PXR_ProjectSetting.GetProjectConfig().planeDetection)
            {
                _state = new CapabilityState(Availability.Unavailable, "Plane detection is not enabled in this build.");
                return;
            }
            ClearStaleCache();
            _ = StartAsync();
        }

        // The SDK reports unchanged planes with the pose it cached when they were added. After a
        // recenter those poses are in the old space, so drop the cache while the provider is stopped.
        void ClearStaleCache()
        {
            int revision = SpaceRevision;
            if (revision == _cacheRevision) return;
            _cacheRevision = revision;
            PXR_Plugin.MixedReality.PlaneAnchorData.Clear();
            PXR_Plugin.MixedReality.planeAnchorLastData.Clear();
        }

        async Task StartAsync()
        {
            _starting = true;
            _state = new CapabilityState(Availability.NotReady, "Starting surface detection.");
            PxrResult result;
            try
            {
                result = await PXR_MixedReality.StartSenseDataProvider(PxrSenseDataProviderType.PlaneDetection);
            }
            catch (Exception e)
            {
                result = PxrResult.ERROR_RUNTIME_FAILURE;
                Debug.LogWarning("[DrMole] Plane detection start threw: " + e.Message);
            }
            _starting = false;
            if (result == PxrResult.SUCCESS)
            {
                if (_stopRequested)
                {
                    // The user chose before detection finished starting (e.g. during the permission prompt).
                    PXR_MixedReality.StopSenseDataProvider(PxrSenseDataProviderType.PlaneDetection);
                    _state = new CapabilityState(Availability.Unknown, "Surface detection stopped.");
                }
                else
                {
                    PXR_Manager.PlaneDetectionDataUpdated += OnPlanes;
                    _running = true;
                    _state = new CapabilityState(Availability.Available);
                }
            }
            else if (result == PxrResult.ERROR_PERMISSION_INSUFFICIENT)
                _state = new CapabilityState(Availability.Denied, "Spatial data permission was not granted.");
            else
                _state = new CapabilityState(Availability.Unavailable, "Surface detection failed to start (" + result + ").");
            Debug.Log($"[DrMole] Surface: start result={result} state={_state.Availability} stopRequested={_stopRequested}");
        }

        public void Stop()
        {
            if (_starting) _stopRequested = true;
            if (!_running) return;
            _running = false;
            PXR_Manager.PlaneDetectionDataUpdated -= OnPlanes;
            PXR_MixedReality.StopSenseDataProvider(PxrSenseDataProviderType.PlaneDetection);
            _planes.Clear();
            _list.Clear();
            _state = new CapabilityState(Availability.Unknown, "Surface detection stopped.");
        }

        void OnPlanes(List<PxrPlaneData> data)
        {
            if (!_running || data == null) return;
            foreach (var plane in data)
            {
                switch (plane.state)
                {
                    case MeshChangeState.Added:
                    case MeshChangeState.Updated:
                        _planes[plane.uuid] = Convert(plane);
                        break;
                    case MeshChangeState.Removed:
                        _planes.Remove(plane.uuid);
                        break;
                }
            }
            _list.Clear();
            _list.AddRange(_planes.Values);
        }

        SurfacePlane Convert(PxrPlaneData plane)
        {
            var rotation = plane.rotation;
            var position = plane.position;
            if (_trackingSpace != null)
            {
                rotation = _trackingSpace.rotation * rotation;
                position = _trackingSpace.TransformPoint(position);
            }

            // Local X lies in the plane for horizontal planes whichever local axis is the normal.
            var axis = Vector3.ProjectOnPlane(rotation * Vector3.right, Vector3.up);
            if (axis.sqrMagnitude < 1e-4f) axis = Vector3.right;
            axis.Normalize();
            var perp = new Vector3(-axis.z, 0, axis.x);

            // Extents from world-space vertices (same bake as the PICO sample driver); box2D as fallback.
            float halfW = plane.box2D.extent.width * 0.5f, halfD = plane.box2D.extent.height * 0.5f;
            var center = position;
            if (plane.vertices != null && plane.vertices.Length >= 3)
            {
                float minU = float.MaxValue, maxU = float.MinValue, minV = float.MaxValue, maxV = float.MinValue, sumY = 0f;
                foreach (var local in plane.vertices)
                {
                    var p = rotation * local + position;
                    float u = Vector3.Dot(p - position, axis), v = Vector3.Dot(p - position, perp);
                    minU = Mathf.Min(minU, u); maxU = Mathf.Max(maxU, u);
                    minV = Mathf.Min(minV, v); maxV = Mathf.Max(maxV, v);
                    sumY += p.y;
                }
                halfW = (maxU - minU) * 0.5f;
                halfD = (maxV - minV) * 0.5f;
                center = position + axis * ((minU + maxU) * 0.5f) + perp * ((minV + maxV) * 0.5f);
                center.y = sumY / plane.vertices.Length;
            }

            return new SurfacePlane(plane.uuid.ToString(), center.x, center.y, center.z, axis.x, axis.z, halfW, halfD,
                plane.orientationMode == PxrPlaneOrientation.HorizontalUpward,
                plane.label == PxrSemanticLabel.Table ? SurfaceKind.Table : SurfaceKind.Other);
        }
    }
}
