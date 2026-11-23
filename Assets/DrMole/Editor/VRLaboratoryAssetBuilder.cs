using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DrMole.Editor
{
    // Explicit Editor entry point. Importing this script does not copy or generate any art.
    public static class VRLaboratoryAssetBuilder
    {
        public const string Root = "Assets/DrMole/Art/VRLaboratory";
        const string ExportRoot = "ArtSource/VRLaboratory/UnityExport";
        const string Evidence = "artifacts/vr-laboratory/asset-import-validation.json";
        const string ShaderName = "DrMole/Laboratory";
        const float BoundsTolerance = 0.001f;

        [Serializable] public sealed class StaticManifest
        {
            public int schemaVersion, staticComponentCount, expectedStaticComponentCount;
            public StaticModel[] models;
        }
        [Serializable] public sealed class StaticModel
        {
            public string id, sourceId, title, modelPath, exportSha256, units;
            public string materialClass, materialName, texturePath, textureSha256;
            public int triangles, distinctColorCount;
            public float[] boundsMin, boundsMax, unityWrapperEuler;
            public AxisProbe[] axisProbes;
            public ColorSample[] expectedColorSamples;
            public Check roundtripValidation;
        }
        [Serializable] public sealed class Check { public string status; }
        [Serializable] public sealed class AxisProbe { public string name; public float[] position; }
        [Serializable] public sealed class ColorSample { public float[] rgba; }
        [Serializable] public sealed class CritterManifest
        {
            public int version, fps;
            public float unityWrapperYDegrees;
            public CritterAxes axisProbes;
            public Critter[] critters;
        }
        [Serializable] public sealed class CritterAxes
        {
            public float[] AxisOrigin, AxisRight, AxisUp, AxisForward;
            public AxisProbe[] ToArray() => new[] {
                new AxisProbe { name = "AxisOrigin", position = AxisOrigin },
                new AxisProbe { name = "AxisRight", position = AxisRight },
                new AxisProbe { name = "AxisUp", position = AxisUp },
                new AxisProbe { name = "AxisForward", position = AxisForward } };
        }
        [Serializable] public sealed class Critter
        {
            public string imageId, modelPath, modelSha256, texturePath, textureSha256, materialName, defaultPoseClip;
            public bool textureSrgb;
            public int triangles, meshCount, boneCount, maxWeightsPerVertex;
            public float heightMeters;
            public BoundsRecord bounds, animatedBounds;
            public Clip[] clips;
        }
        [Serializable] public sealed class BoundsRecord { public float[] min, max, size; }
        [Serializable] public sealed class Clip
        {
            public string name;
            public float firstFrame, lastFrame, duration;
            public bool loop;
        }
        sealed class Source
        {
            public string id, sourceId, modelSource, modelHash, materialName, textureSource, textureHash;
            public Vector3 min, max;
            public int triangles;
            public AxisProbe[] axes;
            public StaticModel solid;
            public Critter critter;
            public string ModelPath => Root + "/Models/" + id + ".fbx";
            public string TexturePath => Root + "/Textures/" + id + "_BaseColor.png";
            public bool IsWindow => solid != null && solid.materialClass == "window";
        }
        [Serializable] public sealed class ImportReport
        {
            public string status, unityVersion, utc, staticManifestSha256, critterManifestSha256;
            public string deviceValidation = "NOT_RUN: Editor import measurements do not establish PICO or Quest performance.";
            public string sceneAssembly = "NOT_RUN_BY_ASSET_BUILDER: component prefabs only; no Resources catalog.";
            public string error;
            public ImportRecord[] assets;
        }
        [Serializable] public sealed class ImportRecord
        {
            public string imageId, sourceId, modelPath, modelSha256, prefabPath, vertexColorFormat;
            public string materialPath, texturePath, textureFormat, defaultPoseClip;
            public int triangles, vertexCount, submeshes, materialSlots, meshCount, vertexColorCount;
            public int uv2Count, distinctImportedColors, expectedDistinctColors, boneCount, maximumBoneWeights;
            public int textureWidth, textureHeight, textureMips;
            public float boundsMaximumError, colorSampleMaximumError;
            public bool readableForEditorAssembly, generatedLightmapUV, textureSrgb;
            public BoundsRecord bounds;
            public CullingCheck culling;
            public AxisProbe[] actualAxisProbes;
            public string[] clips;
        }
        [Serializable] public sealed class CullingCheck
        {
            public string referenceBone;
            public int evaluatedPoseFrames;
            public float maximumVertexOutsideMeters;
        }

        [MenuItem("DrMole/VR Laboratory/Build component assets")]
        public static void Build() => BuildComponents(false);

        [MenuItem("DrMole/VR Laboratory/Build researcher performers")]
        public static void BuildResearcherPerformers() => BuildComponents(true);

        static void BuildComponents(bool researchersOnly)
        {
            var records = new List<ImportRecord>();
            var report = new ImportReport { status = "FAILED", unityVersion = UnityEngine.Application.unityVersion,
                utc = DateTime.UtcNow.ToString("o") };
            try
            {
                var sources = ReadSources();
                if (researchersOnly) sources = sources.Where(s => s.critter != null).ToList();
                report.staticManifestSha256 = Hash(ExportRoot + "/manifest.json");
                report.critterManifestSha256 = Hash(ExportRoot + "/Critters/manifest.json");
                var shader = Shader.Find(ShaderName);
                Require(shader != null, "Missing shader " + ShaderName + ". Build the laboratory shader first.");
                // Preflight every source before modifying the AssetDatabase.
                foreach (var source in sources)
                {
                    VerifyHash(source.modelSource, source.modelHash);
                    if (!string.IsNullOrEmpty(source.textureSource)) VerifyHash(source.textureSource, source.textureHash);
                }
                foreach (string folder in new[] { "Models", "Textures", "Materials", "Prefabs" })
                    Directory.CreateDirectory(Root + "/" + folder);
                foreach (var source in sources)
                {
                    CopyIfChanged(source.modelSource, source.ModelPath);
                    VerifyHash(source.ModelPath, source.modelHash);
                    if (!string.IsNullOrEmpty(source.textureSource))
                    { CopyIfChanged(source.textureSource, source.TexturePath); VerifyHash(source.TexturePath, source.textureHash); }
                }
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                var environment = researchersOnly ? null : Material("Environment", shader, null, true, 0);
                foreach (var source in sources)
                {
                    Texture2D texture = null;
                    if (!string.IsNullOrEmpty(source.textureSource)) texture = ImportTexture(source);
                    var material = source.critter != null
                        ? Material(source.id, shader, texture, false, 0)
                        : source.IsWindow ? Material("WindowBackdrop", shader, texture, false, 0.45f) : environment;
                    ImportModel(source, material);
                    records.Add(BuildPrefab(source, material, texture));
                }
                AssetDatabase.SaveAssets();
                Require(records.Count == (researchersOnly ? 3 : 62), "Incomplete component prefab validation.");
                report.status = "PASSED";
                Debug.Log($"[DrMole] VR laboratory validated {records.Count} component prefabs.");
            }
            catch (Exception error) { report.error = error.ToString(); throw; }
            finally
            {
                report.assets = records.ToArray();
                Directory.CreateDirectory(Path.GetDirectoryName(Evidence));
                var destination = researchersOnly ? "artifacts/vr-laboratory/researcher-import-validation.json" : Evidence;
                File.WriteAllText(destination, JsonUtility.ToJson(report, true) + "\n");
            }
        }

        public static GameObject LoadPrefab(string id)
        {
            ValidateId(id);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/" + id + ".prefab");
            if (prefab == null) throw new FileNotFoundException("Missing VR laboratory component. Run VRLaboratoryAssetBuilder.Build first.", id);
            return prefab;
        }

        static List<Source> ReadSources()
        {
            var manifest = JsonUtility.FromJson<StaticManifest>(File.ReadAllText(ExportRoot + "/manifest.json"));
            var critters = JsonUtility.FromJson<CritterManifest>(File.ReadAllText(ExportRoot + "/Critters/manifest.json"));
            Require(manifest != null && manifest.schemaVersion == 1 && manifest.models != null && manifest.models.Length == 59
                && manifest.staticComponentCount == 59 && manifest.expectedStaticComponentCount == 59, "Expected the complete version 1 static export manifest (59 components).");
            Require(critters != null && critters.version == 1 && critters.fps == 24 && critters.critters != null
                && critters.critters.Length == 3 && Mathf.Abs(critters.unityWrapperYDegrees - 180) < 0.0001f
                && critters.axisProbes != null, "Expected the three version 1, 24 fps critter exports and their axis probes.");
            var sources = new List<Source>();
            foreach (var model in manifest.models)
            {
                Require(model != null && model.units == "meters" && model.triangles > 0 && model.roundtripValidation?.status == "PASS",
                    "Static export is missing successful roundtrip evidence.");
                Require(model.materialClass == "environment" || (model.materialClass == "window" && model.id == "A08"),
                    model.id + ": unsupported material class.");
                Require((Point(model.unityWrapperEuler) - new Vector3(0, 180, 0)).sqrMagnitude < 0.000001f,
                    model.id + ": unexpected FBX orientation wrapper.");
                Require(model.materialClass == "window" || (model.expectedColorSamples != null && model.expectedColorSamples.Length > 0),
                    model.id + ": missing linear vertex-color samples.");
                Require(!string.IsNullOrEmpty(model.sourceId) && !string.IsNullOrEmpty(model.materialName), model.id + ": missing source/material identity.");
                var source = new Source { id = model.id, sourceId = model.sourceId, solid = model,
                    modelSource = SourcePath(ExportRoot, model.modelPath), modelHash = model.exportSha256,
                    materialName = model.materialName, triangles = model.triangles, min = Point(model.boundsMin), max = Point(model.boundsMax), axes = model.axisProbes };
                if (!string.IsNullOrEmpty(model.texturePath))
                { source.textureSource = SourcePath(ExportRoot, model.texturePath); source.textureHash = model.textureSha256; }
                Require(source.IsWindow == !string.IsNullOrEmpty(source.textureSource), model.id + ": unexpected texture dependency.");
                sources.Add(source);
            }
            foreach (var critter in critters.critters)
            {
                Require(critter != null && new[] { "C01", "C02", "C03" }.Contains(critter.imageId) && critter.textureSrgb
                    && critter.meshCount == 1 && critter.triangles > 0 && critter.boneCount > 0 && critter.maxWeightsPerVertex > 0
                    && critter.maxWeightsPerVertex <= 4 && critter.bounds != null && critter.animatedBounds != null && critter.clips != null && critter.clips.Length > 1,
                    "Incomplete critter rig, bounds, texture, or animation manifest.");
                Require(critter.clips.All(c => c != null && !string.IsNullOrEmpty(c.name))
                    && critter.clips.Select(c => c.name).Distinct().Count() == critter.clips.Length
                    && critter.defaultPoseClip == "WorkingRest" && critter.clips.Any(c => c.name == critter.defaultPoseClip && !c.loop),
                    critter.imageId + ": every activity must have its own clip alongside WorkingRest.");
                foreach (var clip in critter.clips)
                    Require(clip.lastFrame > clip.firstFrame && clip.duration > 0 && Finite(clip.duration), critter.imageId + ": invalid clip range.");
                sources.Add(new Source { id = critter.imageId, sourceId = critter.imageId, critter = critter,
                    modelSource = RepositorySource(critter.modelPath), modelHash = critter.modelSha256,
                    textureSource = RepositorySource(critter.texturePath), textureHash = critter.textureSha256,
                    materialName = critter.materialName, triangles = critter.triangles,
                    min = Point(critter.bounds.min), max = Point(critter.bounds.max), axes = critters.axisProbes.ToArray() });
            }
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var source in sources)
            {
                ValidateId(source.id); Require(ids.Add(source.id), "Duplicate component ID " + source.id);
                Require(source.modelSource.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase), source.id + ": expected an FBX export.");
                Require(source.axes != null && source.axes.Length == 4 && source.axes.Select(a => a.name).Distinct().Count() == 4,
                    source.id + ": expected four distinct axis probes.");
                foreach (var axis in source.axes) Point(axis.position);
                Require(source.max.x >= source.min.x && source.max.y > source.min.y && source.max.z >= source.min.z,
                    source.id + ": invalid bounds.");
            }
            return sources;
        }

        static Texture2D ImportTexture(Source source)
        {
            var importer = AssetImporter.GetAtPath(source.TexturePath) as TextureImporter;
            Require(importer != null, source.id + ": texture importer unavailable.");
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.alphaIsTransparency = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = true;
            importer.isReadable = false;
            importer.maxTextureSize = 512;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(source.TexturePath);
            Require(texture != null && texture.width <= 512 && texture.height <= 512, source.id + ": texture exceeds 512 px.");
            if (source.critter != null) Require(texture.width == 512 && texture.height == 512, source.id + ": expected a 512 x 512 critter texture.");
            return texture;
        }

        static Material Material(string name, Shader shader, Texture2D texture, bool vertexColors, float emission)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
            material.shader = shader;
            foreach (string property in new[] { "_BaseMap", "_BaseColor", "_UseVertexColor", "_Emission", "_HazeColor", "_HazeStart", "_HazeRange", "_HazeStrength" })
                Require(material.HasProperty(property), ShaderName + " is missing " + property);
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_UseVertexColor", vertexColors ? 1 : 0);
            material.SetFloat("_Emission", emission);
            material.SetColor("_HazeColor", new Color(0.68f, 0.77f, 0.79f, 1));
            material.SetFloat("_HazeStart", 2);
            material.SetFloat("_HazeRange", 4);
            material.SetFloat("_HazeStrength", 0.06f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        static void ImportModel(Source source, Material material)
        {
            var importer = AssetImporter.GetAtPath(source.ModelPath) as ModelImporter;
            Require(importer != null, source.id + ": model importer unavailable.");
            importer.globalScale = 1;
            importer.useFileScale = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importAnimation = source.critter != null;
            importer.animationType = source.critter != null ? ModelImporterAnimationType.Legacy : ModelImporterAnimationType.None;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.isReadable = true; // Editor assembly combines these meshes; final runtime meshes are separate assets.
            importer.addCollider = false;
            importer.generateSecondaryUV = source.critter == null;
            importer.optimizeGameObjects = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), source.materialName), material);
            importer.userData = "VRLaboratory component=" + source.id + "; source=" + source.sourceId + "; sha256=" + source.modelHash;
            if (source.critter != null)
            { importer.animationCompression = ModelImporterAnimationCompression.Off; importer.resampleCurves = true; }
            importer.SaveAndReimport();
            if (source.critter == null) return;
            var takes = importer.defaultClipAnimations;
            Require(takes.Length == 1, source.id + ": expected one continuous authored FBX animation take.");
            importer.clipAnimations = source.critter.clips.Select(clip => new ModelImporterClipAnimation {
                name = clip.name, takeName = takes[0].takeName, firstFrame = clip.firstFrame, lastFrame = clip.lastFrame,
                loopTime = clip.loop, loopPose = false, wrapMode = clip.loop ? WrapMode.Loop : WrapMode.Once,
                keepOriginalOrientation = true, keepOriginalPositionY = true, keepOriginalPositionXZ = true,
                lockRootRotation = false, lockRootHeightY = false, lockRootPositionXZ = false }).ToArray();
            importer.SaveAndReimport();
        }

        static ImportRecord BuildPrefab(Source source, Material material, Texture2D texture)
        {
            var root = new GameObject("VRLab_" + source.id);
            Mesh baked = null;
            try
            {
                var wrapper = new GameObject("Source_" + source.sourceId + "_AuthoredGeometry").transform;
                wrapper.SetParent(root.transform, false);
                wrapper.localRotation = Quaternion.Euler(0, 180, 0);
                var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(source.ModelPath);
                Require(modelAsset != null, source.id + ": imported model asset unavailable.");
                var art = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
                art.transform.SetParent(wrapper, false);
                art.name = "Model";
                var clips = source.critter != null ? ConfigureAnimation(art, source) : Array.Empty<string>();
                Require(root.GetComponentsInChildren<Collider>(true).Length == 0 && root.GetComponentsInChildren<Rigidbody>(true).Length == 0
                    && root.GetComponentsInChildren<MonoBehaviour>(true).Length == 0 && root.GetComponentsInChildren<Animator>(true).Length == 0,
                    source.id + ": cosmetic source must not introduce physics, scripts, or an Animator.");
                var renderers = root.GetComponentsInChildren<Renderer>(true);
                Require(renderers.Length == 1, source.id + ": expected one renderer.");
                var renderer = renderers[0];
                Require(renderer.sharedMaterials.Length == 1 && renderer.sharedMaterial == material, source.id + ": material remapping did not resolve exactly one shared material.");
                Mesh mesh;
                var skinned = renderer as SkinnedMeshRenderer;
                if (source.critter != null)
                {
                    Require(skinned != null && skinned.sharedMesh != null, source.id + ": missing skinned mesh.");
                    mesh = skinned.sharedMesh;
                    Require(skinned.bones.Length == source.critter.boneCount && skinned.bones.All(b => b != null), source.id + ": imported bone count differs from export.");
                    baked = new Mesh(); skinned.BakeMesh(baked);
                }
                else
                {
                    var filter = renderer.GetComponent<MeshFilter>();
                    Require(renderer is MeshRenderer && filter != null && filter.sharedMesh != null, source.id + ": missing static mesh.");
                    mesh = filter.sharedMesh;
                }
                Require(mesh.isReadable && mesh.subMeshCount == 1 && mesh.GetTopology(0) == MeshTopology.Triangles,
                    source.id + ": expected one readable triangle submesh.");
                Require(mesh.GetIndexCount(0) % 3 == 0 && mesh.GetIndexCount(0) / 3 == (uint)source.triangles,
                    source.id + ": triangle count differs from the approved export.");
                var bounds = MeshBounds(root.transform, renderer.transform, baked != null ? baked : mesh);
                float boundsError = Mathf.Max(MaximumDifference(bounds.min, source.min), MaximumDifference(bounds.max, source.max));
                Require(boundsError <= BoundsTolerance, source.id + ": metric bounds differ from export by " + boundsError.ToString("F6") + " m.");
                var actualAxes = ValidateAxes(root, source);
                var colors = mesh.colors;
                string colorFormat = mesh.HasVertexAttribute(VertexAttribute.Color) ? mesh.GetVertexAttributeFormat(VertexAttribute.Color).ToString() : "Absent";
                float colorError = ValidateColors(source, colors, mesh.vertexCount, colorFormat);
                var uv2 = mesh.uv2;
                if (source.critter == null)
                    Require(uv2.Length == mesh.vertexCount && uv2.All(v => Finite(v.x) && Finite(v.y)) && uv2.Any(v => v.sqrMagnitude > 0.000001f),
                        source.id + ": generated lightmap UVs are missing or invalid.");
                int maxWeights = 0;
                if (source.critter != null)
                {
                    var weights = mesh.boneWeights;
                    Require(weights.Length == mesh.vertexCount, source.id + ": missing skin weights.");
                    foreach (var w in weights)
                    {
                        int count = (w.weight0 > 0 ? 1 : 0) + (w.weight1 > 0 ? 1 : 0) + (w.weight2 > 0 ? 1 : 0) + (w.weight3 > 0 ? 1 : 0);
                        Require(count > 0 && Mathf.Abs(w.weight0 + w.weight1 + w.weight2 + w.weight3 - 1) < 0.001f, source.id + ": invalid skin weights.");
                        maxWeights = Mathf.Max(maxWeights, count);
                    }
                    Require(maxWeights <= source.critter.maxWeightsPerVertex, source.id + ": unexpected skin influence count.");
                    SetAnimatedBounds(skinned, root.transform, art.GetComponent<Animation>(), source.critter);
                }
                string prefabPath = Root + "/Prefabs/" + source.id + ".prefab";
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Require(prefab != null, source.id + ": prefab save failed.");
                AssetDatabase.SetLabels(prefab, new[] { "VRLaboratory", "Component_" + source.id, "Source_" + source.sourceId });
                return new ImportRecord { imageId = source.id, sourceId = source.sourceId, modelPath = source.ModelPath,
                    modelSha256 = Hash(source.ModelPath), prefabPath = prefabPath, triangles = source.triangles,
                    meshCount = 1, vertexCount = mesh.vertexCount, submeshes = 1, materialSlots = 1,
                    materialPath = AssetDatabase.GetAssetPath(material), bounds = RecordBounds(bounds), boundsMaximumError = boundsError,
                    actualAxisProbes = actualAxes, vertexColorCount = colors.Length, vertexColorFormat = colorFormat,
                    distinctImportedColors = colors.Select(c => c.ToString("F5")).Distinct().Count(),
                    expectedDistinctColors = source.solid?.distinctColorCount ?? 0, colorSampleMaximumError = colorError,
                    readableForEditorAssembly = mesh.isReadable, generatedLightmapUV = source.critter == null, uv2Count = uv2.Length,
                    boneCount = skinned != null ? skinned.bones.Length : 0, maximumBoneWeights = maxWeights,
                    texturePath = texture != null ? source.TexturePath : "", textureWidth = texture != null ? texture.width : 0,
                    textureHeight = texture != null ? texture.height : 0, textureMips = texture != null ? texture.mipmapCount : 0,
                    textureFormat = texture != null ? texture.graphicsFormat.ToString() : "None", textureSrgb = texture != null,
                    defaultPoseClip = source.critter?.defaultPoseClip ?? "", clips = clips,
                    culling = skinned != null ? ValidateSavedCulling(prefab, source) : null };
            }
            finally { if (baked != null) Object.DestroyImmediate(baked); Object.DestroyImmediate(root); }
        }

        static string[] ConfigureAnimation(GameObject art, Source source)
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(source.ModelPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal)).ToArray();
            Require(clips.Length == source.critter.clips.Length, source.id + ": unexpected imported animation clips.");
            foreach (var animation in art.GetComponentsInChildren<Animation>(true)) Object.DestroyImmediate(animation);
            var player = art.AddComponent<Animation>();
            foreach (var description in source.critter.clips)
            {
                var clip = clips.SingleOrDefault(c => c.name == description.name);
                Require(clip != null && clip.legacy && Mathf.Abs(clip.length - description.duration) <= 1.1f / 24,
                    source.id + ": missing, non-Legacy, or incorrect-duration clip " + description.name);
                player.AddClip(clip, description.name);
                player[description.name].wrapMode = description.loop ? WrapMode.Loop : WrapMode.Once;
            }
            player.clip = clips.Single(c => c.name == source.critter.defaultPoseClip);
            player.playAutomatically = false;
            player.cullingType = AnimationCullingType.BasedOnRenderers;
            clips.Single(c => c.name == source.critter.defaultPoseClip).SampleAnimation(art, 0);
            return clips.Select(c => c.name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        }

        static AxisProbe[] ValidateAxes(GameObject root, Source source)
        {
            var transforms = root.GetComponentsInChildren<Transform>(true);
            return source.axes.Select(expected => {
                var matches = transforms.Where(t => t.name == expected.name).ToArray();
                Require(matches.Length == 1, source.id + ": missing or ambiguous axis probe " + expected.name);
                var actual = root.transform.InverseTransformPoint(matches[0].position);
                Require(Vector3.Distance(actual, Point(expected.position)) <= 0.0001f, source.id + ": FBX axis/scale mismatch at " + expected.name);
                return new AxisProbe { name = expected.name, position = Components(actual) };
            }).ToArray();
        }

        static float ValidateColors(Source source, Color[] actual, int vertexCount, string format)
        {
            if (source.solid == null || source.IsWindow) return 0;
            Require(actual.Length == vertexCount, source.id + ": missing per-vertex linear colors.");
            float maximumError = 0;
            foreach (var sample in source.solid.expectedColorSamples)
            {
                Require(sample.rgba != null && sample.rgba.Length == 4 && sample.rgba.All(Finite), source.id + ": invalid expected color sample.");
                float closest = float.PositiveInfinity;
                foreach (var color in actual)
                    closest = Mathf.Min(closest, Mathf.Max(Mathf.Abs(color.r - sample.rgba[0]), Mathf.Abs(color.g - sample.rgba[1]),
                        Mathf.Abs(color.b - sample.rgba[2]), Mathf.Abs(color.a - sample.rgba[3])));
                maximumError = Mathf.Max(maximumError, closest);
            }
            float tolerance = format == "UNorm8" ? 1f / 255 + 0.00001f : 0.0006f;
            Require(Finite(maximumError) && maximumError <= tolerance,
                source.id + ": imported colors differ from linear export samples (possible extra gamma conversion); error " + maximumError);
            return maximumError;
        }

        static Bounds MeshBounds(Transform root, Transform renderer, Mesh mesh)
        {
            var vertices = mesh.vertices; Require(vertices.Length > 0, "Mesh has no vertices.");
            var matrix = root.worldToLocalMatrix * renderer.localToWorldMatrix;
            var bounds = new Bounds(matrix.MultiplyPoint3x4(vertices[0]), Vector3.zero);
            foreach (var vertex in vertices)
            {
                var point = matrix.MultiplyPoint3x4(vertex);
                Require(Finite(point.x) && Finite(point.y) && Finite(point.z), "Mesh has non-finite geometry.");
                bounds.Encapsulate(point);
            }
            return bounds;
        }
        static BoundsRecord RecordBounds(Bounds b) => new BoundsRecord { min = Components(b.min), max = Components(b.max), size = Components(b.size) };
        static float[] Components(Vector3 v) => new[] { v.x, v.y, v.z };
        static float MaximumDifference(Vector3 a, Vector3 b) => Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y), Mathf.Abs(a.z - b.z));
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static Vector3 Point(float[] values)
        {
            Require(values != null && values.Length == 3 && values.All(Finite), "Expected a finite three-component source vector.");
            return new Vector3(values[0], values[1], values[2]);
        }
        static void ValidateId(string id) => Require(!string.IsNullOrEmpty(id) && id.All(c => char.IsLetterOrDigit(c) || c == '-' || c == '_'), "Invalid component ID.");
        static void Require(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
        static string SourcePath(string root, string relative)
        {
            Require(!string.IsNullOrEmpty(relative) && !Path.IsPathRooted(relative), "Expected a relative exported source path.");
            string directory = Path.GetFullPath(root) + Path.DirectorySeparatorChar;
            string full = Path.GetFullPath(Path.Combine(root, relative));
            Require(full.StartsWith(directory, StringComparison.Ordinal), "Export source escapes its declared directory.");
            return full;
        }
        static void SampleResearcherFrames(Animation player, Critter critter, Action<AnimationClip, float> visit)
        {
            foreach (var description in critter.clips)
            {
                var clip = player.GetClip(description.name);
                int frames = Mathf.Max(1, Mathf.CeilToInt(clip.length * clip.frameRate));
                for (int frame = 0; frame <= frames; frame++)
                {
                    float time = Mathf.Min(frame / clip.frameRate, clip.length);
                    clip.SampleAnimation(player.gameObject, time);
                    visit(clip, time);
                }
            }
            player.GetClip(critter.defaultPoseClip).SampleAnimation(player.gameObject, 0);
        }

        static void SetAnimatedBounds(SkinnedMeshRenderer skin, Transform sourceRoot, Animation player, Critter critter)
        {
            // Unity attaches the skinned culling box to the root bone, which moves during the catch.
            var reference = skin.rootBone != null ? skin.rootBone : skin.transform;
            var min = Point(critter.animatedBounds.min) - Vector3.one * .005f;
            var max = Point(critter.animatedBounds.max) + Vector3.one * .005f;
            var corners = new Vector3[8];
            for (int i = 0; i < corners.Length; i++)
                corners[i] = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
            var bounds = new Bounds(reference.InverseTransformPoint(sourceRoot.TransformPoint(min)), Vector3.zero);
            SampleResearcherFrames(player, critter, (clip, time) =>
            {
                var toBone = reference.worldToLocalMatrix * sourceRoot.localToWorldMatrix;
                foreach (var corner in corners) bounds.Encapsulate(toBone.MultiplyPoint3x4(corner));
            });
            skin.localBounds = bounds;
        }

        static CullingCheck ValidateSavedCulling(GameObject prefab, Source source)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var baked = new Mesh();
            try
            {
                instance.transform.SetPositionAndRotation(new Vector3(1.5f, .24f, -.9f), Quaternion.Euler(0, 53, 0));
                instance.SetActive(true);
                var skin = instance.GetComponentInChildren<SkinnedMeshRenderer>();
                var player = instance.GetComponentInChildren<Animation>();
                Require(skin != null && player != null && skin.enabled && !skin.updateWhenOffscreen,
                    source.id + ": culling validation requires an active renderer with the saved local bounds.");
                var check = new CullingCheck { referenceBone = skin.rootBone != null ? skin.rootBone.name : skin.transform.name };
                var vertices = new List<Vector3>(skin.sharedMesh.vertexCount);
                SampleResearcherFrames(player, source.critter, (clip, time) =>
                {
                    skin.BakeMesh(baked);
                    baked.GetVertices(vertices);
                    var world = skin.transform.localToWorldMatrix;
                    var posed = new Bounds(world.MultiplyPoint3x4(vertices[0]), Vector3.zero);
                    foreach (var vertex in vertices) posed.Encapsulate(world.MultiplyPoint3x4(vertex));
                    var box = skin.bounds;
                    var outside = Vector3.Max(box.min - posed.min, posed.max - box.max);
                    float error = Mathf.Max(0, Mathf.Max(outside.x, Mathf.Max(outside.y, outside.z)));
                    Require(error <= BoundsTolerance,
                        $"{source.id}/{clip.name} at {time:F3}s: skin exceeds Unity world culling bounds by {error:F6} m. Posed {posed}, culling {box}.");
                    check.maximumVertexOutsideMeters = Mathf.Max(check.maximumVertexOutsideMeters, error);
                    check.evaluatedPoseFrames++;
                });
                return check;
            }
            finally { Object.DestroyImmediate(baked); Object.DestroyImmediate(instance); }
        }

        static string RepositorySource(string relative)
        {
            string full = SourcePath(".", relative);
            Require(full.StartsWith(Path.GetFullPath(ExportRoot + "/Critters") + Path.DirectorySeparatorChar, StringComparison.Ordinal),
                "Critter source must be inside its export directory.");
            return full;
        }
        static string Hash(string path)
        {
            using (var sha = SHA256.Create())
            using (var file = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
        }
        static void VerifyHash(string path, string expected)
        {
            Require(expected != null && expected.Length == 64 && string.Equals(Hash(path), expected, StringComparison.OrdinalIgnoreCase),
                "Missing or stale export hash: " + path);
        }
        static void CopyIfChanged(string source, string destination)
        {
            // Overwrite only file contents, never its existing .meta, to retain the AssetDatabase GUID.
            if (!File.Exists(destination) || Hash(source) != Hash(destination)) File.Copy(source, destination, true);
        }
    }
}
