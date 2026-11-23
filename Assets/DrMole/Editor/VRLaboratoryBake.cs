using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using DrMole.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DrMole.Editor
{
    // Explicit two-step bake. Domain reloads retain the clean-scene restoration record.
    [InitializeOnLoad]
    public static class VRLaboratoryBake
    {
        const string ArtRoot = "Assets/DrMole/Art/VRLaboratory";
        public const string ScenePath = ArtRoot + "/Scenes/LaboratoryAuthoring.unity";
        public const string PrefabPath = "Assets/DrMole/Resources/VRLaboratoryRoom.prefab";
        const string SettingsPath = ArtRoot + "/Scenes/LaboratoryLighting.lighting";
        const string MainScene = "Assets/Scenes/LabMain.unity";
        const string Evidence = "artifacts/vr-laboratory/bake-validation.json";
        const string StateKey = "DrMole.VRLaboratory.BakeState";
        const string CompleteKey = "DrMole.VRLaboratory.BakeCompleted";
        const string BakeOnlyName = "[VR Laboratory] Bake Only";
        const long TextureBudget = 32L * 1024 * 1024;
        const float TexelsPerMeter = 24f;

        [Serializable] sealed class StoredScene { public string path; public bool loaded, active; }
        [Serializable] sealed class BakeState { public string startedUtc; public StoredScene[] previous; }
        [Serializable] sealed class TextureRecord
        {
            public string path, sha256, format;
            public int width, height, mipmaps;
            public long sourceFileBytes, estimatedBytes, editorResidentBytes;
            public bool lightmap;
        }
        [Serializable] sealed class ProbeRecord
        {
            public string rendererPath, coefficientsSha256;
            public Vector3 samplePosition;
            public float[] coefficients;
        }
        [Serializable] sealed class BakeReport
        {
            public string status, utc, unityVersion, startedUtc, error;
            public string scenePath, sceneSha256, prefabPath, prefabSha256, lightingDataPath, lightingDataSha256;
            public string settingsPath, settingsSha256;
            public int triangles, renderers, materialDrawSlots, lightmapCount, boundStaticRenderers, bakedProbeCount, probeBindings;
            public long estimatedTextureBytes;
            public TextureRecord[] textures;
            public ProbeRecord[] probes;
            public string[] enabledBuildScenes;
            public string lightmapper = "ProgressiveCPU", directionality = "NonDirectional";
            public int maximumAtlasSize = 1024, directSamples = 64, indirectSamples = 128, environmentSamples = 64, maximumBounces = 3;
            public float texelsPerMeter = TexelsPerMeter;
            public string textureEstimate = "Conservative single-copy mip-chain estimate: RGBAHalf for lightmaps, RGBA32 for other textures; Editor resident bytes also recorded. Not a device memory measurement.";
            public string deviceValidation = "NOT_RUN: baking and Editor budgets do not establish PICO or Quest frame time.";
        }

        static VRLaboratoryBake()
        {
            Lightmapping.bakeCompleted -= RecordCompletion;
            Lightmapping.bakeCompleted += RecordCompletion;
        }

        static void RecordCompletion()
        {
            if (!string.IsNullOrEmpty(SessionState.GetString(StateKey, "")))
                SessionState.SetBool(CompleteKey, true);
        }

        [MenuItem("DrMole/VR Laboratory/Begin isolated lighting bake")]
        public static void BeginBake()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Exit Play Mode before baking the laboratory.");
            Require(!Lightmapping.isRunning, "Another lighting bake is already running.");
            Require(string.IsNullOrEmpty(SessionState.GetString(StateKey, "")), "A laboratory bake is already pending. Finish it or use CancelBakeAndRestore first.");
            RequireCleanScenes();
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var state = new BakeState { startedUtc = DateTime.UtcNow.ToString("o"), previous = setup.Select(s =>
                new StoredScene { path = s.path, loaded = s.isLoaded, active = s.isActive }).ToArray() };
            SessionState.SetString(StateKey, JsonUtility.ToJson(state));
            SessionState.SetBool(CompleteKey, false);
            var report = NewReport(state, "PREPARING");
            try
            {
                Directory.CreateDirectory(ArtRoot + "/Scenes/BakeMeshes");
                Directory.CreateDirectory("Assets/DrMole/Resources");
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var room = VRLaboratorySceneBuilder.CreateRoom();
                Require(room != null && room.scene == scene, "CreateRoom must return a room in the current isolated scene.");
                room.SetActive(true);
                Require(room.GetComponent<LabEnvironment>() != null, "Room has no LabEnvironment owner.");
                var staticRoot = Child(room, "StaticBatches");
                var researchers = Child(room, "Researchers");
                var surround = Child(room, "BenchSurround");
                var worktop = Child(room, "FloatingWorktop");
                foreach (var benchAnchor in new[] { surround, worktop })
                {
                    benchAnchor.SetLocalPositionAndRotation(new Vector3(0, .9f, .5f), Quaternion.identity);
                    benchAnchor.gameObject.SetActive(true);
                }
                var key = RuntimeKey(room);
                key.enabled = false;
                foreach (var renderer in staticRoot.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Require(renderer.gameObject.activeInHierarchy, "A static batch is inactive: " + renderer.name);
                    GameObjectUtility.SetStaticEditorFlags(renderer.gameObject,
                        GameObjectUtility.GetStaticEditorFlags(renderer.gameObject) | StaticEditorFlags.ContributeGI);
                    renderer.receiveGI = ReceiveGI.Lightmaps;
                    renderer.scaleInLightmap = 1f;
                    renderer.shadowCastingMode = ShadowCastingMode.On;
                }
                var cast = researchers.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Require(cast.Length == 3, "Expected exactly three skinned laboratory researchers.");
                foreach (var animation in researchers.GetComponentsInChildren<Animation>(true))
                {
                    animation.Stop();
                    animation.playAutomatically = false;
                    var rest = animation.GetClip("WorkingRest");
                    Require(rest != null, "A researcher is missing WorkingRest.");
                    rest.SampleAnimation(animation.gameObject, 0);
                }
                var bakeOnly = new GameObject(BakeOnlyName);
                CreateBakeLights(bakeOnly.transform);
                CreateProbes(bakeOnly.transform, cast, surround, worktop);
                CreateGroundingProxies(bakeOnly.transform, cast);
                ConfigureSettings();
                // These settings belong only to the isolated authoring scene.
                RenderSettings.skybox = null;
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(.17f, .19f, .22f);
                RenderSettings.ambientIntensity = 1f;
                RenderSettings.reflectionIntensity = 0f;
                MeasureBudgets(room, Array.Empty<Texture2D>(), report);
                Require(EditorSceneManager.SaveScene(scene, ScenePath), "Could not save the laboratory authoring scene.");
                AssetDatabase.SaveAssets();
                // Old scene lighting must not satisfy FinishBake if this new bake fails.
                Lightmapping.Clear();
                Require(Lightmapping.BakeAsync(), "Unity could not start the Progressive CPU lighting bake.");
                report.status = "BAKING";
                WriteReport(report);
                Debug.Log("[DrMole] Laboratory bake started. Run FinishBake after Lightmapping.isRunning becomes false.");
            }
            catch (Exception error)
            {
                report.status = "FAILED_TO_START";
                report.error = error.ToString();
                WriteReport(report);
                RestorePrevious(state);
                throw;
            }
        }

        [MenuItem("DrMole/VR Laboratory/Finish lighting bake and save room")]
        public static void FinishBake()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Exit Play Mode before finishing the laboratory bake.");
            Require(!Lightmapping.isRunning, "The lighting bake is still running.");
            var state = ReadState();
            Require(SessionState.GetBool(CompleteKey, false), "This bake has not reported completion. A cancelled or interrupted bake cannot publish the room.");
            var scene = SceneManager.GetActiveScene();
            Require(scene.path == ScenePath, "Keep LaboratoryAuthoring as the active scene until FinishBake completes.");
            Require(SceneManager.sceneCount == 1, "Close any extra scenes before FinishBake so their unsaved work cannot be replaced.");
            var report = NewReport(state, "VALIDATING");
            try
            {
                var room = scene.GetRootGameObjects().Single(g => g.GetComponent<LabEnvironment>() != null);
                var owner = room.GetComponent<LabEnvironment>();
                var maps = LightmapSettings.lightmaps;
                Require(maps != null && maps.Length > 0, "The completed bake produced no lightmaps.");
                Require(LightmapSettings.lightmapsMode == LightmapsMode.NonDirectional, "The laboratory budget requires non-directional lightmaps.");
                foreach (var map in maps)
                {
                    Require(map.lightmapColor != null && AssetDatabase.Contains(map.lightmapColor), "A baked color map is missing or not persistent.");
                    Require(map.lightmapColor.width <= 1024 && map.lightmapColor.height <= 1024, "A lightmap exceeds the 1024 atlas limit.");
                    Require(map.lightmapDir == null && map.shadowMask == null, "Unexpected directional or shadowmask texture in a non-directional baked room.");
                }
                var statics = Child(room, "StaticBatches").GetComponentsInChildren<MeshRenderer>(true);
                Require(statics.Length > 0, "The room has no static batches to bind.");
                foreach (var renderer in statics)
                {
                    Require(renderer.lightmapIndex >= 0 && renderer.lightmapIndex < maps.Length,
                        "No valid baked atlas binding for " + renderer.name + ".");
                    var st = renderer.lightmapScaleOffset;
                    Require(Finite(st.x) && Finite(st.y) && Finite(st.z) && Finite(st.w) && st.x > 0 && st.y > 0,
                        "Invalid lightmap scale/offset for " + renderer.name + ".");
                }
                Require(LightmapSettings.lightProbes != null && LightmapSettings.lightProbes.count > 0, "The bake produced no light probes.");
                report.bakedProbeCount = LightmapSettings.lightProbes.count;
                report.lightingDataPath = AssetDatabase.GetAssetPath(Lightmapping.lightingDataAsset);
                Require(!string.IsNullOrEmpty(report.lightingDataPath) && File.Exists(report.lightingDataPath),
                    "The bake has no persistent LightingData asset.");
                RequireStartupScene();
                LightProbes.Tetrahedralize();
                var dynamicRenderers = Child(room, "Researchers").GetComponentsInChildren<Renderer>(true)
                    .Concat(Child(room, "BenchSurround").GetComponentsInChildren<Renderer>(true))
                    .Concat(Child(room, "FloatingWorktop").GetComponentsInChildren<Renderer>(true)).ToArray();
                Require(dynamicRenderers.OfType<SkinnedMeshRenderer>().Count() == 3, "Expected all three researcher probe bindings.");
                var probes = new List<LabEnvironment.ProbeBinding>();
                var probeReports = new List<ProbeRecord>();
                foreach (var renderer in dynamicRenderers)
                {
                    // Inactive overflow geometry also needs the station's baked light when its event starts.
                    var position = renderer is SkinnedMeshRenderer
                        ? renderer.bounds.center
                        : renderer.transform.TransformPoint(renderer.localBounds.center);
                    LightProbes.GetInterpolatedProbe(position, renderer, out SphericalHarmonicsL2 sh);
                    var coefficients = new float[27];
                    for (int rgb = 0; rgb < 3; rgb++)
                        for (int i = 0; i < 9; i++) coefficients[rgb * 9 + i] = sh[rgb, i];
                    Require(coefficients.All(Finite) && coefficients.Sum(v => Math.Abs(v)) > .0001f,
                        "Missing or invalid baked probe lighting for " + renderer.name + ".");
                    probes.Add(new LabEnvironment.ProbeBinding { renderer = renderer, coefficients = coefficients });
                    probeReports.Add(new ProbeRecord { rendererPath = RelativePath(room.transform, renderer.transform),
                        samplePosition = position, coefficients = coefficients, coefficientsSha256 = HashFloats(coefficients) });
                }
                var lighting = new LabEnvironment.BakedLighting
                {
                    colors = maps.Select(m => m.lightmapColor).ToArray(), directions = Array.Empty<Texture2D>(),
                    renderers = statics, indices = statics.Select(r => r.lightmapIndex).ToArray(),
                    scaleOffsets = statics.Select(r => r.lightmapScaleOffset).ToArray(), probes = probes.ToArray()
                };
                owner.SetBakedLighting(lighting);
                foreach (var renderer in statics) renderer.shadowCastingMode = ShadowCastingMode.Off;
                RuntimeKey(room).enabled = true;
                var bakeOnly = scene.GetRootGameObjects().Single(g => g.name == BakeOnlyName);
                bakeOnly.SetActive(false);
                report.lightmapCount = maps.Length;
                report.boundStaticRenderers = statics.Length;
                report.probeBindings = probes.Count;
                report.probes = probeReports.ToArray();
                MeasureBudgets(room, lighting.colors, report);
                // The Resources prefab must stay inactive until the runtime mode owner enables it.
                room.SetActive(false);
                GameObject prefab;
                try { prefab = PrefabUtility.SaveAsPrefabAsset(room, PrefabPath); }
                finally { room.SetActive(true); }
                Require(prefab != null && !prefab.activeSelf && prefab.GetComponent<LabEnvironment>().BakedMapCount == maps.Length,
                    "The saved room prefab did not retain inactive state and baked bindings.");
                EditorUtility.SetDirty(owner);
                Require(EditorSceneManager.SaveScene(scene), "Could not save the baked authoring scene.");
                KeepAuthoringSceneInBuild();
                AssetDatabase.SaveAssets();
                report.scenePath = ScenePath; report.sceneSha256 = HashFile(ScenePath);
                report.prefabPath = PrefabPath; report.prefabSha256 = HashFile(PrefabPath);
                report.settingsPath = SettingsPath; report.settingsSha256 = HashFile(SettingsPath);
                report.lightingDataSha256 = HashFile(report.lightingDataPath);
                report.enabledBuildScenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
                report.status = "PASSED";
                WriteReport(report);
                Debug.Log("[DrMole] Baked laboratory prefab saved: " + maps.Length + " maps, " + probes.Count + " probe bindings; device performance remains untested.");
            }
            catch (Exception error)
            {
                report.status = "FAILED"; report.error = error.ToString(); WriteReport(report); throw;
            }
            finally { RestorePrevious(state); }
        }

        [MenuItem("DrMole/VR Laboratory/Cancel bake and restore scenes")]
        public static void CancelBakeAndRestore()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Exit Play Mode before cancelling the laboratory bake.");
            var state = ReadState();
            Require(SceneManager.sceneCount == 1 && SceneManager.GetActiveScene().path == ScenePath,
                "Return to the isolated authoring scene before restoring the prior scene setup.");
            if (Lightmapping.isRunning) Lightmapping.Cancel();
            var report = NewReport(state, "CANCELLED");
            report.error = "Explicitly cancelled. No completed room was published by this bake.";
            WriteReport(report);
            RestorePrevious(state);
        }

        static void ConfigureSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(SettingsPath);
            if (settings == null)
            {
                settings = new LightingSettings { name = "LaboratoryLighting" };
                AssetDatabase.CreateAsset(settings, SettingsPath);
            }
            settings.lightmapper = LightingSettings.Lightmapper.ProgressiveCPU;
            settings.bakedGI = true; settings.realtimeGI = false;
            settings.directionalityMode = LightmapsMode.NonDirectional;
            settings.lightmapMaxSize = 1024; settings.lightmapResolution = TexelsPerMeter; settings.lightmapPadding = 4;
            settings.directSampleCount = 64; settings.indirectSampleCount = 128; settings.environmentSampleCount = 64;
            settings.minBounces = 1; settings.maxBounces = 3; settings.prioritizeView = false;
            settings.lightmapCompression = LightmapCompression.HighQuality; settings.ao = true; settings.aoMaxDistance = .12f;
            settings.aoExponentDirect = .08f; settings.aoExponentIndirect = .35f;
            settings.indirectScale = 1f; settings.lightProbeSampleCountMultiplier = 1f;
            EditorUtility.SetDirty(settings);
            Lightmapping.lightingSettings = settings;
        }

        static void CreateBakeLights(Transform parent)
        {
            // A07 is 2.20m by .65m with its origin at its base; put daylight inside the measured openings.
            // The narrow windows illuminate a 6.4m-wide enclosed room. Their lower fill partner
            // keeps the cast shadows directional while the broad rear key lights the hood front.
            var daylight = new Color(.97f, .985f, 1f);
            Area(parent, "Window daylight left", new Vector3(-3.04f, 2.275f, .45f), new Vector3(0, 1.35f, .4f), new Vector2(1.9f, .50f), 28f, daylight);
            Area(parent, "Window daylight right", new Vector3(3.04f, 2.275f, .35f), new Vector3(0, 1.35f, .4f), new Vector2(1.9f, .50f), 12f, daylight);
            Area(parent, "Ceiling softbox left", new Vector3(-1.35f, 2.63f, .30f), new Vector3(-1.35f, .1f, .30f), new Vector2(1.35f, .65f), 10f, Color.white);
            Area(parent, "Ceiling softbox right", new Vector3(1.35f, 2.63f, .30f), new Vector3(1.35f, .1f, .30f), new Vector2(1.35f, .65f), 8f, Color.white);
            Area(parent, "Soft bench key", new Vector3(0, 2.4f, -1.8f), new Vector3(0, 1.1f, 2.5f), new Vector2(1.8f, .95f), 10f, Color.white);
        }

        static void Area(Transform parent, string name, Vector3 position, Vector3 target, Vector2 size, float intensity, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var direction = (target - position).normalized;
            // Directly downward ceiling lights need an orthogonal up vector for stable rectangular orientation.
            var up = Mathf.Abs(Vector3.Dot(direction, Vector3.up)) > .98f ? Vector3.forward : Vector3.up;
            go.transform.rotation = Quaternion.LookRotation(direction, up);
            var light = go.AddComponent<Light>();
            light.type = LightType.Rectangle; light.lightmapBakeType = LightmapBakeType.Baked;
            light.areaSize = size; light.intensity = intensity; light.color = color;
            light.range = 12f; light.shadows = LightShadows.Soft; light.bounceIntensity = 1f;
            light.useColorTemperature = false;
        }

        static void CreateProbes(Transform parent, SkinnedMeshRenderer[] cast, Transform surround, Transform worktop)
        {
            var go = new GameObject("Laboratory light probes");
            go.transform.SetParent(parent, false);
            var positions = new List<Vector3>();
            foreach (var renderer in cast) ProbeBox(renderer.bounds, positions);
            var center = worktop.GetComponentsInChildren<Renderer>(true);
            Require(center.Length == 1, "FloatingWorktop needs its enamel mesh for probe sampling.");
            var benchRenderers = surround.GetComponentsInChildren<Renderer>(true).Concat(center).ToArray();
            Require(benchRenderers.Length > 1, "BenchSurround needs geometry for probe sampling.");
            var bounds = benchRenderers[0].bounds;
            foreach (var renderer in benchRenderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            ProbeBox(bounds, positions);
            foreach (float x in new[] { -2.5f, 2.5f })
                foreach (float z in new[] { -2.2f, 2.2f })
                    foreach (float y in new[] { .25f, 1.5f }) positions.Add(new Vector3(x, y, z));
            go.AddComponent<LightProbeGroup>().probePositions = positions.Distinct().ToArray();
        }

        static void ProbeBox(Bounds bounds, List<Vector3> positions)
        {
            foreach (float x in new[] { bounds.min.x - .15f, bounds.max.x + .15f })
                foreach (float z in new[] { bounds.min.z - .15f, bounds.max.z + .15f })
                    foreach (float y in new[] { Mathf.Max(.08f, bounds.min.y + .05f), bounds.center.y, bounds.max.y + .15f })
                        positions.Add(new Vector3(x, y, z));
        }

        static void CreateGroundingProxies(Transform parent, SkinnedMeshRenderer[] cast)
        {
            for (int i = 0; i < cast.Length; i++)
            {
                var source = cast[i];
                var baked = new Mesh { name = "ResearcherBakeShadow" + i };
                source.BakeMesh(baked);
                var path = ArtRoot + "/Scenes/BakeMeshes/Researcher" + i + ".asset";
                var persistent = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (persistent == null) { AssetDatabase.CreateAsset(baked, path); persistent = baked; }
                else { EditorUtility.CopySerialized(baked, persistent); Object.DestroyImmediate(baked); EditorUtility.SetDirty(persistent); }
                var go = new GameObject("Researcher baked grounding " + i);
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                go.transform.localScale = source.transform.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = persistent;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = source.sharedMaterials;
                renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                renderer.scaleInLightmap = 0;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI);
            }
        }

        static void MeasureBudgets(GameObject room, Texture2D[] lightmaps, BakeReport report)
        {
            var renderers = room.GetComponentsInChildren<Renderer>(true);
            long triangles = 0;
            foreach (var renderer in renderers)
            {
                var skin = renderer as SkinnedMeshRenderer;
                var filter = renderer.GetComponent<MeshFilter>();
                var mesh = skin != null ? skin.sharedMesh : filter != null ? filter.sharedMesh : null;
                if (mesh == null) continue;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    Require(mesh.GetTopology(sub) == MeshTopology.Triangles, "Unexpected non-triangle room mesh.");
                    triangles += mesh.GetIndexCount(sub) / 3;
                }
            }
            report.triangles = checked((int)triangles);
            report.renderers = renderers.Length;
            report.materialDrawSlots = renderers.Sum(r => r.sharedMaterials.Length);
            Require(report.triangles <= 90000, "Room exceeds 90,000 authored triangle instances.");
            Require(report.renderers <= 60 && report.materialDrawSlots <= 60, "Room exceeds the 60 renderer/material-slot budget.");
            var textures = new HashSet<Texture2D>(lightmaps);
            foreach (var material in renderers.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct())
                foreach (var property in material.GetTexturePropertyNames())
                    if (material.GetTexture(property) is Texture2D texture) textures.Add(texture);
            report.textures = textures.OrderBy(AssetDatabase.GetAssetPath).Select(t => TextureInfo(t, lightmaps.Contains(t))).ToArray();
            report.estimatedTextureBytes = report.textures.Sum(t => t.estimatedBytes);
            Require(report.estimatedTextureBytes <= TextureBudget, "Room textures and baked maps exceed the conservative 32 MiB estimate.");
        }

        static TextureRecord TextureInfo(Texture2D texture, bool lightmap)
        {
            long bytes = 0;
            for (int mip = 0; mip < texture.mipmapCount; mip++)
                bytes += (long)Math.Max(1, texture.width >> mip) * Math.Max(1, texture.height >> mip) * (lightmap ? 8 : 4);
            var path = AssetDatabase.GetAssetPath(texture);
            bool file = !string.IsNullOrEmpty(path) && File.Exists(path);
            return new TextureRecord { path = path, sha256 = file ? HashFile(path) : "BUILTIN_OR_TRANSIENT",
                width = texture.width, height = texture.height, mipmaps = texture.mipmapCount, format = texture.format.ToString(),
                estimatedBytes = bytes, editorResidentBytes = UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(texture),
                sourceFileBytes = file ? new FileInfo(path).Length : 0, lightmap = lightmap };
        }

        static void KeepAuthoringSceneInBuild()
        {
            RequireStartupScene();
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Insert(1, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        static void RequireStartupScene()
        {
            var scenes = EditorBuildSettings.scenes;
            Require(scenes.Length > 0 && scenes[0].enabled && scenes[0].path == MainScene,
                "LabMain must remain the first enabled startup scene; existing build settings were not rewritten.");
        }

        static Transform Child(GameObject room, string name)
        {
            var child = room.transform.Find(name);
            Require(child != null, "CreateRoom is missing " + name + ".");
            return child;
        }
        static Light RuntimeKey(GameObject room)
        {
            var key = room.GetComponentsInChildren<Light>(true).SingleOrDefault(l => l.name == "RuntimeKey");
            Require(key != null && key.type == LightType.Directional, "CreateRoom must provide a directional RuntimeKey.");
            return key;
        }
        static void RequireCleanScenes()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                Require(!scene.isDirty && !string.IsNullOrEmpty(scene.path),
                    "Save each open scene before baking; the bake will not save or discard unrelated authoring work.");
            }
        }
        static BakeState ReadState()
        {
            var json = SessionState.GetString(StateKey, "");
            Require(!string.IsNullOrEmpty(json), "There is no pending laboratory bake in this Editor session.");
            return JsonUtility.FromJson<BakeState>(json);
        }
        static void RestorePrevious(BakeState state)
        {
            // Clear only after successful restoration so an interrupted restore remains recoverable.
            EditorSceneManager.RestoreSceneManagerSetup(state.previous.Select(s =>
                new SceneSetup { path = s.path, isLoaded = s.loaded, isActive = s.active }).ToArray());
            SessionState.EraseString(StateKey); SessionState.EraseBool(CompleteKey);
        }
        static BakeReport NewReport(BakeState state, string status) => new BakeReport
        { status = status, startedUtc = state.startedUtc, utc = DateTime.UtcNow.ToString("o"), unityVersion = UnityEngine.Application.unityVersion };
        static void WriteReport(BakeReport report)
        {
            report.utc = DateTime.UtcNow.ToString("o");
            Directory.CreateDirectory(Path.GetDirectoryName(Evidence));
            File.WriteAllText(Evidence, JsonUtility.ToJson(report, true) + "\n");
        }
        static string RelativePath(Transform root, Transform node)
        {
            var names = new List<string>();
            while (node != root && node != null) { names.Add(node.name); node = node.parent; }
            names.Reverse(); return string.Join("/", names);
        }
        static string HashFile(string path)
        {
            using (var sha = SHA256.Create()) using (var stream = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        static string HashFloats(float[] values)
        {
            var bytes = new byte[values.Length * sizeof(float)]; Buffer.BlockCopy(values, 0, bytes, 0, bytes.Length);
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
