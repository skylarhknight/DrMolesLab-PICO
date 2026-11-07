using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.OpenXR;

namespace DrMole.Editor
{
    // Enables the Android OpenXR features the Quest profile needs. These settings only take effect
    // when the OpenXR loader is active, which ProjectBuilder does for Quest builds alone.
    public static class QuestXRSetup
    {
        // Matched by type name to avoid compile-time dependencies on each feature's assembly.
        static readonly string[] RequiredFeatures =
        {
            "MetaQuestFeature",     // Unity OpenXR: Meta Quest support (Android manifest, device targeting)
            "HandTracking",         // XR Hands: XR_EXT_hand_tracking subsystem
            "MetaHandTrackingAim",  // XR Hands: pinch/aim for XRI hand interactors
            "MetaXRFeature",        // Meta XR Core: OVRPlugin on OpenXR, required for OVRPassthroughLayer
        };

        // Meta's Gradle post-processor patches the manifest of EVERY Android build from this config
        // (hand-tracking permission/feature, passthrough feature), regardless of the active loader.
        // So it is set only for the Quest build and restored afterwards; see ProjectBuilder.
        static void ConfigureMetaManifest() =>
            SetMetaManifest(OVRProjectConfig.HandTrackingSupport.ControllersAndHands, OVRProjectConfig.FeatureSupport.Required,
                OVRProjectConfig.AnchorSupport.Enabled);

        // PICO-first defaults: no Meta hand-tracking or passthrough entries.
        public static void ResetMetaManifest() =>
            SetMetaManifest(OVRProjectConfig.HandTrackingSupport.ControllersOnly, OVRProjectConfig.FeatureSupport.None,
                OVRProjectConfig.AnchorSupport.Disabled);

        // Anchors (F17 room spot) add the Meta anchor permission to the Quest manifest only.
        static void SetMetaManifest(OVRProjectConfig.HandTrackingSupport hands, OVRProjectConfig.FeatureSupport passthrough,
            OVRProjectConfig.AnchorSupport anchors)
        {
            var config = OVRProjectConfig.CachedProjectConfig;
            config.handTrackingSupport = hands;
            config.insightPassthroughSupport = passthrough;
            config.anchorSupport = anchors;
            OVRProjectConfig.CommitProjectConfig(config);
        }

        [MenuItem("DrMole/Configure Quest OpenXR Features")]
        public static List<string> Configure()
        {
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            var missing = new List<string>(RequiredFeatures);
            if (settings == null)
            {
                Debug.LogError("[DrMole] No OpenXR settings for Android.");
                return missing;
            }
            foreach (var feature in settings.GetFeatures())
            {
                var name = feature.GetType().Name;
                if (!missing.Contains(name)) continue;
                if (!feature.enabled)
                {
                    feature.enabled = true;
                    EditorUtility.SetDirty(feature);
                }
                missing.Remove(name);
            }
            EditorUtility.SetDirty(settings);
            ConfigureMetaManifest();
            AssetDatabase.SaveAssets();
            if (missing.Count > 0)
                Debug.LogWarning("[DrMole] Quest OpenXR features not found: " + string.Join(", ", missing));
            else
                Debug.Log("[DrMole] Quest OpenXR features enabled: " + string.Join(", ", RequiredFeatures));
            return missing;
        }
    }
}
