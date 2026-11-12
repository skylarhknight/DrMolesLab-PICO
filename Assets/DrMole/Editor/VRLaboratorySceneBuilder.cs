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
    // Authoring entry point, called in an empty scene by VRLaboratoryBake.
    // Meshes are combined by room zone/material so occlusion retains useful granularity.
    public static class VRLaboratorySceneBuilder
    {
        const string Root = VRLaboratoryAssetBuilder.Root;
        [Serializable] sealed class LayoutReport
        {
            public string status, utc;
            public int sourceFamilies, logicalInstances, componentPlacements, triangles, staticBatches, renderers, maximumDustParticles;
            public string deviceValidation = "NOT_RUN: authoring budgets are not headset frame-time measurements.";
            public PlacementRecord[] placements;
        }
        [Serializable] sealed class PlacementRecord
        {
            public string id, sourceId, familyInstance, zone, note;
            public bool dynamic, countsAsFamily;
            public Vector3 position, euler, scale;
        }
        sealed class Batch
        {
            public string zone;
            public Material material;
            public readonly List<CombineInstance> pieces = new List<CombineInstance>();
        }

        public static void ValidateForBuild()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(VRLaboratoryBake.PrefabPath);
            var owner = prefab == null ? null : prefab.GetComponent<LabEnvironment>();
            Require(owner != null && !prefab.activeSelf && owner.BakedMapCount > 0 && owner.HasResearcherPerformances()
                && owner.SourceFamilyCount == 49 && owner.AuthoredPlacementCount == VRLaboratoryLayout.ComponentPlacementCount,
                "Cannot package an incomplete VR laboratory. Import the approved components and finish the lighting bake first.");
            var worktop = prefab.transform.Find("FloatingWorktop");
            Require(worktop != null && owner.FloatingWorktop == worktop && worktop.GetComponentsInChildren<MeshRenderer>(true).Length == 1,
                "The baked laboratory must include the floating center worktop.");
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            Require(scenes.FirstOrDefault() == "Assets/Scenes/LabMain.unity" && scenes.Contains(VRLaboratoryBake.ScenePath),
                "The build must keep LabMain first and retain the baked laboratory scene for lightmap shader variants.");
            var renderers = prefab.GetComponentsInChildren<Renderer>(true);
            Require(renderers.Sum(r => r.sharedMaterials.Length) <= 60 && renderers.All(r => r.sharedMaterials.All(m => m != null && m.shader != null)),
                "VR laboratory exceeds its material slot budget or has a missing material.");
            var meshes = prefab.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh)
                .Concat(prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(r => r.sharedMesh));
            long triangles = 0;
            foreach (var mesh in meshes)
            {
                Require(mesh != null, "Missing VR laboratory mesh.");
                for (int i = 0; i < mesh.subMeshCount; i++) triangles += mesh.GetIndexCount(i) / 3;
            }
            Require(triangles > 0 && triangles <= 90000, "VR laboratory triangle budget failed.");
        }

        public static GameObject CreateRoom()
        {
            Directory.CreateDirectory(Root + "/Meshes");
            Directory.CreateDirectory(Root + "/Materials");
            AssetDatabase.Refresh();
            var room = new GameObject("VR Laboratory Room");
            var environment = room.AddComponent<LabEnvironment>();
            var placements = VRLaboratoryLayout.Populate(room.transform);
            var report = new LayoutReport { status = "FAILED", utc = DateTime.UtcNow.ToString("o"),
                sourceFamilies = placements.Select(p => p.sourceId).Distinct().Count(),
                logicalInstances = placements.Count(p => p.countsAsFamily), componentPlacements = placements.Count,
                placements = placements.Select(p => new PlacementRecord { id = p.id, sourceId = p.sourceId,
                    familyInstance = p.familyInstance, zone = p.zone, note = p.note, dynamic = p.dynamic,
                    countsAsFamily = p.countsAsFamily, position = p.roomPosition, euler = p.roomRotation.eulerAngles,
                    scale = p.authoredScale }).ToArray() };
            var temporaryMeshes = new List<Mesh>();
            try
            {
                var cast = VRLaboratoryStationBuilder.Bind(placements);
                var glassRoot = Group(room.transform, "Glass");
                var glass = Material("LaboratoryGlass", "DrMole/LaboratoryGlass", new Color(.65f, .86f, .88f, .065f));
                var specimenGlass = Material("SpecimenGlass", "DrMole/LaboratoryGlass", new Color(.63f, .81f, .80f, .12f));
                foreach (var placement in placements)
                {
                    if (placement.id == "F11-b") SplitGlass(placement, new Color32(204, 226, 225, 255), glassRoot, glass, temporaryMeshes);
                    if (placement.id == "M02-jar") SplitGlass(placement, new Color32(160, 206, 203, 255), glassRoot, specimenGlass, temporaryMeshes);
                    if (placement.id == "M01-shield") AddBalancePanes(placement, glassRoot, glass, temporaryMeshes);
                }
                var batches = new Dictionary<string, Batch>();
                foreach (var placement in placements.Where(p => !p.dynamic))
                    foreach (var filter in placement.instance.GetComponentsInChildren<MeshFilter>(true))
                    {
                        var renderer = filter.GetComponent<MeshRenderer>();
                        Require(renderer != null && filter.sharedMesh != null, placement.id + ": missing static renderer.");
                        var materials = renderer.sharedMaterials;
                        Require(materials.Length == filter.sharedMesh.subMeshCount, placement.id + ": material/submesh mismatch.");
                        for (int submesh = 0; submesh < materials.Length; submesh++)
                        {
                            var material = materials[submesh];
                            Require(material != null, placement.id + ": missing material.");
                            string key = placement.zone + "_" + material.name;
                            if (!batches.TryGetValue(key, out var batch))
                                batches.Add(key, batch = new Batch { zone = placement.zone, material = material });
                            batch.pieces.Add(new CombineInstance { mesh = filter.sharedMesh, subMeshIndex = submesh,
                                transform = room.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix });
                        }
                    }
                var staticRoot = Group(room.transform, "StaticBatches");
                foreach (var entry in batches.OrderBy(x => x.Key))
                {
                    var mesh = new Mesh { name = entry.Key, indexFormat = entry.Value.pieces.Sum(p => p.mesh.vertexCount) > ushort.MaxValue
                        ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                    mesh.CombineMeshes(entry.Value.pieces.ToArray(), true, true, false);
                    Require(Unwrapping.GenerateSecondaryUVSet(mesh), entry.Key + ": failed to create lightmap UVs.");
                    mesh.RecalculateBounds();
                    var saved = SaveMesh(mesh, "Baked_" + entry.Key);
                    var obj = new GameObject(entry.Key, typeof(MeshFilter), typeof(MeshRenderer));
                    obj.transform.SetParent(staticRoot, false);
                    obj.GetComponent<MeshFilter>().sharedMesh = saved;
                    var renderer = obj.GetComponent<MeshRenderer>();
                    renderer.sharedMaterial = entry.Value.material;
                    renderer.receiveGI = ReceiveGI.Lightmaps;
                    renderer.lightProbeUsage = LightProbeUsage.Off;
                    renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    renderer.shadowCastingMode = ShadowCastingMode.On;
                    renderer.receiveShadows = false;
                    GameObjectUtility.SetStaticEditorFlags(obj, StaticEditorFlags.ContributeGI);
                }
                foreach (var placement in placements.Where(p => !p.dynamic)) Object.DestroyImmediate(placement.instance);
                // Remove empty placement frames; the persistent batches retain zone names.
                foreach (Transform child in room.transform.Cast<Transform>().ToArray())
                    if (child != staticRoot && child != glassRoot && child.name != "Researchers" && child.name != "BenchSurround" && child.name != "FloatingWorktop")
                        Object.DestroyImmediate(child.gameObject);
                var keyObject = new GameObject("RuntimeKey", typeof(Light));
                keyObject.transform.SetParent(room.transform, false);
                keyObject.transform.localRotation = Quaternion.Euler(55, -30, 0);
                var keyLight = keyObject.GetComponent<Light>();
                keyLight.type = LightType.Directional; keyLight.color = Color.white; keyLight.intensity = .75f;
                keyLight.shadows = LightShadows.None; keyLight.lightmapBakeType = LightmapBakeType.Realtime; keyLight.enabled = false;
                var dustMaterial = Material("LaboratoryDust", "DrMole/LaboratoryDust", new Color(.83f, .88f, .90f, .12f));
                var dust = new[] {
                    Dust(room.transform, "WindowDustWest", new Vector3(-2.75f, 1.75f, .45f), 417, dustMaterial),
                    Dust(room.transform, "WindowDustEast", new Vector3(2.65f, 1.8f, .35f), 821, dustMaterial) };
                Require(cast.Length == 3 && cast.All(c => c.renderer != null && c.station != null), "Three rigged researchers with bound stations are required.");
                foreach (var renderer in room.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                { renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false; renderer.reflectionProbeUsage = ReflectionProbeUsage.Off; }
                environment.Configure(new LabEnvironment.BakedLighting(), cast, dust, room.transform.Find("BenchSurround"),
                    placements.Select(p => p.sourceId).Distinct().OrderBy(s => s).ToArray(), placements.Count, room.transform.Find("FloatingWorktop"));
                Shader.SetGlobalMatrix("_LaboratoryWorldToLocal", Matrix4x4.identity);
                report.staticBatches = batches.Count;
                report.renderers = room.GetComponentsInChildren<Renderer>(true).Length;
                report.triangles = room.GetComponentsInChildren<MeshFilter>(true).Sum(f => f.sharedMesh.triangles.Length / 3)
                    + room.GetComponentsInChildren<SkinnedMeshRenderer>(true).Sum(r => r.sharedMesh.triangles.Length / 3);
                report.maximumDustParticles = dust.Sum(d => d.main.maxParticles);
                Require(report.sourceFamilies == 49 && report.logicalInstances == VRLaboratoryLayout.LogicalInstanceCount
                    && report.componentPlacements == VRLaboratoryLayout.ComponentPlacementCount, "Approved layout coverage changed.");
                Require(report.triangles <= 90000 && report.renderers <= 60 && report.maximumDustParticles <= 24, "Laboratory authoring budget exceeded.");
                Require(room.GetComponentsInChildren<Collider>(true).Length == 0 && room.GetComponentsInChildren<Rigidbody>(true).Length == 0,
                    "The decorative room must not introduce gameplay physics.");
                report.status = "PASSED";
                AssetDatabase.SaveAssets();
                return room;
            }
            finally
            {
                foreach (var mesh in temporaryMeshes) if (mesh != null) Object.DestroyImmediate(mesh);
                Directory.CreateDirectory("artifacts/vr-laboratory");
                File.WriteAllText("artifacts/vr-laboratory/layout-validation.json", JsonUtility.ToJson(report, true) + "\n");
            }
        }

        static void SplitGlass(VRLaboratoryLayout.Placement placement, Color32 encodedColor, Transform glassRoot,
            Material material, List<Mesh> temporary)
        {
            Color target = ((Color)encodedColor).linear;
            var transparent = new List<CombineInstance>();
            int selected = 0;
            foreach (var filter in placement.instance.GetComponentsInChildren<MeshFilter>(true))
            {
                var source = filter.sharedMesh;
                Require(source.subMeshCount == 1 && source.colors.Length == source.vertexCount, placement.id + ": expected one palette-colored submesh.");
                var colors = source.colors; var indices = source.triangles;
                var clear = new List<int>(); var solid = new List<int>();
                for (int i = 0; i < indices.Length; i += 3)
                {
                    bool pane = true;
                    for (int corner = 0; corner < 3; corner++)
                    { var c = colors[indices[i + corner]]; pane &= Mathf.Abs(c.r - target.r) < .015f && Mathf.Abs(c.g - target.g) < .015f && Mathf.Abs(c.b - target.b) < .015f; }
                    var destination = pane ? clear : solid;
                    destination.Add(indices[i]); destination.Add(indices[i + 1]); destination.Add(indices[i + 2]);
                }
                if (clear.Count == 0) continue;
                var paneMesh = Object.Instantiate(source); paneMesh.name = placement.id + "_Glazing"; paneMesh.triangles = clear.ToArray();
                temporary.Add(paneMesh);
                transparent.Add(new CombineInstance { mesh = paneMesh, transform = glassRoot.worldToLocalMatrix * filter.transform.localToWorldMatrix });
                var solidMesh = Object.Instantiate(source); solidMesh.triangles = solid.ToArray(); temporary.Add(solidMesh); filter.sharedMesh = solidMesh;
                selected += clear.Count / 3;
            }
            Require(selected > 0, placement.id + ": no approved glazing color found; refusing to leave opaque glass.");
            var combined = new Mesh { name = placement.id + "_Glazing" };
            combined.CombineMeshes(transparent.ToArray(), true, true);
            GlassObject(glassRoot, placement.id + "_Glazing", SaveMesh(combined, placement.id + "_Glazing"), material);
        }

        static void AddBalancePanes(VRLaboratoryLayout.Placement placement, Transform parent, Material material, List<Mesh> temporary)
        {
            // The 7mm rails overlap the pane edges: seat each pane on the rail centreline.
            var min = placement.sourceBoundsMin + new Vector3(.0044643f, .0035f, .0044506f);
            var max = placement.sourceBoundsMax - new Vector3(.0044643f, .0035f, .0044506f);
            var vertices = new List<Vector3>(); var indices = new List<int>();
            Action<Vector3, Vector3, Vector3, Vector3> quad = (a,b,c,d) => {
                int n = vertices.Count; vertices.AddRange(new[] { a,b,c,d }); indices.AddRange(new[] { n,n+1,n+2,n,n+2,n+3 }); };
            quad(new Vector3(min.x,min.y,max.z), new Vector3(max.x,min.y,max.z), new Vector3(max.x,max.y,max.z), new Vector3(min.x,max.y,max.z));
            quad(new Vector3(max.x,min.y,min.z), new Vector3(min.x,min.y,min.z), new Vector3(min.x,max.y,min.z), new Vector3(max.x,max.y,min.z));
            quad(new Vector3(min.x,min.y,min.z), new Vector3(min.x,min.y,max.z), new Vector3(min.x,max.y,max.z), new Vector3(min.x,max.y,min.z));
            quad(new Vector3(max.x,min.y,max.z), new Vector3(max.x,min.y,min.z), new Vector3(max.x,max.y,min.z), new Vector3(max.x,max.y,max.z));
            quad(new Vector3(min.x,max.y,max.z), new Vector3(max.x,max.y,max.z), new Vector3(max.x,max.y,min.z), new Vector3(min.x,max.y,min.z));
            var pane = new Mesh { name = "BalancePanes" }; pane.SetVertices(vertices); pane.SetTriangles(indices, 0); pane.RecalculateNormals(); pane.RecalculateBounds(); temporary.Add(pane);
            var combined = new Mesh { name = "BalancePanes" };
            combined.CombineMeshes(new[] { new CombineInstance { mesh = pane,
                transform = parent.worldToLocalMatrix * placement.instance.transform.localToWorldMatrix } }, true, true);
            GlassObject(parent, "BalancePanes", SaveMesh(combined, "BalancePanes"), material);
        }

        static void GlassObject(Transform parent, string name, Mesh mesh, Material material)
        {
            var obj = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); obj.transform.SetParent(parent, false);
            obj.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.GetComponent<MeshRenderer>(); renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off; renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        static ParticleSystem Dust(Transform parent, string name, Vector3 position, uint seed, Material material)
        {
            var obj = new GameObject(name, typeof(ParticleSystem)); obj.transform.SetParent(parent, false); obj.transform.localPosition = position;
            var particles = obj.GetComponent<ParticleSystem>(); particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main; main.loop = true; main.duration = 16; main.startLifetime = 16;
            main.startSpeed = 0; main.startSize = new ParticleSystem.MinMaxCurve(.004f, .008f); main.maxParticles = 12;
            main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.Local; main.cullingMode = ParticleSystemCullingMode.Pause;
            particles.useAutoRandomSeed = false; particles.randomSeed = seed;
            var emission = particles.emission; emission.rateOverTime = .7f;
            var shape = particles.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(.45f,.65f,.65f);
            var velocity = particles.velocityOverLifetime; velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = .003f; velocity.y = .008f; velocity.z = .002f;
            var colors = particles.colorOverLifetime; colors.enabled = true;
            var gradient = new Gradient(); gradient.SetKeys(new[] { new GradientColorKey(Color.white,0), new GradientColorKey(Color.white,1) },
                new[] { new GradientAlphaKey(0,0),new GradientAlphaKey(.65f,.25f),new GradientAlphaKey(.65f,.75f),new GradientAlphaKey(0,1) }); colors.color = gradient;
            var renderer = particles.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard; renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false; renderer.lightProbeUsage = LightProbeUsage.Off; renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return particles;
        }
        static Transform Group(Transform parent, string name) { var obj = new GameObject(name); obj.transform.SetParent(parent,false); return obj.transform; }
        static Material Material(string name, string shaderName, Color color)
        {
            var shader = Shader.Find(shaderName); Require(shader != null, "Missing shader " + shaderName);
            string path = Root + "/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material,path); }
            material.shader = shader; material.SetColor("_BaseColor",color); EditorUtility.SetDirty(material); return material;
        }
        internal static Mesh SaveMesh(Mesh mesh, string name)
        {
            string path = Root + "/Meshes/" + name + ".asset"; mesh.name = name;
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(mesh,path); return mesh; }
            EditorUtility.CopySerialized(mesh,existing); Object.DestroyImmediate(mesh); EditorUtility.SetDirty(existing); return existing;
        }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
