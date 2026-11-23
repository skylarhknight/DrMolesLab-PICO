using System.IO;
using DrMole.App;
using DrMole.Content;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DrMole.Editor
{
    public sealed class BubbleAssetBuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => -10;
        public void OnPreprocessBuild(BuildReport report) => BubbleAssetBuilder.BuildRuntimeCatalog();
    }

    public sealed class ChemistryToolAssetBuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => -9;
        public void OnPreprocessBuild(BuildReport report) => ChemistryToolAssetBuilder.BuildRuntimeCatalog();
    }

    public static class BuildTargets
    {
        // The Quest profile runs on the OpenXR loader; the PICO profile on PXR_Loader (ProjectBuilder swaps them).
        public static bool IsQuestBuild()
        {
            var settings = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);
            if (settings == null || settings.AssignedSettings == null) return false;
            foreach (var loader in settings.AssignedSettings.activeLoaders)
                if (loader != null && loader.GetType().Name.Contains("OpenXR")) return true;
            return false;
        }
    }

    // Release builds refuse to ship experiments backed by Draft content (docs/CONTRACTS.md).
    public sealed class ContentReleaseCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            // Every shipped content file, not only lab-content: the periodic table and geometry parameters too.
            var content = ContentLoader.Parse(Read(ContentLoader.ResourcePath), Read(ContentLoader.PeriodicTablePath),
                Read(ContentLoader.GeometryPath));
            var drafts = content.DraftEntries();
            bool development = (report.summary.options & BuildOptions.Development) != 0;
            if (drafts.Count == 0) return;
            if (development)
            {
                Debug.LogWarning("[DrMole] Dev build includes Draft content: " + string.Join(", ", drafts));
                return;
            }
            throw new BuildFailedException("[DrMole] Release build blocked: Draft content " + string.Join(", ", drafts));
        }

        static string Read(string resource) => File.ReadAllText("Assets/DrMole/Content/Resources/" + resource + ".json");
    }

    // Quest builds strip scene objects that call PICO-native APIs from the built scene copy only.
    public sealed class QuestSceneStrip : IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null || !BuildTargets.IsQuestBuild()) return;
            foreach (var root in scene.GetRootGameObjects())
                Strip(root.transform);
        }

        static void Strip(Transform t)
        {
            if (System.Array.IndexOf(LabBootstrap.PicoOnlyObjects, t.name) >= 0)
            {
                Object.DestroyImmediate(t.gameObject);
                return;
            }
            for (int i = t.childCount - 1; i >= 0; i--) Strip(t.GetChild(i));
        }
    }

    // Both vendor SDK packages live in one project, so each build would package the other vendor's
    // native plugins (and two libopenxr_loader.so copies). Strip the other vendor from the generated
    // Gradle project so each APK carries one XR provider path (docs/INTEGRATIONS <isolation_and_permissions>).
    public sealed class VendorLibraryStrip : IPostGenerateGradleAndroidProject
    {
        const string PicoPackages = "Packages/com.bytedance.pico";
        const string MetaPackages = "Packages/com.meta.xr";

        public int callbackOrder => 50;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string other = BuildTargets.IsQuestBuild() ? PicoPackages : MetaPackages;
            var stripped = new System.Collections.Generic.List<string>();
            var gradlePath = Path.Combine(path, "build.gradle");
            var gradle = File.Exists(gradlePath) ? File.ReadAllText(gradlePath) : null;

            foreach (var importer in PluginImporter.GetAllImporters())
            {
                if (!importer.assetPath.StartsWith(other) || !importer.GetCompatibleWithPlatform(BuildTarget.Android)) continue;
                var file = Path.GetFileName(importer.assetPath);
                var ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext == ".aar")
                {
                    var aar = Path.Combine(path, "libs", file);
                    if (File.Exists(aar)) File.Delete(aar);
                    if (gradle != null)
                        gradle = gradle.Replace($"implementation(name: '{Path.GetFileNameWithoutExtension(file)}', ext:'aar')", "");
                    stripped.Add(file);
                }
                else if (ext == ".so")
                {
                    foreach (var abiDir in Directory.GetDirectories(Path.Combine(path, "src", "main", "jniLibs")))
                    {
                        var so = Path.Combine(abiDir, file);
                        if (!File.Exists(so)) continue;
                        File.Delete(so);
                        stripped.Add(file);
                    }
                }
            }
            if (gradle != null) File.WriteAllText(gradlePath, gradle);
            Debug.Log($"[DrMole] Stripped {other} native plugins: {string.Join(", ", stripped)}");
        }
    }

    // Meta's OVRGradleGeneration (callbackOrder 99999) patches the manifest of every Android build, so
    // PICO APKs carried the Quest launcher category, com.oculus.* metadata and the Horizon OS SDK tag.
    // Runs after it and removes those entries from PICO builds only; Quest builds keep them.
    public sealed class MetaManifestStrip : IPostGenerateGradleAndroidProject
    {
        const string AndroidNs = "http://schemas.android.com/apk/res/android";
        const string HorizonNs = "http://schemas.horizonos/sdk";

        public int callbackOrder => 100000;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            if (BuildTargets.IsQuestBuild()) return;
            var manifestPath = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifestPath)) return;
            var doc = new System.Xml.XmlDocument();
            doc.Load(manifestPath);
            var removed = new System.Collections.Generic.List<string>();
            var doomed = new System.Collections.Generic.List<System.Xml.XmlElement>();
            foreach (System.Xml.XmlElement e in doc.GetElementsByTagName("*"))
            {
                string name = e.GetAttribute("name", AndroidNs);
                if (e.NamespaceURI == HorizonNs
                    || (e.Name == "category" && name.StartsWith("com.oculus."))
                    || (e.Name == "meta-data" && name.StartsWith("com.oculus.")))
                {
                    doomed.Add(e);
                    removed.Add(e.NamespaceURI == HorizonNs ? e.LocalName : name);
                }
            }
            foreach (var e in doomed) e.ParentNode.RemoveChild(e);
            doc.DocumentElement.RemoveAttribute("xmlns:horizonos");
            doc.Save(manifestPath);
            Debug.Log("[DrMole] Removed Meta manifest entries from PICO build: " + string.Join(", ", removed));
        }
    }

    // Unity adds microphone/Bluetooth permissions when any compiled SDK code references Microphone,
    // and network access for SDK networking code. The lab uses neither (docs/INTEGRATIONS: microphone
    // is not a baseline requirement), so each permission is replaced with a tools:node="remove" marker,
    // which also drops it from library manifests merged below unityLibrary. INTERNET stays in dev
    // builds for the profiler/debugger connection.
    public sealed class ManifestPermissionStrip : IPreprocessBuildWithReport, IPostGenerateGradleAndroidProject
    {
        const string AndroidNs = "http://schemas.android.com/apk/res/android";
        const string ToolsNs = "http://schemas.android.com/tools";
        static readonly string[] Always =
        {
            "android.permission.RECORD_AUDIO",
            "android.permission.MODIFY_AUDIO_SETTINGS",
            "android.permission.BLUETOOTH",
        };
        const string Internet = "android.permission.INTERNET";

        static bool s_Development = true;

        // After every vendor manifest processor (PXR_Manifest uses 10000).
        public int callbackOrder => 20000;

        public void OnPreprocessBuild(BuildReport report) =>
            s_Development = (report.summary.options & BuildOptions.Development) != 0;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            var manifestPath = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifestPath)) return;
            var doc = new System.Xml.XmlDocument();
            doc.Load(manifestPath);
            var manifest = doc.DocumentElement;
            if (manifest.GetAttribute("xmlns:tools") == "") manifest.SetAttribute("xmlns:tools", ToolsNs);

            var remove = new System.Collections.Generic.List<string>(Always);
            if (!s_Development) remove.Add(Internet);
            var existing = new System.Collections.Generic.List<System.Xml.XmlElement>();
            foreach (System.Xml.XmlNode node in manifest.ChildNodes)
                if (node is System.Xml.XmlElement e && e.Name == "uses-permission") existing.Add(e);
            foreach (var element in existing)
                if (remove.Contains(element.GetAttribute("name", AndroidNs))) manifest.RemoveChild(element);

            foreach (var name in remove)
            {
                var marker = doc.CreateElement("uses-permission");
                var nameAttr = doc.CreateAttribute("android", "name", AndroidNs);
                nameAttr.Value = name;
                marker.Attributes.Append(nameAttr);
                var nodeAttr = doc.CreateAttribute("tools", "node", ToolsNs);
                nodeAttr.Value = "remove";
                marker.Attributes.Append(nodeAttr);
                manifest.PrependChild(marker);
            }
            doc.Save(manifestPath);
            Debug.Log("[DrMole] Removed manifest permissions: " + string.Join(", ", remove));
        }
    }
}
