using System;
using System.Threading.Tasks;
using DrMole.Application;
using ByteDance.PICO.XR;
using UnityEngine;

namespace DrMole.Platform.Pico
{
    // PICO spatial anchors (native PXR_Loader, spatialAnchor enabled in the build). Anchor poses are in tracking
    // space and are mapped through the camera's parent, like plane poses. The SDK runs its futures on worker
    // threads; awaiting them from Unity's main thread resumes on the main thread, so callbacks run there.
    public sealed class PicoRoomAnchors : IRoomAnchors
    {
        const int LocateAttempts = 30;
        const int LocateDelayMs = 100;

        readonly Transform _trackingSpace;
        CapabilityState _state = new CapabilityState(Availability.Unknown, "Room anchors have not started.");
        Task<bool> _started;

        public PicoRoomAnchors(Transform trackingSpace) => _trackingSpace = trackingSpace;

        public CapabilityState State => _state;

        Task<bool> Started() => _started ??= StartAsync();

        async Task<bool> StartAsync()
        {
            if (!PXR_ProjectSetting.GetProjectConfig().spatialAnchor)
            {
                _state = new CapabilityState(Availability.Unavailable, "Room anchors are not enabled in this build.");
                return false;
            }
            PxrResult result;
            try { result = await PXR_MixedReality.StartSenseDataProvider(PxrSenseDataProviderType.SpatialAnchor); }
            catch (Exception e)
            {
                result = PxrResult.ERROR_RUNTIME_FAILURE;
                Debug.LogWarning("[DrMole] Anchors: start threw: " + e.Message);
            }
            _state = result == PxrResult.SUCCESS ? new CapabilityState(Availability.Available)
                : result == PxrResult.ERROR_PERMISSION_INSUFFICIENT ? new CapabilityState(Availability.Denied, "Spatial data permission was not granted.")
                : new CapabilityState(Availability.Unavailable, "Room anchors failed to start (" + result + ").");
            Debug.Log($"[DrMole] Anchors: start result={result}");
            return result == PxrResult.SUCCESS;
        }

        public async void Save(RoomPose pose, Action<string, string> done)
        {
            try
            {
                if (!await Started()) { done(null, _state.Reason); return; }
                var position = new Vector3((float)pose.X, (float)pose.Y, (float)pose.Z);
                var rotation = Quaternion.Euler(0, (float)pose.Yaw, 0);
                if (_trackingSpace != null)
                {
                    position = _trackingSpace.InverseTransformPoint(position);
                    rotation = Quaternion.Inverse(_trackingSpace.rotation) * rotation;
                }
                var (created, handle, uuid) = await PXR_MixedReality.CreateSpatialAnchorAsync(position, rotation);
                if (created != PxrResult.SUCCESS) { done(null, "The headset could not place an anchor (" + created + ")."); return; }
                var persisted = await PXR_MixedReality.PersistSpatialAnchorAsync(handle);
                if (persisted != PxrResult.SUCCESS)
                {
                    PXR_MixedReality.DestroyAnchor(handle);
                    done(null, "The headset could not keep the anchor (" + persisted + ").");
                    return;
                }
                done(uuid.ToString(), null);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DrMole] Anchors: save threw: " + e.Message);
                done(null, "The headset could not place an anchor.");
            }
        }

        public async void Find(string id, Action<RoomPose?, string> done)
        {
            try
            {
                if (!Guid.TryParse(id, out var uuid)) { done(null, "The saved spot is not a valid anchor."); return; }
                if (!await Started()) { done(null, _state.Reason); return; }
                var (queried, handles) = await PXR_MixedReality.QuerySpatialAnchorAsync(new[] { uuid });
                if (queried != PxrResult.SUCCESS || handles == null || handles.Count == 0)
                {
                    done(null, "The lab's saved spot is not in this room.");
                    return;
                }
                // A loaded anchor is located once the headset recognizes the room; give it a few seconds.
                for (int i = 0; i < LocateAttempts; i++)
                {
                    if (PXR_MixedReality.LocateAnchor(handles[0], out var position, out var rotation) == PxrResult.SUCCESS &&
                        (position.sqrMagnitude > 1e-8f || rotation != Quaternion.identity))
                    {
                        if (_trackingSpace != null)
                        {
                            position = _trackingSpace.TransformPoint(position);
                            rotation = _trackingSpace.rotation * rotation;
                        }
                        var forward = Vector3.ProjectOnPlane(rotation * Vector3.forward, Vector3.up);
                        float yaw = forward.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(forward, Vector3.up).eulerAngles.y : 0f;
                        done(new RoomPose(position.x, position.y, position.z, yaw), null);
                        return;
                    }
                    await Task.Delay(LocateDelayMs);
                }
                done(null, "The headset found the saved spot but could not place it in this room.");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DrMole] Anchors: find threw: " + e.Message);
                done(null, "The lab's saved spot could not be looked up.");
            }
        }

        public async void Forget(string id, Action<bool> done)
        {
            try
            {
                if (!Guid.TryParse(id, out var uuid) || !await Started()) { done(true); return; }
                var (queried, handles) = await PXR_MixedReality.QuerySpatialAnchorAsync(new[] { uuid });
                if (queried != PxrResult.SUCCESS || handles == null || handles.Count == 0) { done(true); return; }
                bool ok = true;
                foreach (var handle in handles)
                {
                    var result = await PXR_MixedReality.UnPersistSpatialAnchorAsync(handle);
                    ok &= result == PxrResult.SUCCESS;
                    PXR_MixedReality.DestroyAnchor(handle);
                }
                done(ok);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DrMole] Anchors: forget threw: " + e.Message);
                done(false);
            }
        }
    }
}
