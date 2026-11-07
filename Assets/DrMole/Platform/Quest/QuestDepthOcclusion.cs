using DrMole.Application;
using Meta.XR.EnvironmentDepth;
using UnityEngine;

namespace DrMole.Platform.Quest
{
    // Quest environment depth through Meta XR Core's EnvironmentDepthManager in soft-occlusion mode, which sets the
    // global SOFT_OCCLUSION keyword and the depth globals DrMole/MoleculeSurface reads. On the OpenXR loader the
    // manager needs the Unity Meta OpenXR package ("Meta Quest: Occlusion"); without it IsSupported is false and
    // the lab reports depth as unavailable.
    public sealed class QuestDepthOcclusion : IDepthOcclusion
    {
        static readonly int EnabledId = Shader.PropertyToID("_EnvironmentOcclusionEnabled");

        // Meta's manager has no enabled flag; MoleculeSurface fades occlusion in by it, as on PICO.
        sealed class Driver : MonoBehaviour
        {
            public EnvironmentDepthManager Manager;
            void Update() => Shader.SetGlobalFloat(EnabledId, Manager != null && Manager.IsDepthAvailable ? 1f : 0f);
            void OnDisable() => Shader.SetGlobalFloat(EnabledId, 0f);
        }

        GameObject _host;
        EnvironmentDepthManager _manager;
        bool _enabled;

        public CapabilityState State
        {
            get
            {
                if (!EnvironmentDepthManager.IsSupported)
                    return new CapabilityState(Availability.Unavailable, "This build or headset does not provide room depth.");
                if (!_enabled) return new CapabilityState(Availability.Unknown, "Depth occlusion is off.");
                return _manager != null && _manager.IsDepthAvailable
                    ? new CapabilityState(Availability.Available)
                    : new CapabilityState(Availability.NotReady, "Waiting for depth from the headset.");
            }
        }

        public CapabilityState Request(bool enabled)
        {
            _enabled = enabled && EnvironmentDepthManager.IsSupported;
            if (_enabled)
            {
                if (_host == null)
                {
                    _host = new GameObject("[DrMole] Quest Environment Depth");
                    _host.SetActive(false);
                    Object.DontDestroyOnLoad(_host);
                    _manager = _host.AddComponent<EnvironmentDepthManager>();
                    _manager.OcclusionShadersMode = OcclusionShadersMode.SoftOcclusion;
                    _host.AddComponent<Driver>().Manager = _manager;
                }
                _host.SetActive(true);
            }
            else if (_host != null) _host.SetActive(false);
            return State;
        }
    }
}
