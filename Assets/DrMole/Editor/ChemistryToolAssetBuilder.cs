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
    // Generate serialized assets through Unity, preserving source model IDs and the player's existing controls.
    public static class ChemistryToolAssetBuilder
    {
        public const string Root = "Assets/DrMole/Art/ChemistryTools";
        public const string ManifestPath = "ArtSource/ChemistryTools/manifest.json";
        const string CatalogPath = "Assets/DrMole/Resources/ChemistryToolAssets.asset";
        const string Evidence = "artifacts/chemistry-tools";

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
            if (!File.Exists(ManifestPath)) throw new FileNotFoundException("Run tools/art/chemistry_tools.py in Blender first.", ManifestPath);
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath));
            if (manifest?.models == null || manifest.models.Length < 15 || manifest.materials == null || manifest.materials.Length < 7)
                throw new InvalidDataException("Expected the complete chemistry tool library and its shared palettes.");
            return manifest;
        }

        [MenuItem("DrMole/Chemistry Tool Art/Build assets")]
        public static void Build()
        {
            var manifest = ReadManifest();
            Directory.CreateDirectory(Root + "/Materials");
            Directory.CreateDirectory(Root + "/Prefabs");
            Directory.CreateDirectory(Evidence);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("Missing URP Lit shader.");
            foreach (var color in manifest.materials)
            {
                string path = Root + "/Materials/" + color.name + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                // Existing Tool_* materials belong to the explicitly preserved bench and Guide.
                if (!color.name.StartsWith("VillageTool_", StringComparison.Ordinal) && material != null) continue;
                if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
                material.shader = shader;
                material.SetColor("_BaseColor", new Color(color.color[0], color.color[1], color.color[2], color.color[3]));
                material.SetFloat("_Smoothness", 0.12f);
                material.SetFloat("_Metallic", 0f);
                material.enableInstancing = true;
                EditorUtility.SetDirty(material);
            }
            foreach (var model in manifest.models)
                if (!Preserved(model.name)) Import(model, manifest.materials);
            var report = new List<string> { "Chemistry tool model validation", "Unity " + UnityEngine.Application.unityVersion, "" };
            foreach (var model in manifest.models)
            {
                if (Preserved(model.name))
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Tool_" + model.name + ".prefab");
                    if (prefab == null) throw new InvalidDataException("Protected original asset missing: " + model.name);
                    ValidateCosmetic(prefab, model.name);
                    report.Add(model.name + ": PRESERVED; original model, import settings, prefab and materials.");
                }
                else report.Add(BuildPrefab(model));
            }
            BuildRuntimeCatalog();
            AssetDatabase.SaveAssets();
            File.WriteAllLines(Evidence + "/asset-validation.txt", report);
            Debug.Log("[DrMole] Chemistry tool art: Village Lab models validated; original Guide, Grip and Workbench preserved.");
        }

        static bool Preserved(string name) => name == "Guide" || name == "Grip" || name == "Workbench";

        [MenuItem("DrMole/Chemistry Tool Art/Build runtime catalog")]
        public static void BuildRuntimeCatalog()
        {
            var manifest = ReadManifest();
            var names = manifest.models.Select(m => m.name).ToArray();
            var prefabs = names.Select(name =>
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Tool_" + name + ".prefab");
                if (prefab == null) throw new InvalidDataException("Missing chemistry tool prefab: " + name);
                ValidateCosmetic(prefab, name);
                return prefab;
            }).ToArray();
            var catalog = AssetDatabase.LoadAssetAtPath<ChemistryToolAssets>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<ChemistryToolAssets>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            catalog.Configure(names, prefabs);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log("[DrMole] Runtime chemistry tool catalog: " + names.Length + " models included for PICO and Quest.");
        }

        static void Import(Model model, Palette[] palette)
        {
            if (model.triangles <= 0 || model.triangles > 3000)
                throw new InvalidDataException(model.name + ": outside the 3,000 triangle per-model art budget.");
            var importer = AssetImporter.GetAtPath(model.modelPath) as ModelImporter;
            if (importer == null) throw new FileNotFoundException("Missing exported chemistry model", model.modelPath);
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
            var root = new GameObject("Tool_" + model.name);
            try
            {
                var wrapper = new GameObject("Authored Geometry").transform;
                wrapper.SetParent(root.transform, false);
                // Match the established Blender FBX conversion used by the bubble library.
                wrapper.localRotation = Quaternion.Euler(0, 180, 0);
                var art = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(model.modelPath));
                art.transform.SetParent(wrapper, false);
                ValidateAxes(root);
                ValidateCosmetic(root, model.name);
                var bounds = GeometryBounds(root);
                var expectedMin = Point(model.boundsMin);
                var expectedMax = Point(model.boundsMax);
                if ((bounds.min - expectedMin).magnitude > 0.001f || (bounds.max - expectedMax).magnitude > 0.001f)
                    throw new InvalidDataException(model.name + ": metric bounds do not match source. Actual " + bounds.min.ToString("F4") + ".." + bounds.max.ToString("F4")
                        + "; expected " + expectedMin.ToString("F4") + ".." + expectedMax.ToString("F4"));
                int triangles = 0;
                foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
                    for (int i = 0; i < filter.sharedMesh.subMeshCount; i++) triangles += (int)filter.sharedMesh.GetIndexCount(i) / 3;
                if (triangles != model.triangles) throw new InvalidDataException(model.name + ": imported triangle count differs from source.");
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
                {
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }
                PrefabUtility.SaveAsPrefabAsset(root, Root + "/Prefabs/Tool_" + model.name + ".prefab");
                return model.name + ": PASSED; " + triangles + " triangles; bounds " + bounds.min.ToString("F4") + ".." + bounds.max.ToString("F4");
            }
            finally { Object.DestroyImmediate(root); }
        }

        static Vector3 Point(float[] values)
        {
            if (values == null || values.Length != 3) throw new InvalidDataException("Missing source model bounds.");
            return new Vector3(values[0], values[1], values[2]);
        }

        static void ValidateAxes(GameObject root)
        {
            var transforms = root.GetComponentsInChildren<Transform>();
            string[] names = { "Origin", "AxisRight", "AxisUp", "AxisForward" };
            Vector3[] points = { Vector3.zero, Vector3.right * 0.1f, Vector3.up * 0.1f, Vector3.forward * 0.1f };
            for (int i = 0; i < names.Length; i++)
            {
                var marker = transforms.SingleOrDefault(t => t.name == names[i]);
                if (marker == null || Vector3.Distance(root.transform.InverseTransformPoint(marker.position), points[i]) > 0.0001f)
                    throw new InvalidDataException(root.name + ": source axis/origin mismatch at " + names[i] + (marker != null ? " actual " + marker.position.ToString("F4") : " (missing)"));
            }
        }

        static Bounds GeometryBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<MeshRenderer>();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        static void ValidateCosmetic(GameObject root, string name)
        {
            if (root.GetComponentsInChildren<Collider>(true).Length != 0 || root.GetComponentsInChildren<Rigidbody>(true).Length != 0
                || root.GetComponentsInChildren<MonoBehaviour>(true).Length != 0)
                throw new InvalidDataException(name + ": art must not own interaction or behavior components.");
            var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.Length == 0) throw new InvalidDataException(name + ": no authored geometry.");
            foreach (var renderer in renderers)
                if (renderer.sharedMaterials.Any(m => m == null || m.shader == null || m.shader.name != "Universal Render Pipeline/Lit"))
                    throw new InvalidDataException(name + ": missing URP palette material.");
        }
    }
}
