using System;
using System.Collections.Generic;
using DrMole.Application;
using UnityEngine;

namespace DrMole.Platform.Quest
{
    // Quest spatial anchors through Meta XR Core (OVRSpatialAnchor, saved to the headset). OVRTask continuations run
    // on the main thread. Poses are world space, as OVRSpatialAnchor reports them.
    public sealed class QuestRoomAnchors : IRoomAnchors
    {
        const double LocalizeTimeout = 5.0;
        readonly List<OVRSpatialAnchor.UnboundAnchor> _unbound = new List<OVRSpatialAnchor.UnboundAnchor>();

        public CapabilityState State => OVRPlugin.initialized
            ? new CapabilityState(Availability.Available)
            : new CapabilityState(Availability.Unavailable, "Room anchors need the Meta runtime.");

        public async void Save(RoomPose pose, Action<string, string> done)
        {
            var go = new GameObject("[DrMole] Room Anchor");
            try
            {
                go.transform.SetPositionAndRotation(new Vector3((float)pose.X, (float)pose.Y, (float)pose.Z),
                    Quaternion.Euler(0, (float)pose.Yaw, 0));
                var anchor = go.AddComponent<OVRSpatialAnchor>();
                if (!await anchor.WhenLocalizedAsync()) { done(null, "The headset could not place an anchor."); return; }
                var saved = await anchor.SaveAnchorAsync();
                if (!saved.Success) { done(null, "The headset could not keep the anchor (" + saved.Status + ")."); return; }
                done(anchor.Uuid.ToString(), null);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DrMole] Anchors: save threw: " + e.Message);
                done(null, "The headset could not place an anchor.");
            }
            finally
            {
                // The saved anchor stays on the headset; the live one is only needed while saving.
                UnityEngine.Object.Destroy(go);
            }
        }

        public async void Find(string id, Action<RoomPose?, string> done)
        {
            try
            {
                if (!Guid.TryParse(id, out var uuid)) { done(null, "The saved spot is not a valid anchor."); return; }
                var loaded = await OVRSpatialAnchor.LoadUnboundAnchorsAsync(new[] { uuid }, _unbound);
                if (!loaded.Success || _unbound.Count == 0) { done(null, "The lab's saved spot is not in this room."); return; }
                var unbound = _unbound[0];
                if (!unbound.Localized && !await unbound.LocalizeAsync(LocalizeTimeout))
                {
                    done(null, "The headset found the saved spot but could not place it in this room.");
                    return;
                }
                if (!unbound.TryGetPose(out var pose)) { done(null, "The lab's saved spot could not be placed."); return; }
                var forward = Vector3.ProjectOnPlane(pose.rotation * Vector3.forward, Vector3.up);
                float yaw = forward.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(forward, Vector3.up).eulerAngles.y : 0f;
                done(new RoomPose(pose.position.x, pose.position.y, pose.position.z, yaw), null);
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
                if (!Guid.TryParse(id, out var uuid)) { done(true); return; }
                var erased = await OVRSpatialAnchor.EraseAnchorsAsync(null, new[] { uuid });
                done(erased.Success);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DrMole] Anchors: forget threw: " + e.Message);
                done(false);
            }
        }
    }
}
