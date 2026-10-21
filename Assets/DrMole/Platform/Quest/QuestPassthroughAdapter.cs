using DrMole.Application;
using UnityEngine;

namespace DrMole.Platform.Quest
{
    // Quest compositor passthrough through Meta XR Core (OVRManager + OVRPassthroughLayer underlay)
    // running on the Unity OpenXR loader with the Meta XR feature. Created only on the Quest path.
    public sealed class QuestPassthroughAdapter : IPassthroughAdapter
    {
        OVRPassthroughLayer _layer;

        public CapabilityState Request(bool enabled)
        {
            if (!OVRManager.IsInsightPassthroughSupported())
                return new CapabilityState(Availability.Unavailable, "This headset or runtime does not support passthrough.");

            if (_layer == null)
            {
                var go = new GameObject("[DrMole] Quest Passthrough");
                go.SetActive(false);
                var manager = OVRManager.instance != null ? OVRManager.instance : go.AddComponent<OVRManager>();
                manager.isInsightPassthroughEnabled = true;
                _layer = go.AddComponent<OVRPassthroughLayer>();
                go.SetActive(true);
            }
            _layer.hidden = !enabled;

            if (OVRManager.IsInsightPassthroughInitialized())
                return new CapabilityState(Availability.Available);
            if (OVRManager.IsInsightPassthroughInitPending())
                return new CapabilityState(Availability.NotReady, "Passthrough is starting.");
            return new CapabilityState(Availability.Unavailable, "Passthrough failed to start. Check that passthrough is allowed for this app.");
        }
    }
}
