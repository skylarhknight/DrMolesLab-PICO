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
    // Rebuild through the existing CLI: unity run . -- -executeMethod DrMole.Editor.DrMoleCharacterAssetBuilder.Build
    public static class DrMoleCharacterAssetBuilder
    {
        public const string Root = "Assets/DrMole/Art/DrMoleCharacter";
        public const string ManifestPath = "ArtSource/DrMoleCharacter/manifest.json";
        const string CatalogPath = "Assets/DrMole/Resources/DrMoleCharacterAssets.asset";
        const string ClipPrefix = "Authored Geometry/Model";
        const string Evidence = "artifacts/dr-mole-character";
        static readonly List<string> ClipReports = new List<string>();

        [Serializable] public sealed class Manifest
        {
            public string sourcePath, sourceSha256, modelPath, headBone;
            public int fps, firstFrame, lastFrame, triangles, meshCount;
            public float heightMeters;
            public Palette[] materials;
            public Clip[] clips;
        }
        [Serializable] public sealed class Palette
        {
            public string name, originalName, texturePath;
            public float[] color, emission;
            public float smoothness;
            public bool transparent;
        }
        [Serializable] public sealed class Clip
        {
            public string name;
            public float firstFrame, lastFrame, duration;
            public bool loop;
        }

        [MenuItem("DrMole/Character/Build authored assets")]
        public static void Build()
        {
            ClipReports.Clear();
            if (!File.Exists(ManifestPath)) throw new FileNotFoundException("Run tools/art/dr_mole_character.py in Blender first.", ManifestPath);
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath));
            if (manifest?.clips == null || manifest.materials == null || manifest.fps != 24
                || !DrMoleCharacterAssets.HasCompleteClipSet(manifest.clips.Select(c => c.name).ToArray()))
                throw new InvalidDataException("Expected the complete 24 fps Dr Mole source, including Talk.");
            var talk = manifest.clips.Single(c => c.name == "Talk");
            if (!talk.loop || talk.lastFrame <= talk.firstFrame)
                throw new InvalidDataException("Talk must have a nonempty loop in the performance take.");
            foreach (string folder in new[] { "Materials", "Animations", "Prefabs", "IconMeshes" }) Directory.CreateDirectory(Root + "/" + folder);
            Directory.CreateDirectory("Assets/DrMole/Resources");
            Directory.CreateDirectory(Evidence);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            BuildMaterials(manifest);
            ImportModel(manifest);
            BuildPrefabAndCatalog(manifest);
            AssetDatabase.SaveAssets();
            File.WriteAllLines(Evidence + "/curve-optimization.txt", ClipReports);
            Debug.Log("[DrMole] Character assets: authored rig, Talk and complete performance clips, chemistry props/effects, clear goggles and static icon built.");
        }

        static void BuildMaterials(Manifest manifest)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("Missing URP Lit shader.");
            foreach (var entry in manifest.materials)
            {
                string path = Root + "/Materials/" + entry.name + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
                material.shader = shader;
                material.SetColor("_BaseColor", new Color(entry.color[0], entry.color[1], entry.color[2], entry.color[3]));
                material.SetFloat("_Metallic", 0);
                material.SetFloat("_Smoothness", entry.smoothness);
                material.SetFloat("_Surface", entry.transparent ? 1 : 0);
                material.SetFloat("_Blend", 0);
                material.SetFloat("_AlphaClip", 0);
                material.SetFloat("_ZWrite", entry.transparent ? 0 : 1);
                material.SetFloat("_SrcBlend", entry.transparent ? (int)BlendMode.SrcAlpha : (int)BlendMode.One);
                material.SetFloat("_DstBlend", entry.transparent ? (int)BlendMode.OneMinusSrcAlpha : (int)BlendMode.Zero);
                material.SetFloat("_SrcBlendAlpha", (int)BlendMode.One);
                material.SetFloat("_DstBlendAlpha", entry.transparent ? (int)BlendMode.OneMinusSrcAlpha : (int)BlendMode.Zero);
                material.SetFloat("_Cull", (int)CullMode.Back);
                material.SetOverrideTag("RenderType", entry.transparent ? "Transparent" : "Opaque");
                material.renderQueue = entry.transparent ? (int)RenderQueue.Transparent : (int)RenderQueue.Geometry;
                material.SetShaderPassEnabled("ShadowCaster", !entry.transparent);
                if (entry.transparent) material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                else material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                material.DisableKeyword("_ALPHATEST_ON");
                material.SetTexture("_BaseMap", null);
                if (!string.IsNullOrEmpty(entry.texturePath))
                {
                    var textureImporter = AssetImporter.GetAtPath(entry.texturePath) as TextureImporter;
                    if (textureImporter == null) throw new InvalidDataException("Missing character texture: " + entry.texturePath);
                    textureImporter.textureType = TextureImporterType.Default;
                    textureImporter.sRGBTexture = true;
                    textureImporter.mipmapEnabled = true;
                    textureImporter.isReadable = false;
                    textureImporter.maxTextureSize = 2048;
                    textureImporter.SaveAndReimport();
                    material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(entry.texturePath));
                }
                var emission = new Color(entry.emission[0], entry.emission[1], entry.emission[2]);
                material.SetColor("_EmissionColor", emission);
                if (emission.maxColorComponent > 0.0001f) material.EnableKeyword("_EMISSION");
                else material.DisableKeyword("_EMISSION");
                material.enableInstancing = true;
                EditorUtility.SetDirty(material);
            }
        }

        static void ImportModel(Manifest manifest)
        {
            var importer = AssetImporter.GetAtPath(manifest.modelPath) as ModelImporter;
            if (importer == null) throw new FileNotFoundException("Missing exported Dr Mole FBX.", manifest.modelPath);
            importer.globalScale = 1;
            importer.useFileScale = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importAnimation = true;
            importer.animationType = ModelImporterAnimationType.Legacy;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.resampleCurves = true;
            importer.optimizeGameObjects = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.isReadable = false;
            importer.addCollider = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            foreach (var entry in manifest.materials)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), entry.name),
                    AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/" + entry.name + ".mat"));
            importer.SaveAndReimport();
            var defaults = importer.defaultClipAnimations;
            if (defaults.Length != 1) throw new InvalidDataException("The source must contain one complete performance take, not disconnected bone actions.");
            string take = defaults[0].takeName;
            importer.clipAnimations = manifest.clips.Select(clip => new ModelImporterClipAnimation
            {
                name = clip.name, takeName = take, firstFrame = clip.firstFrame, lastFrame = clip.lastFrame,
                loopTime = clip.loop, loopPose = false,
                wrapMode = clip.loop ? WrapMode.Loop : WrapMode.Once,
                keepOriginalOrientation = true, keepOriginalPositionY = true, keepOriginalPositionXZ = true,
                lockRootRotation = false, lockRootHeightY = false, lockRootPositionXZ = false
            }).ToArray();
            importer.SaveAndReimport();
        }

        static AnimationClip CopyClip(AnimationClip source, Clip description)
        {
            var clone = Object.Instantiate(source);
            clone.name = description.name;
            clone.legacy = true;
            clone.wrapMode = description.loop ? WrapMode.Loop : WrapMode.Once;
            clone.ClearCurves();
            // Imported curves are relative to the FBX root. The playable prefab
            // owns Animation above the orientation wrapper and model instance.
            var bindings = AnimationUtility.GetCurveBindings(source);
            var curves = new AnimationCurve[bindings.Length];
            int sourceKeys = 0, retainedKeys = 0;
            float maximumError = 0;
            for (int i = 0; i < bindings.Length; i++)
            {
                var curve = AnimationUtility.GetEditorCurve(source, bindings[i]);
                sourceKeys += curve.length;
                curves[i] = SimplifyCurve(curve, out float error);
                retainedKeys += curves[i].length;
                maximumError = Mathf.Max(maximumError, error);
                bindings[i].path = ClipPrefix + (string.IsNullOrEmpty(bindings[i].path) ? "" : "/" + bindings[i].path);
            }
            // One native update per clip avoids rebuilding all quaternion and
            // transform bindings after each individual scalar curve edit.
            AnimationUtility.SetEditorCurves(clone, bindings, curves);
            foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(source))
            {
                var curve = AnimationUtility.GetObjectReferenceCurve(source, binding);
                var target = binding;
                target.path = ClipPrefix + (string.IsNullOrEmpty(binding.path) ? "" : "/" + binding.path);
                AnimationUtility.SetObjectReferenceCurve(clone, target, curve);
            }
            string path = Root + "/Animations/" + description.name + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null) { clip = clone; AssetDatabase.CreateAsset(clip, path); }
            else { EditorUtility.CopySerialized(clone, clip); Object.DestroyImmediate(clone); EditorUtility.SetDirty(clip); }
            if (Mathf.Abs(clip.length - description.duration) > 1.1f / 24)
                throw new InvalidDataException(description.name + ": imported duration " + clip.length + " differs from " + description.duration);
            string report = description.name + ": " + sourceKeys + " -> " + retainedKeys + " scalar keys; "
                + (100f * (1f - (float)retainedKeys / sourceKeys)).ToString("F1")
                + "% removed; max checked value error " + maximumError.ToString("G5") + "; " + bindings.Length + " bindings retained.";
            ClipReports.Add(report);
            Debug.Log("[DrMole] " + report);
            return clip;
        }

        static AnimationCurve SimplifyCurve(AnimationCurve source, out float maximumError)
        {
            const float constantTolerance = 0.0000001f;
            const float tolerance = 0.00001f;
            maximumError = 0;
            var original = source.keys;
            if (original.Length < 3) return source;
            bool constant = true;
            foreach (var key in original)
            {
                // Preserve genuine step/discontinuous curves exactly.
                if (float.IsInfinity(key.inTangent) || float.IsInfinity(key.outTangent)) return source;
                if (Mathf.Abs(key.value - original[0].value) > constantTolerance
                    || Mathf.Abs(key.inTangent) > constantTolerance || Mathf.Abs(key.outTangent) > constantTolerance)
                    constant = false;
            }
            if (constant)
            {
                maximumError = original.Max(k => Mathf.Abs(k.value - original[0].value));
                return new AnimationCurve(new Keyframe(original[0].time, original[0].value),
                    new Keyframe(original[original.Length - 1].time, original[0].value))
                    { preWrapMode = source.preWrapMode, postWrapMode = source.postWrapMode };
            }

            // Include quarter-frame samples as well as every authored FBX key;
            // this also checks imported cubic interpolation between the keys.
            var samples = new List<Vector2>(original.Length * 4);
            for (int i = 0; i < original.Length - 1; i++)
                for (int part = 0; part < 4; part++)
                {
                    float time = Mathf.Lerp(original[i].time, original[i + 1].time, part / 4f);
                    samples.Add(new Vector2(time, source.Evaluate(time)));
                }
            samples.Add(new Vector2(original[original.Length - 1].time, original[original.Length - 1].value));
            var keep = new bool[samples.Count];
            keep[0] = keep[keep.Length - 1] = true;
            var ranges = new Stack<Vector2Int>();
            ranges.Push(new Vector2Int(0, samples.Count - 1));
            while (ranges.Count > 0)
            {
                var range = ranges.Pop();
                var first = samples[range.x];
                var last = samples[range.y];
                int furthest = -1;
                double worst = tolerance;
                for (int i = range.x + 1; i < range.y; i++)
                {
                    double t = (samples[i].x - first.x) / (double)(last.x - first.x);
                    double expected = first.y + (last.y - first.y) * t;
                    double error = Math.Abs(samples[i].y - expected);
                    if (error > worst) { worst = error; furthest = i; }
                }
                if (furthest < 0) continue;
                keep[furthest] = true;
                ranges.Push(new Vector2Int(range.x, furthest));
                ranges.Push(new Vector2Int(furthest, range.y));
            }
            var retained = new List<Keyframe>();
            for (int i = 0; i < samples.Count; i++)
                if (keep[i]) retained.Add(new Keyframe(samples[i].x, samples[i].y));
            // Retain original keys when linearizing would need more data.
            if (retained.Count >= original.Length) return source;
            for (int i = 0; i < retained.Count; i++)
            {
                var key = retained[i];
                key.inTangent = i == 0 ? 0 : (key.value - retained[i - 1].value) / (key.time - retained[i - 1].time);
                key.outTangent = i == retained.Count - 1 ? 0 : (retained[i + 1].value - key.value) / (retained[i + 1].time - key.time);
                key.weightedMode = WeightedMode.None;
                retained[i] = key;
            }
            var result = new AnimationCurve(retained.ToArray()) { preWrapMode = source.preWrapMode, postWrapMode = source.postWrapMode };
            foreach (var sample in samples) maximumError = Mathf.Max(maximumError, Mathf.Abs(result.Evaluate(sample.x) - sample.y));
            // Float rounding may exceed a tight tolerance on Euler angles.
            // In that case preserve the original curve instead of loosening it.
            if (maximumError > tolerance) { maximumError = 0; return source; }
            return result;
        }

        static void BuildPrefabAndCatalog(Manifest manifest)
        {
            var root = new GameObject("Dr Mole Character");
            try
            {
                var wrapper = new GameObject("Authored Geometry").transform;
                wrapper.SetParent(root.transform, false);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(manifest.modelPath), wrapper);
                model.name = "Model";
                var transforms = model.GetComponentsInChildren<Transform>(true);
                Transform Probe(string name) => transforms.Single(t => t.name == name);
                Vector3 origin = Probe("AxisOrigin").position;
                Vector3 forward = Probe("AxisForward").position - origin;
                Vector3 up = Probe("AxisUp").position - origin;
                wrapper.localRotation = Quaternion.Inverse(Quaternion.LookRotation(forward, up));
                if (Vector3.Distance(root.transform.InverseTransformPoint(Probe("AxisForward").position), Vector3.forward * .1f) > .001f
                    || Vector3.Distance(root.transform.InverseTransformPoint(Probe("AxisUp").position), Vector3.up * .1f) > .001f)
                    throw new InvalidDataException("FBX metric scale or character orientation is incorrect.");
                foreach (var animator in root.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(animator);
                foreach (var oldAnimation in root.GetComponentsInChildren<Animation>(true)) Object.DestroyImmediate(oldAnimation);
                var animation = root.AddComponent<Animation>();
                animation.playAutomatically = false;
                animation.cullingType = AnimationCullingType.AlwaysAnimate;
                var importedClips = AssetDatabase.LoadAllAssetsAtPath(manifest.modelPath).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
                var clips = manifest.clips.Select(description => CopyClip(importedClips.Single(c => c.name == description.name), description)).ToArray();
                foreach (var clip in clips) animation.AddClip(clip, clip.name);
                animation.clip = clips.Single(c => c.name == "Idle");
                animation.clip.SampleAnimation(root, 0);
                var head = transforms.Single(t => t.name == manifest.headBone);
                string headPath = AnimationUtility.CalculateTransformPath(head, root.transform);
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    if (renderer is SkinnedMeshRenderer skin) skin.updateWhenOffscreen = true;
                    // The FBX is a nested prefab instance. Persist presentation settings as instance overrides.
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }
                ValidateCharacter(root, manifest, clips);
                var icon = BuildStaticIcon(root);
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, Root + "/Prefabs/DrMoleCharacter.prefab");
                var catalog = AssetDatabase.LoadAssetAtPath<DrMoleCharacterAssets>(CatalogPath);
                if (catalog == null) { catalog = ScriptableObject.CreateInstance<DrMoleCharacterAssets>(); AssetDatabase.CreateAsset(catalog, CatalogPath); }
                catalog.Configure(prefab, icon, headPath, clips.Select(c => c.name).ToArray(), clips);
                EditorUtility.SetDirty(catalog);
                File.WriteAllLines(Evidence + "/asset-validation.txt", new[] {
                    "Dr Mole character import PASSED; Unity " + UnityEngine.Application.unityVersion,
                    "Source SHA256: " + manifest.sourceSha256,
                    clips.Length + " Legacy clips; looped Talk; full-hierarchy chemistry animation; static icon; clear URP glass.",
                    "Prefab forward: +Z; up: +Y; source units: meters.", "Head path: " + headPath,
                    "Source triangles: " + manifest.triangles + "; source mesh count: " + manifest.meshCount,
                    "Device/stereo/performance acceptance: NOT_RUN (requires target headset)."
                });
            }
            finally { Object.DestroyImmediate(root); }
        }

        static void ValidateCharacter(GameObject root, Manifest manifest, AnimationClip[] clips)
        {
            if (root.GetComponentsInChildren<Collider>(true).Length != 0 || root.GetComponentsInChildren<Rigidbody>(true).Length != 0)
                throw new InvalidDataException("Character art must not own physics or interaction.");
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (!renderers.OfType<SkinnedMeshRenderer>().Any()) throw new InvalidDataException("The character rig/skin was lost during import.");
            if (renderers.Any(r => r.sharedMaterials.Any(m => m == null || m.shader == null || m.shader.name != "Universal Render Pipeline/Lit")))
                throw new InvalidDataException("Character has a missing or non-URP material.");
            var chem = clips.Single(c => c.name == "Chemistry");
            var bindings = AnimationUtility.GetCurveBindings(chem);
            foreach (string part in new[] { "CHEM_Flask_L", "CHEM_Flask_R", "CHEM_Liquid_L", "CHEM_Liquid_R", "CHEM_Pour_Stream", "CHEM_Explosion_Puff_00", "CHEM_Soot_Blotch_00", "CHEM_Soot_Fleck_00" })
                if (!bindings.Any(b => b.path.Split('/').Contains(part))) throw new InvalidDataException("Chemistry animation is missing " + part);
            foreach (var clip in clips)
                foreach (var binding in AnimationUtility.GetCurveBindings(clip))
                    if (root.transform.Find(binding.path) == null) throw new InvalidDataException(clip.name + ": animation target missing: " + binding.path);
            var lens = renderers.Single(r => r.name == "Goggles_Lens");
            if (lens.sharedMaterial.GetFloat("_Surface") < .5f || lens.sharedMaterial.GetColor("_BaseColor").a > .25f)
                throw new InvalidDataException("Goggles must retain transparent glass and separate physical eyes.");
            var transforms = root.GetComponentsInChildren<Transform>(true);
            foreach (string name in new[] { "Eye.L", "Eye.R", "Goggles_Buckle.L", "Goggles_Buckle.R" })
                if (!transforms.Any(t => t.name == name)) throw new InvalidDataException("Missing corrected face feature: " + name);
            var jaw = transforms.SingleOrDefault(t => t.name == "Jaw" && t.parent != null && t.parent.name == manifest.headBone);
            var mouth = renderers.OfType<SkinnedMeshRenderer>().SingleOrDefault(r => r.name == "Mouth_Interior");
            if (jaw == null || mouth == null || !mouth.bones.Contains(jaw))
                throw new InvalidDataException("Missing the skinned mouth interior or its Head-child Jaw.");
            var talk = clips.Single(c => c.name == "Talk");
            talk.SampleAnimation(root, 0);
            var closedJaw = jaw.localRotation;
            bool opens = false;
            for (int f = 1; f < Mathf.RoundToInt(talk.length * manifest.fps) && !opens; f++)
            {
                talk.SampleAnimation(root, f / (float)manifest.fps);
                opens = Quaternion.Angle(closedJaw, jaw.localRotation) > 1f;
            }
            if (!opens) throw new InvalidDataException("The imported Talk clip does not open the authored Jaw.");
            // Presence of curve bindings alone is insufficient: FBX can leave
            // a bone-parented mesh with constant-zero scale. Test the reveal.
            chem.SampleAnimation(root, 189f / 24f);
            foreach (string name in new[] { "CHEM_Flask_L", "CHEM_Flask_R", "CHEM_Soot_Blotch_00", "CHEM_Soot_Blotch_01", "CHEM_Soot_Blotch_02" })
                if (transforms.Single(t => t.name == name).lossyScale.sqrMagnitude < .01f)
                    throw new InvalidDataException("Chemistry must visibly reveal " + name + " during the stunned/soot hold.");
            // Every ordinary idle must explicitly hide props, and returning to
            // Idle after Chemistry must restore them without runtime surgery.
            foreach (var clip in clips.Where(c => c.name.StartsWith("Idle") || c.name == "Talk"))
            {
                clip.SampleAnimation(root, 0);
                foreach (var transform in transforms.Where(t => t.name.StartsWith("CHEM_") && t.GetComponent<Renderer>() != null))
                    if (transform.lossyScale.sqrMagnitude > .000001f)
                        throw new InvalidDataException(clip.name + ": chemistry geometry visible at rest: " + transform.name);
            }
            clips.Single(c => c.name == "Idle").SampleAnimation(root, 0);
        }

        static GameObject BuildStaticIcon(GameObject character)
        {
            var icon = new GameObject("Dr Mole Icon");
            try
            {
                foreach (var renderer in character.GetComponentsInChildren<Renderer>(true))
                {
                    // The neutral lips are closed: their internal lining cannot contribute to the static card icon.
                    if (renderer.name == "Mouth_Interior" || renderer.name.StartsWith("CHEM_")
                        || renderer.transform.lossyScale.sqrMagnitude < .000001f) continue;
                    Mesh mesh;
                    if (renderer is SkinnedMeshRenderer skin) { mesh = new Mesh(); skin.BakeMesh(mesh); }
                    else
                    {
                        var filter = renderer.GetComponent<MeshFilter>();
                        if (filter == null || filter.sharedMesh == null) continue;
                        mesh = Object.Instantiate(filter.sharedMesh);
                    }
                    mesh.name = "Icon_" + renderer.name;
                    string path = Root + "/IconMeshes/" + mesh.name + ".asset";
                    var stored = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if (stored == null) { stored = mesh; AssetDatabase.CreateAsset(stored, path); }
                    else { EditorUtility.CopySerialized(mesh, stored); Object.DestroyImmediate(mesh); EditorUtility.SetDirty(stored); }
                    var part = new GameObject(renderer.name);
                    part.transform.SetParent(icon.transform, false);
                    part.transform.localPosition = character.transform.InverseTransformPoint(renderer.transform.position);
                    part.transform.localRotation = Quaternion.Inverse(character.transform.rotation) * renderer.transform.rotation;
                    part.transform.localScale = renderer.transform.lossyScale;
                    part.AddComponent<MeshFilter>().sharedMesh = stored;
                    var visual = part.AddComponent<MeshRenderer>();
                    visual.sharedMaterials = renderer.sharedMaterials;
                    visual.shadowCastingMode = ShadowCastingMode.Off;
                    visual.receiveShadows = false;
                }
                return PrefabUtility.SaveAsPrefabAsset(icon, Root + "/Prefabs/DrMoleIcon.prefab");
            }
            finally { Object.DestroyImmediate(icon); }
        }
    }
}
