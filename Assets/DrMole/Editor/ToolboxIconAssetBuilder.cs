using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DrMole.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DrMole.Editor
{
    // Import a separate icon library without changing full-size tools, the
    // protected character/workbench, scene wiring or existing palette assets.
    public static class ToolboxIconAssetBuilder
    {
        public const string Root = "Assets/DrMole/Art/ToolboxIcons";
        public const string ManifestPath = "ArtSource/ToolboxIcons/manifest.json";
        const string CatalogPath = "Assets/DrMole/Resources/ToolboxIconAssets.asset";
        const string Evidence = "artifacts/toolbox-cartoon-icons";
        const string MaterialPrefix = "ToolboxIcon_";
        const string LitShader = "Universal Render Pipeline/Lit";
        const int IconCount = 9;
        const int TriangleBudget = 4000;

        [Serializable] public sealed class Manifest { public Palette[] materials; public Model[] models; }
        [Serializable] public sealed class Palette { public string name; public float[] color; }
        [Serializable] public sealed class Model
        {
            public string name, description, modelPath, sourcePath, units;
            public int triangles;
            public float[] boundsMin, boundsMax;
        }

        static Manifest ReadManifest()
        {
            if (!File.Exists(ManifestPath)) throw new FileNotFoundException("Run tools/art/toolbox_icons.py in Blender first.", ManifestPath);
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath));
            if (manifest?.models == null || manifest.models.Length != IconCount || manifest.materials == null || manifest.materials.Length == 0)
                throw new InvalidDataException("Expected exactly nine toolbox icons and their isolated palette.");
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var model in manifest.models)
            {
                if (model == null || !Enum.TryParse<ToolId>(model.name, out var id) || !Enum.IsDefined(typeof(ToolId), id)
                    || id == ToolId.Guide || id.ToString() != model.name || !names.Add(model.name))
                    throw new InvalidDataException("Missing, unknown or duplicate toolbox icon name.");
                if (model.modelPath != Root + "/Models/" + model.name + ".fbx" || !File.Exists(model.modelPath))
                    throw new InvalidDataException(model.name + ": missing FBX in the dedicated toolbox icon folder.");
                if (model.units != "normalized icon units")
                    throw new InvalidDataException(model.name + ": expected normalized icon units.");
                if (model.triangles <= 0 || model.triangles > TriangleBudget)
                    throw new InvalidDataException(model.name + ": outside the 4,000 triangle per-icon art budget.");
                var min = Point(model.boundsMin);
                var max = Point(model.boundsMax);
                if (max.x <= min.x || max.y <= min.y || max.z <= min.z)
                    throw new InvalidDataException(model.name + ": invalid source geometry bounds.");
            }
            names.Clear();
            foreach (var color in manifest.materials)
            {
                if (color == null || string.IsNullOrEmpty(color.name) || !color.name.StartsWith(MaterialPrefix, StringComparison.Ordinal)
                    || color.name.IndexOf('/') >= 0 || color.name.IndexOf('\\') >= 0 || !names.Add(color.name)
                    || color.color == null || (color.color.Length != 3 && color.color.Length != 4)
                    || color.color.Any(value => !Finite(value) || value < 0f || value > 1f))
                    throw new InvalidDataException("Toolbox icon materials require unique ToolboxIcon_ names and normalized sRGB colors.");
            }
            return manifest;
        }

        [MenuItem("DrMole/Toolbox Icon Art/Build assets")]
        public static void Build()
        {
            var manifest = ReadManifest();
            Directory.CreateDirectory(Root + "/Materials");
            Directory.CreateDirectory(Root + "/Prefabs");
            Directory.CreateDirectory(Evidence);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var shader = Shader.Find(LitShader);
            if (shader == null) throw new InvalidOperationException("Missing URP Lit shader.");
            foreach (var color in manifest.materials)
            {
                string path = Root + "/Materials/" + color.name + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
                material.shader = shader;
                material.SetColor("_BaseColor", new Color(color.color[0], color.color[1], color.color[2], color.color.Length == 4 ? color.color[3] : 1f));
                material.SetFloat("_Smoothness", .12f);
                material.SetFloat("_Metallic", 0f);
                material.enableInstancing = true;
                EditorUtility.SetDirty(material);
            }
            foreach (var model in manifest.models) Import(model, manifest.materials);
            var report = new List<string> { "Dedicated toolbox icon validation", "Unity " + UnityEngine.Application.unityVersion, "" };
            foreach (var model in manifest.models) report.Add(BuildPrefab(model));
            BuildRuntimeCatalog();
            AssetDatabase.SaveAssets();
            File.WriteAllLines(Evidence + "/asset-validation.txt", report);
            Debug.Log("[DrMole] Toolbox icons: nine static cosmetic prefabs and runtime catalog generated.");
        }

        [MenuItem("DrMole/Toolbox Icon Art/Build runtime catalog")]
        public static void BuildRuntimeCatalog()
        {
            var manifest = ReadManifest();
            var names = manifest.models.Select(model => model.name).ToArray();
            var prefabs = manifest.models.Select(model =>
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(model.name));
                if (prefab == null) throw new InvalidDataException("Missing toolbox icon prefab: " + model.name);
                ValidateCosmetic(prefab, model.name);
                ValidateTriangles(prefab, model);
                return prefab;
            }).ToArray();
            Directory.CreateDirectory("Assets/DrMole/Resources");
            var catalog = AssetDatabase.LoadAssetAtPath<ToolboxIconAssets>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<ToolboxIconAssets>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            catalog.Configure(names, prefabs);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log("[DrMole] Runtime toolbox icon catalog: nine models included for PICO and Quest; Dr. Mole is separate.");
        }

        static string PrefabPath(string name) => Root + "/Prefabs/ToolboxIcon_" + name + ".prefab";

        static void Import(Model model, Palette[] palette)
        {
            var importer = AssetImporter.GetAtPath(model.modelPath) as ModelImporter;
            if (importer == null) throw new FileNotFoundException("Missing exported toolbox icon", model.modelPath);
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.isReadable = false;
            importer.addCollider = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            foreach (var color in palette)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), color.name),
                    AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/" + color.name + ".mat"));
            importer.SaveAndReimport();
        }

        static string BuildPrefab(Model model)
        {
            var root = new GameObject("ToolboxIcon_" + model.name);
            try
            {
                var wrapper = new GameObject("Authored Geometry").transform;
                wrapper.SetParent(root.transform, false);
                // The proven Blender FBX conversion, checked by exported axis probes.
                wrapper.localRotation = Quaternion.Euler(0, 180, 0);
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(model.modelPath);
                if (source == null) throw new InvalidDataException("Could not load toolbox icon model: " + model.name);
                var art = (GameObject)PrefabUtility.InstantiatePrefab(source);
                art.transform.SetParent(wrapper, false);
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }
                ValidateAxes(root);
                ValidateCosmetic(root, model.name);
                var bounds = GeometryBounds(root);
                var expectedMin = Point(model.boundsMin);
                var expectedMax = Point(model.boundsMax);
                if ((bounds.min - expectedMin).magnitude > .001f || (bounds.max - expectedMax).magnitude > .001f)
                    throw new InvalidDataException(model.name + ": normalized bounds differ from source. Actual " + bounds.min.ToString("F4")
                        + ".." + bounds.max.ToString("F4") + "; expected " + expectedMin.ToString("F4") + ".." + expectedMax.ToString("F4"));
                int triangles = ValidateTriangles(root, model);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(model.name));
                return model.name + ": PASSED; " + triangles + " triangles; bounds " + bounds.min.ToString("F4") + ".." + bounds.max.ToString("F4");
            }
            finally { Object.DestroyImmediate(root); }
        }

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        static Vector3 Point(float[] values)
        {
            if (values == null || values.Length != 3 || values.Any(value => !Finite(value)))
                throw new InvalidDataException("Missing or non-finite source icon bounds.");
            return new Vector3(values[0], values[1], values[2]);
        }

        static void ValidateAxes(GameObject root)
        {
            var transforms = root.GetComponentsInChildren<Transform>(true);
            string[] names = { "Origin", "AxisRight", "AxisUp", "AxisForward" };
            Vector3[] points = { Vector3.zero, Vector3.right * .1f, Vector3.up * .1f, Vector3.forward * .1f };
            for (int i = 0; i < names.Length; i++)
            {
                var marker = transforms.SingleOrDefault(t => t.name == names[i]);
                if (marker == null || Vector3.Distance(root.transform.InverseTransformPoint(marker.position), points[i]) > .0001f)
                    throw new InvalidDataException(root.name + ": source axis/origin mismatch at " + names[i]);
            }
        }

        static Bounds GeometryBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        static int ValidateTriangles(GameObject root, Model model)
        {
            int triangles = 0;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) throw new InvalidDataException(model.name + ": missing icon mesh.");
                for (int i = 0; i < filter.sharedMesh.subMeshCount; i++)
                {
                    if (filter.sharedMesh.GetTopology(i) != MeshTopology.Triangles)
                        throw new InvalidDataException(model.name + ": icon geometry must be triangulated.");
                    triangles += (int)filter.sharedMesh.GetIndexCount(i) / 3;
                }
            }
            if (triangles <= 0 || triangles > TriangleBudget || triangles != model.triangles)
                throw new InvalidDataException(model.name + ": imported triangle count differs from source or exceeds 4,000.");
            return triangles;
        }

        static void ValidateCosmetic(GameObject root, string name)
        {
            foreach (var component in root.GetComponentsInChildren<Component>(true))
                if (!(component is Transform) && !(component is MeshFilter) && !(component is MeshRenderer))
                    throw new InvalidDataException(name + ": only static transforms, mesh filters and mesh renderers are allowed.");
            var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.Length == 0) throw new InvalidDataException(name + ": no authored icon geometry.");
            foreach (var renderer in renderers)
            {
                if (renderer.sharedMaterials.Length == 0 || renderer.sharedMaterials.Any(material => material == null || material.shader == null
                    || material.shader.name != LitShader || !AssetDatabase.GetAssetPath(material).StartsWith(Root + "/Materials/" + MaterialPrefix, StringComparison.Ordinal)))
                    throw new InvalidDataException(name + ": missing dedicated URP icon palette material.");
                if (renderer.shadowCastingMode != ShadowCastingMode.Off || renderer.receiveShadows)
                    throw new InvalidDataException(name + ": cosmetic inventory icons must not cast or receive shadows.");
            }
        }
    }
}
