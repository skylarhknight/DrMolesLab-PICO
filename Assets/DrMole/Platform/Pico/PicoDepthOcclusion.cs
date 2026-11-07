using System.Reflection;
using DrMole.Application;
using ByteDance.PICO.XR;
using UnityEngine;

namespace DrMole.Platform.Pico
{
    // PICO environment depth (environmentDepth enabled in the build) through the SDK's PXR_EnvironmentDepthManager,
    // which publishes the preprocessed depth texture, reprojection matrices and _EnvironmentOcclusionEnabled as shader
    // globals. DrMole/MoleculeSurface reads them under the global SOFT_OCCLUSION keyword, set here.
    public sealed class PicoDepthOcclusion : IDepthOcclusion
    {
        public const string Keyword = "SOFT_OCCLUSION";

        readonly Transform _trackingSpace;
        GameObject _host;
        PXR_EnvironmentDepthManager _manager;
        bool _enabled;

        public PicoDepthOcclusion(Transform trackingSpace) => _trackingSpace = trackingSpace;

        public CapabilityState State
        {
            get
            {
                if (!PXR_ProjectSetting.GetProjectConfig().environmentDepth)
                    return new CapabilityState(Availability.Unavailable, "Depth occlusion is not enabled in this build.");
                if (!_enabled) return new CapabilityState(Availability.Unknown, "Depth occlusion is off.");
                return _manager != null && _manager.IsDepthAvailable
                    ? new CapabilityState(Availability.Available)
                    : new CapabilityState(Availability.NotReady, "Waiting for depth from the headset.");
            }
        }

        public CapabilityState Request(bool enabled)
        {
            if (!PXR_ProjectSetting.GetProjectConfig().environmentDepth) enabled = false;
            _enabled = enabled;
            if (enabled)
            {
                if (_host == null)
                {
                    _host = new GameObject("[DrMole] PICO Environment Depth");
                    _host.SetActive(false);
                    Object.DontDestroyOnLoad(_host);
                    _manager = _host.AddComponent<PXR_EnvironmentDepthManager>();
                    // The SDK exposes the origin only as a serialized field; without it, depth assumes an identity origin.
                    typeof(PXR_EnvironmentDepthManager).GetField("xrOrigin", BindingFlags.Instance | BindingFlags.NonPublic)
                        ?.SetValue(_manager, _trackingSpace);
                }
                _host.SetActive(true);
                Shader.EnableKeyword(Keyword);
            }
            else
            {
                Shader.DisableKeyword(Keyword);
                if (_host != null) _host.SetActive(false);
            }
            return State;
        }
    }
}
