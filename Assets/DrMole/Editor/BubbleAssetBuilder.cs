using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DrMole.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DrMole.Editor
{
    // Source art is authored in Blender. This uses Unity's import/serialization APIs;
    // Runtime references are serialized separately; build settings, vendor configuration and GUIDs stay intact.
    public static class BubbleAssetBuilder
    {
        public const string Root = "Assets/DrMole/Art/BubbleMenu";
        const string ManifestPath = "ArtSource/BubbleMenu/manifest.json";
        const string PreviewPath = Root + "/BubbleMenuPreview.unity";
        const string Evidence = "artifacts/bubble-menu";

        [Serializable] public sealed class Manifest
        {
            public int fps;
            public Palette[] materials;
            public Icon[] icons;
        }
        [Serializable] public sealed class Palette { public string name; public float[] color; }
        [Serializable] public sealed class Icon
        {
            public string name, description, modelPath;
            public int triangles;
            public float animatedRadius;
            public Clip[] clips;
        }
        [Serializable] public sealed class Clip { public string name; public float firstFrame, lastFrame; public bool loop; }

        [MenuItem("DrMole/Bubble Art/Build assets and preview")]
        public static void Build()
        {
            if (!File.Exists(ManifestPath)) throw new FileNotFoundException("Run tools/art/bubble_icons.py in Blender first.", ManifestPath);
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath));
            if (manifest.icons == null || manifest.icons.Length != 20) throw new InvalidDataException("Expected all 20 icon concepts.");
            Directory.CreateDirectory(Root + "/Materials");
            Directory.CreateDirectory(Root + "/Prefabs");
            Directory.CreateDirectory(Evidence);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (var color in manifest.materials)
            {
                var material = Material(color.name, "Universal Render Pipeline/Lit");
                material.SetColor("_BaseColor", new Color(color.color[0], color.color[1], color.color[2], color.color.Length > 3 ? color.color[3] : 1));
                material.SetFloat("_Smoothness", 0.12f);
                material.SetFloat("_Metallic", 0f);
                EditorUtility.SetDirty(material);
            }
            var film = Material("BubbleFilm", "DrMole/BubbleFilm");
            film.SetColor("_Tint", new Color(0.76f, 0.92f, 1f, 1f));
            film.SetFloat("_Opacity", 0.82f);
            film.SetFloat("_Glow", 0.08f);
            film.SetFloat("_WobbleAmplitude", 0.012f);
            film.SetFloat("_SurfaceTime", 0f);
            EditorUtility.SetDirty(film);
            var shellMesh = BuildShellMesh();
            ConfigureAudio();
            foreach (var icon in manifest.icons) Import(icon);
            foreach (var icon in manifest.icons) Prefab(icon, film, shellMesh);
            BuildRuntimeCatalog();
            AssetDatabase.SaveAssets();
            BuildPreview(manifest);
            Validate(manifest);
            Debug.Log("[DrMole] Bubble art: 20 models, animated prefabs and isolated preview generated.");
        }

        [MenuItem("DrMole/Bubble Art/Build runtime catalog")]
        public static void BuildRuntimeCatalog()
        {
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath));
            var names = manifest.icons.Select(icon => icon.name).ToArray();
            var prefabs = names.Select(name =>
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Bubble_" + name + ".prefab");
                if (prefab == null) throw new InvalidDataException("Missing runtime bubble prefab: " + name);
                return prefab.GetComponent<BubbleVisual>();
            }).ToArray();
            const string path = "Assets/DrMole/Resources/BubbleAssets.asset";
            var catalog = AssetDatabase.LoadAssetAtPath<BubbleAssets>(path);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<BubbleAssets>();
                AssetDatabase.CreateAsset(catalog, path);
            }
            catalog.Configure(names, prefabs);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log("[DrMole] Runtime bubble catalog: all 20 prefabs included for PICO and Quest.");
        }

        static Material Material(string name, string shaderName)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException("Missing shader: " + shaderName);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
            else material.shader = shader;
            return material;
        }

        static void ConfigureAudio()
        {
            foreach (string name in new[] { "BubblePop", "TrashSwoosh" })
            {
                var importer = AssetImporter.GetAtPath(Root + "/Audio/" + name + ".wav") as AudioImporter;
                if (importer == null) throw new FileNotFoundException("Run python3 tools/art/bubble_audio.py first.");
                importer.forceToMono = true;
                var settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.PCM;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }
        }

        static void Import(Icon icon)
        {
            var importer = AssetImporter.GetAtPath(icon.modelPath) as ModelImporter;
            if (importer == null) throw new FileNotFoundException("Missing exported model", icon.modelPath);
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.isReadable = false;
            importer.animationType = ModelImporterAnimationType.Legacy;
            importer.importAnimation = true;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            // FBX takes may report a shifted first frame. Preserve the exporter take's origin.
            var take = importer.defaultClipAnimations.FirstOrDefault();
            float offset = take != null ? take.firstFrame - 1f : 0f;
            importer.clipAnimations = icon.clips.Select(c => new ModelImporterClipAnimation
            {
                name = c.name,
                takeName = take != null ? take.takeName : "Scene",
                firstFrame = c.firstFrame + offset,
                lastFrame = c.lastFrame + offset,
                loopTime = c.loop,
                wrapMode = c.loop ? WrapMode.Loop : WrapMode.ClampForever,
                lockRootRotation = true,
                lockRootHeightY = true,
                lockRootPositionXZ = true
            }).ToArray();
            foreach (var palette in JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath)).materials)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), palette.name),
                    AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/" + palette.name + ".mat"));
            importer.SaveAndReimport();
        }

        static GameObject Empty(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        static GameObject Sphere(string name, Transform parent, Vector3 position, float diameter, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = Vector3.one * diameter;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        static Mesh BuildShellMesh()
        {
            // One shared smooth shell, distinct from the deliberately faceted miniatures.
            // 3,968 triangles keep the small wobble smooth even in close-up art review.
            const int longitude = 64, latitude = 32, stride = longitude + 1;
            Directory.CreateDirectory(Root + "/Meshes");
            string path = Root + "/Meshes/BubbleShell.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool create = mesh == null;
            if (create) mesh = new Mesh { name = "BubbleShell" };
            else mesh.Clear();
            var vertices = new Vector3[stride * (latitude + 1)];
            var normals = new Vector3[vertices.Length];
            var uv = new Vector2[vertices.Length];
            var triangles = new List<int>(longitude * (latitude - 1) * 6);
            for (int y = 0; y <= latitude; y++)
            {
                float phi = Mathf.PI * y / latitude;
                for (int x = 0; x <= longitude; x++)
                {
                    float theta = 2f * Mathf.PI * x / longitude;
                    int i = y * stride + x;
                    normals[i] = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));
                    vertices[i] = normals[i] * 0.5f;
                    uv[i] = new Vector2((float)x / longitude, (float)y / latitude);
                    if (y == latitude || x == longitude) continue;
                    int lower = i + stride;
                    if (y > 0) { triangles.Add(i); triangles.Add(i + 1); triangles.Add(lower); }
                    if (y < latitude - 1) { triangles.Add(i + 1); triangles.Add(lower + 1); triangles.Add(lower); }
                }
            }
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            if (create) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static void Prefab(Icon icon, Material film, Mesh shellMesh)
        {
            var root = new GameObject("Bubble_" + icon.name);
            try
            {
                var wrapper = Empty("IconWrapper", root.transform).transform;
                // Blender's -Y front imports facing +Z. Our viewer looks along +Z at the control.
                wrapper.localRotation = Quaternion.Euler(0, 180, 0);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(icon.modelPath));
                model.transform.SetParent(wrapper, false);
                var animation = model.GetComponent<Animation>() ?? model.AddComponent<Animation>();
                animation.playAutomatically = false;
                animation.cullingType = AnimationCullingType.AlwaysAnimate;
                foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(icon.modelPath).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")))
                    animation.AddClip(clip, clip.name);
                animation.clip = animation.GetClip("Idle");
                if (animation.clip == null) throw new InvalidDataException(icon.name + " has no Idle clip.");
                foreach (var renderer in model.GetComponentsInChildren<Renderer>())
                {
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }
                var shell = Sphere("Shell", root.transform, Vector3.zero, 1f, film);
                shell.GetComponent<MeshFilter>().sharedMesh = shellMesh;
                var pop = Empty("PopRoot", root.transform).transform;
                var dropMaterial = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/VillageBubble_Mint.mat");
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * Mathf.PI * 0.25f;
                    Sphere("Droplet_" + i, pop, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), (i % 2 == 0 ? -0.12f : 0.12f)) * 0.45f,
                        0.065f + (i % 3) * 0.01f, dropMaterial);
                }
                pop.gameObject.SetActive(false);
                var audio = root.AddComponent<AudioSource>();
                audio.playOnAwake = false;
                audio.spatialBlend = 1f;
                audio.rolloffMode = AudioRolloffMode.Linear;
                audio.minDistance = 0.15f;
                audio.maxDistance = 2f;
                audio.volume = 0.55f;
                Transform previewItem = null, intake = null;
                if (icon.name == "Trash")
                {
                    intake = model.GetComponentsInChildren<Transform>(true).SingleOrDefault(t => t.name == "IntakeAnchor");
                    if (intake == null) throw new InvalidDataException("Trash model is missing its authored IntakeAnchor.");
                    previewItem = Empty("PreviewItem", root.transform).transform;
                    previewItem.localPosition = new Vector3(-0.72f, 0.45f, -0.08f);
                    var coral = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/VillageBubble_Berry.mat");
                    var cream = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/VillageBubble_Cream.mat");
                    Sphere("ExampleCenter", previewItem, Vector3.zero, 0.20f, coral);
                    Sphere("ExampleLeft", previewItem, new Vector3(-0.12f, 0.06f, 0), 0.12f, cream);
                    Sphere("ExampleRight", previewItem, new Vector3(0.12f, 0.06f, 0), 0.12f, cream);
                    previewItem.gameObject.SetActive(false);
                }
                root.AddComponent<BubbleVisual>().Configure(wrapper, animation, shell.GetComponent<Renderer>(), shell.transform, pop, audio,
                    AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/BubblePop.wav"),
                    AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/TrashSwoosh.wav"), previewItem, intake);
                root.transform.localScale = Vector3.one * 0.065f;
                PrefabUtility.SaveAsPrefabAsset(root, Root + "/Prefabs/Bubble_" + icon.name + ".prefab");
            }
            finally { Object.DestroyImmediate(root); }
        }

        static void BuildPreview(Manifest manifest)
        {
            var previous = SceneManager.GetActiveScene();
            bool batch = UnityEngine.Application.isBatchMode;
            if (!batch && string.IsNullOrEmpty(previous.path))
                throw new InvalidOperationException("Save the current untitled scene before generating the art preview.");
            var preview = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, batch ? NewSceneMode.Single : NewSceneMode.Additive);
            SceneManager.SetActiveScene(preview);
            try
            {
                var cameraObject = new GameObject("Art preview camera");
                var camera = cameraObject.AddComponent<Camera>();
                cameraObject.AddComponent<AudioListener>();
                camera.tag = "MainCamera";
                camera.transform.position = new Vector3(0, 0, -2);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.035f, 0.065f, 0.085f);
                camera.orthographic = true;
                camera.orthographicSize = 0.34f;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 5f;
                var key = new GameObject("Soft key").AddComponent<Light>();
                key.type = LightType.Directional;
                key.transform.rotation = Quaternion.Euler(35, -35, 0);
                key.intensity = 1.25f;
                key.shadows = LightShadows.None;
                var fill = new GameObject("Cool fill").AddComponent<Light>();
                fill.type = LightType.Directional;
                fill.transform.rotation = Quaternion.Euler(10, 145, 0);
                fill.color = new Color(0.55f, 0.85f, 1f);
                fill.intensity = 0.40f;
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.38f, 0.40f, 0.40f);
                var gallery = new GameObject("Bubble model and motion review").AddComponent<BubbleArtPreview>();
                var visuals = new List<BubbleVisual>();
                foreach (var icon in manifest.icons)
                {
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Bubble_" + icon.name + ".prefab"));
                    instance.transform.SetParent(gallery.transform, false);
                    var collider = instance.AddComponent<SphereCollider>();
                    collider.radius = 0.5f;
                    visuals.Add(instance.GetComponent<BubbleVisual>());
                }
                gallery.Configure(camera, visuals.ToArray(), manifest.icons.Select(i => i.name).ToArray());
                gallery.ShowCatalog();
                EditorSceneManager.SaveScene(preview, PreviewPath);
            }
            finally
            {
                if (!batch)
                {
                    SceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(preview, true);
                }
            }
        }

        static void Validate(Manifest manifest)
        {
            var report = new List<string> { "Bubble menu asset validation", "Unity " + UnityEngine.Application.unityVersion, "Editor asset evidence only; PICO/Quest device, stereo and GPU gates NOT_RUN.", "" };
            foreach (var icon in manifest.icons)
            {
                if (icon.animatedRadius <= 0 || icon.animatedRadius > 0.431f)
                    throw new InvalidDataException(icon.name + ": animation exceeds the authored shell clearance.");
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Bubble_" + icon.name + ".prefab");
                if (prefab == null || prefab.GetComponent<BubbleVisual>() == null) throw new InvalidDataException("Missing bubble prefab: " + icon.name);
                var animation = prefab.GetComponentInChildren<Animation>();
                foreach (var clip in icon.clips)
                {
                    var imported = animation.GetClip(clip.name);
                    if (imported == null || !imported.legacy || imported.length <= 0) throw new InvalidDataException(icon.name + ": invalid clip " + clip.name);
                    float expected = (clip.lastFrame - clip.firstFrame) / manifest.fps;
                    if (Mathf.Abs(imported.length - expected) > 0.05f) throw new InvalidDataException(icon.name + ": clip duration mismatch " + clip.name);
                }
                foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true))
                    if (renderer.sharedMaterials.Any(m => m == null || m.shader == null || m.shader.name == "Hidden/InternalErrorShader"))
                        throw new InvalidDataException(icon.name + ": missing material/shader");
                report.Add(icon.name + ": PASSED; " + icon.triangles + " icon triangles; animated radius " + icon.animatedRadius.ToString("F3") + "; " + string.Join(", ", icon.clips.Select(c => c.name)));
            }
            var errors = ShaderUtil.GetShaderMessages(Shader.Find("DrMole/BubbleFilm"));
            foreach (var error in errors)
                if (error.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                    throw new InvalidOperationException(error.message);
            File.WriteAllLines(Evidence + "/asset-validation.txt", report);
        }

        [MenuItem("DrMole/Bubble Art/Open model and motion preview")]
        public static void OpenPreview()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(PreviewPath);
        }

        [MenuItem("DrMole/Bubble Art/Render contact sheets")]
        public static void Render()
        {
            Directory.CreateDirectory(Evidence);
            bool batch = UnityEngine.Application.isBatchMode;
            if (!batch && (SceneManager.sceneCount != 1 || SceneManager.GetActiveScene().path != PreviewPath))
                throw new InvalidOperationException("Open the isolated Bubble Art preview first.");
            var scene = batch ? EditorSceneManager.OpenScene(PreviewPath, OpenSceneMode.Single) : SceneManager.GetActiveScene();
            BubbleArtPreview gallery = null;
            try
            {
                gallery = scene.GetRootGameObjects().Select(g => g.GetComponent<BubbleArtPreview>()).First(g => g != null);
                gallery.ShowCatalog();
                gallery.SampleAll(0.85f);
                Capture(gallery.PreviewCamera, Evidence + "/bubble-catalog.png", 1800, 1200);
                gallery.ShowCircle();
                gallery.SampleAll(0.65f);
                Capture(gallery.PreviewCamera, Evidence + "/palm-circle.png", 1400, 1100);
                gallery.ShowTrashSequence();
                Capture(gallery.PreviewCamera, Evidence + "/trash-sequence.png", 1800, 800);
                gallery.PrepareArrowReview();
                gallery.SampleArrowReview(.3f);
                Capture(gallery.PreviewCamera, Evidence + "/arrow-review.png", 1800, 1000);
                gallery.SampleArrowReview(1f);
                Capture(gallery.PreviewCamera, Evidence + "/arrow-review-hover.png", 1800, 1000);
            }
            finally { if (!batch && gallery != null) gallery.ShowCatalog(); }
            Debug.Log("[DrMole] Bubble art contact sheets rendered to " + Evidence);
        }

        public static void RenderMotion()
        {
            if (!UnityEngine.Application.isBatchMode)
                throw new InvalidOperationException("RenderMotion is a batch CLI operation; use the preview scene to inspect motion interactively.");
            Directory.CreateDirectory(Evidence + "/motion-frames");
            var scene = EditorSceneManager.OpenScene(PreviewPath, OpenSceneMode.Single);
            var gallery = scene.GetRootGameObjects().Select(g => g.GetComponent<BubbleArtPreview>()).First(g => g != null);
            gallery.PrepareMotionReview();
            for (int frame = 0; frame < 180; frame++)
            {
                gallery.SampleMotionReview(frame / 30f);
                Capture(gallery.PreviewCamera, Evidence + "/motion-frames/" + frame.ToString("D4") + ".png", 1280, 720);
            }
            Debug.Log("[DrMole] Rendered 180 motion frames at 30 fps.");
        }

        public static void RenderAll()
        {
            Render();
            RenderMotion();
            RenderArrowMotion();
        }

        public static void RenderArrowMotion()
        {
            if (!UnityEngine.Application.isBatchMode)
                throw new InvalidOperationException("RenderArrowMotion is a batch CLI operation.");
            Directory.CreateDirectory(Evidence + "/arrow-motion-frames");
            var scene = EditorSceneManager.OpenScene(PreviewPath, OpenSceneMode.Single);
            var gallery = scene.GetRootGameObjects().Select(g => g.GetComponent<BubbleArtPreview>()).First(g => g != null);
            gallery.PrepareArrowReview();
            for (int frame = 0; frame < 90; frame++)
            {
                gallery.SampleArrowReview(frame / 30f);
                Capture(gallery.PreviewCamera, Evidence + "/arrow-motion-frames/" + frame.ToString("D4") + ".png", 1280, 720);
            }
            Debug.Log("[DrMole] Rendered 90 arrow motion frames at 30 fps.");
        }

        public static void BuildAndRender()
        {
            Build();
            RenderAll();
        }

        static void Capture(Camera camera, string path, int width, int height)
        {
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                camera.aspect = (float)width / height;
                camera.Render();
                RenderTexture.active = target;
                var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                Object.DestroyImmediate(target);
            }
        }
    }
}
