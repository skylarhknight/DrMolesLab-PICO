using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;

// CLI entry points for per-target builds. Run with the project closed in the Editor:
//   unity build --target Android --execute-method ProjectBuilder.BuildPico  -o artifacts/pico/dev/dr-mole.apk
//   unity build --target Android --execute-method ProjectBuilder.BuildQuest -o artifacts/quest/dev/dr-mole.apk
// Add `--args "-release"` for a release build. Signing comes from environment variables, never the repo:
//   PICO_KEYSTORE_PATH, PICO_KEYSTORE_PASS, PICO_KEY_ALIAS, PICO_KEY_PASS
public static class ProjectBuilder
{
    const string PicoLoader = "ByteDance.PICO.XR.PXR_Loader";
    const string OpenXRLoader = "UnityEngine.XR.OpenXR.OpenXRLoader";
    const string PicoAppId = "com.drmoleslab.pico";
    const string QuestAppId = "com.drmoleslab.quest";
    // Meta requires immersive Quest apps to target Android 14 (SDK 34; accepted range 32-34).
    // PICO keeps the project's Auto target.
    const AndroidSdkVersions QuestTargetSdk = AndroidSdkVersions.AndroidApiLevel34;

    readonly struct TargetConfig
    {
        public readonly string Name, AppId, Loader, OtherLoader;
        public TargetConfig(string name, string appId, string loader, string otherLoader)
        {
            Name = name; AppId = appId; Loader = loader; OtherLoader = otherLoader;
        }
    }

    static readonly TargetConfig Pico = new TargetConfig("pico", PicoAppId, PicoLoader, OpenXRLoader);
    static readonly TargetConfig Quest = new TargetConfig("quest", QuestAppId, OpenXRLoader, PicoLoader);

    public static void BuildPico() => Run(Pico);
    public static void BuildQuest() => Run(Quest);

    // `unity build` reported exit code 0 for a failed build, so batch runs exit non-zero explicitly.
    static void Run(TargetConfig target)
    {
        try
        {
            Build(target);
        }
        catch (Exception e)
        {
            Debug.LogError($"[{target.Name}] build failed: {e.Message}");
            if (Application.isBatchMode) EditorApplication.Exit(1);
            throw;
        }
    }

    static void Build(TargetConfig target)
    {
        DrMole.Editor.VRLaboratorySceneBuilder.ValidateForBuild();
        var args = Environment.GetCommandLineArgs();
        bool release = Array.IndexOf(args, "-release") >= 0;
        string output = GetArg(args, "-buildOutput")
            ?? $"artifacts/{target.Name}/{(release ? "release" : "dev")}/dr-mole.apk";

        var namedTarget = NamedBuildTarget.Android;
        var group = BuildTargetGroup.Android;
        var settings = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(group).AssignedSettings;

        // Snapshot so the project returns to its PICO-first state whatever happens.
        string prevAppId = PlayerSettings.GetApplicationIdentifier(namedTarget);
        var prevTargetSdk = PlayerSettings.Android.targetSdkVersion;
        bool prevPicoLoader = HasLoader(settings, PicoLoader);
        bool prevOpenXRLoader = HasLoader(settings, OpenXRLoader);
        var prevSpatial = PicoSpatial;
        // Development builds report GPU frame time to the stress run (StressRun); release builds skip the overhead.
        bool prevFrameTiming = PlayerSettings.enableFrameTimingStats;
        // Signing comes from env vars per build; keep the keystore path and alias out of ProjectSettings.asset.
        bool prevCustomKeystore = PlayerSettings.Android.useCustomKeystore;
        string prevKeystore = KeystoreSetting("AndroidKeystoreName");
        string prevKeyAlias = KeystoreSetting("AndroidKeyaliasName");

        try
        {
            XRPackageMetadataStore.RemoveLoader(settings, target.OtherLoader, group);
            if (!XRPackageMetadataStore.AssignLoader(settings, target.Loader, group))
                throw new BuildFailedException($"Could not enable XR loader {target.Loader} for {target.Name}.");
            PlayerSettings.SetApplicationIdentifier(namedTarget, target.AppId);
            if (target.Name == "pico") DrMole.Editor.QuestXRSetup.ResetMetaManifest();
            // PICO table placement (F01), room anchors and depth occlusion (F17). Adds SPATIAL_DATA,
            // enable_plane_detection, enable_spatial_anchor and enable_environment_depth to the PICO manifest only.
            bool pico = target.Name == "pico";
            PicoSpatial = (pico, pico, pico);
            PlayerSettings.enableFrameTimingStats = !release;
            ApplySigning();

            if (target.Name == "quest")
            {
                PlayerSettings.Android.targetSdkVersion = QuestTargetSdk;
                var missing = DrMole.Editor.QuestXRSetup.Configure();
                if (missing.Count > 0)
                    throw new BuildFailedException("Quest OpenXR features missing: " + string.Join(", ", missing));
            }

            Directory.CreateDirectory(Path.GetDirectoryName(output) ?? ".");
            var options = new BuildPlayerOptions
            {
                scenes = EnabledScenes(),
                locationPathName = output,
                target = BuildTarget.Android,
                options = release ? BuildOptions.None : BuildOptions.Development,
            };
            EditorUserBuildSettings.buildAppBundle = false;

            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[{target.Name}] build {report.summary.result}: {report.summary.outputPath} ({report.summary.totalSize} bytes)");
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                throw new BuildFailedException($"{target.Name} build {report.summary.result}.");
        }
        finally
        {
            XRPackageMetadataStore.RemoveLoader(settings, PicoLoader, group);
            XRPackageMetadataStore.RemoveLoader(settings, OpenXRLoader, group);
            if (prevPicoLoader) XRPackageMetadataStore.AssignLoader(settings, PicoLoader, group);
            if (prevOpenXRLoader) XRPackageMetadataStore.AssignLoader(settings, OpenXRLoader, group);
            PlayerSettings.SetApplicationIdentifier(namedTarget, prevAppId);
            PlayerSettings.Android.targetSdkVersion = prevTargetSdk;
            DrMole.Editor.QuestXRSetup.ResetMetaManifest();
            PicoSpatial = prevSpatial;
            PlayerSettings.enableFrameTimingStats = prevFrameTiming;
            PlayerSettings.Android.useCustomKeystore = prevCustomKeystore;
            KeystoreSetting("AndroidKeystoreName", prevKeystore);
            KeystoreSetting("AndroidKeyaliasName", prevKeyAlias);
            PlayerSettings.Android.keystorePass = "";
            PlayerSettings.Android.keyaliasPass = "";
            EditorUtility.SetDirty(XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(group));
            AssetDatabase.SaveAssets();
        }
    }

    static (bool planes, bool anchors, bool depth) PicoSpatial
    {
        get
        {
            var config = ByteDance.PICO.XR.PXR_ProjectSetting.GetProjectConfig();
            return (config.planeDetection, config.spatialAnchor, config.environmentDepth);
        }
        set
        {
            var config = ByteDance.PICO.XR.PXR_ProjectSetting.GetProjectConfig();
            config.planeDetection = value.planes;
            config.spatialAnchor = value.anchors;
            config.environmentDepth = value.depth;
            ByteDance.PICO.XR.PXR_ProjectSetting.SaveAssets();
        }
    }

    // Read/write the serialized field: the PlayerSettings.Android setter turns "" into "{inproject}: ".
    static string KeystoreSetting(string field, string value = null)
    {
        var so = new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"));
        var property = so.FindProperty(field);
        if (value == null) return property.stringValue;
        property.stringValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
        return value;
    }

    static void ApplySigning()
    {
        string path = Environment.GetEnvironmentVariable("PICO_KEYSTORE_PATH");
        if (string.IsNullOrEmpty(path)) return; // unsigned/debug-signed dev builds
        PlayerSettings.Android.useCustomKeystore = true;
        PlayerSettings.Android.keystoreName = path;
        PlayerSettings.Android.keystorePass = Environment.GetEnvironmentVariable("PICO_KEYSTORE_PASS");
        PlayerSettings.Android.keyaliasName = Environment.GetEnvironmentVariable("PICO_KEY_ALIAS");
        PlayerSettings.Android.keyaliasPass = Environment.GetEnvironmentVariable("PICO_KEY_PASS");
    }

    static bool HasLoader(UnityEngine.XR.Management.XRManagerSettings settings, string typeName)
    {
        foreach (var loader in settings.activeLoaders)
            if (loader.GetType().FullName == typeName) return true;
        return false;
    }

    static string[] EnabledScenes()
    {
        var list = new System.Collections.Generic.List<string>();
        foreach (var s in EditorBuildSettings.scenes)
            if (s.enabled) list.Add(s.path);
        return list.ToArray();
    }

    static string GetArg(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
