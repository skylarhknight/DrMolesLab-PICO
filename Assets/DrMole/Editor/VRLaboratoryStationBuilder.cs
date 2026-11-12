using System;
using System.Collections.Generic;
using System.Linq;
using DrMole.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DrMole.Editor
{
    // Binds station meshes before the remaining static furniture is combined.
    public static class VRLaboratoryStationBuilder
    {
        public static LabEnvironment.Researcher[] Bind(List<VRLaboratoryLayout.Placement> placements)
        {
            var result = new List<LabEnvironment.Researcher>();
            var environment = AssetDatabase.LoadAssetAtPath<Material>(VRLaboratoryAssetBuilder.Root + "/Materials/Environment.mat");
            if (!environment) throw new InvalidOperationException("Import the shared laboratory environment material first.");
            foreach (var actor in placements.Where(p => p.id == "C01" || p.id == "C02" || p.id == "C03"))
            {
                var animation = actor.instance.GetComponentInChildren<Animation>(true);
                var skin = actor.instance.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (!animation || !skin || !animation.GetClip("WorkingRest")) throw new InvalidOperationException(actor.id + " needs a working rest bind.");
                animation.GetClip("WorkingRest").SampleAnimation(animation.gameObject, 0f);
                var left = Socket(actor, skin, "Hand.L", actor.leftHandTip);
                var right = Socket(actor, skin, "Hand.R", actor.rightHandTip);
                string zone = actor.id == "C01" ? "LeftStation" : actor.id == "C02" ? "RightStation" : "RearStation";
                var bench = placements.Single(p => p.id == "F05" && p.zone == zone);
                float height = bench.authoredScale.y * bench.sourceBoundsMax.y;
                var station = Group(actor.instance.transform.parent, "StationProps", Vector3.up * height);
                var owner = station.gameObject.AddComponent<ResearcherStationProps>();
                Transform tool = null, specimen = null, foam = null, crown = null, spill = null;
                Vector3 point = Vector3.zero;
                if (actor.id == "C01")
                {
                    specimen = Adopt(placements, "CatchFlask", station);
                    tool = Model(station, "WritingPencil", WritingPencil(), environment, new Vector3(.16f,.025f,-.175f));
                    tool.localRotation = Quaternion.Euler(0, 14, -89);
                    point = new Vector3(.25f,.0208f,-.14f);
                }
                else if (actor.id == "C02")
                {
                    tool = Adopt(placements, "WorkingPipette", station);
                    specimen = Adopt(placements, "ShakingTube", station);
                    var beaker = placements.Single(p => p.zone == zone && p.id == "P14");
                    point = station.InverseTransformPoint(beaker.instance.transform.TransformPoint(Vector3.up * .104f));
                }
                else
                {
                    tool = Model(station, "StirringRod", StirringRod(), environment, new Vector3(-.30f,.0037f,-.20f));
                    tool.localRotation = Quaternion.Euler(0, 5, -89.5f);
                    var flask = placements.Single(p => p.stationProp == "MixingFlask");
                    point = station.InverseTransformPoint(flask.instance.transform.TransformPoint(Vector3.up * flask.sourceBoundsMax.y));
                    foam = Group(station, "ContainedFoam", point);
                    crown = Model(foam, "FoamCrown", FoamCrown(), environment, Vector3.zero);
                    spill = Model(foam, "FoamSpill", FoamSpill(), environment, Vector3.zero);
                }
                owner.Configure(actor.id, left, right, tool, specimen, point, foam, crown, spill);
                foreach (var renderer in station.GetComponentsInChildren<MeshRenderer>(true))
                {
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, 0);
                }
                result.Add(new LabEnvironment.Researcher { animation = animation, renderer = skin, station = owner,
                    rareClipName = actor.id == "C01" ? "RaccoonCatch" : actor.id == "C03" ? "HedgehogFoam" : "" });
            }
            return result.ToArray();
        }

        static Transform Socket(VRLaboratoryLayout.Placement actor, SkinnedMeshRenderer skin, string name, Vector3 tip)
        {
            var bone = skin.bones.SingleOrDefault(b => b.name == name);
            if (!bone) throw new InvalidOperationException(actor.id + " is missing " + name);
            var result = Group(bone, name + " Work Tip", Vector3.zero);
            result.SetPositionAndRotation(actor.instance.transform.TransformPoint(tip), actor.instance.transform.rotation);
            return result;
        }

        static Transform Adopt(List<VRLaboratoryLayout.Placement> placements, string role, Transform parent)
        {
            var p = placements.Single(item => item.stationProp == role);
            if (!p.dynamic) throw new InvalidOperationException(role + " would be duplicated by a static batch.");
            var model = p.instance.transform;
            model.SetParent(parent, true);
            model.name = role;
            return model;
        }

        static Transform Group(Transform parent, string name, Vector3 position)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false); child.localPosition = position;
            return child;
        }

        static Transform Model(Transform parent, string name, MeshData data, Material material, Vector3 local)
        {
            var model = Group(parent, name, local);
            model.gameObject.AddComponent<MeshFilter>().sharedMesh = VRLaboratorySceneBuilder.SaveMesh(data.Finish(), "Station_" + name);
            model.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return model;
        }

        // Revolved eight-sided accessory parts and low-facet bubbles share the room's vertex-color shader.
        sealed class MeshData
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<int> indices = new List<int>();
            readonly List<Color> colors = new List<Color>();

            public void Profile(Vector3 center, Vector3 size, float[] ys, float[] radii, Color32 color)
            {
                const int sides = 8;
                var linear = ((Color)color).linear;
                int first = vertices.Count;
                for (int j = 0; j < ys.Length; j++)
                {
                    for (int i = 0; i < sides; i++)
                    {
                        float theta = 2f * Mathf.PI * i / sides;
                        vertices.Add(center + Vector3.Scale(size, new Vector3(radii[j] * Mathf.Cos(theta), ys[j], radii[j] * Mathf.Sin(theta))));
                        colors.Add(linear);
                    }
                }
                for (int j = 0; j < ys.Length - 1; j++) for (int i = 0; i < sides; i++)
                {
                    int lower = first + j * sides;
                    int a = lower + i, b = lower + (i + 1) % sides;
                    indices.Add(a); indices.Add(a + sides); indices.Add(b + sides);
                    indices.Add(a); indices.Add(b + sides); indices.Add(b);
                }
                int last = first + (ys.Length - 1) * sides;
                for (int i = 1; i < sides - 1; i++)
                {
                    indices.Add(first); indices.Add(first+i); indices.Add(first+i+1);
                    indices.Add(last); indices.Add(last+i+1); indices.Add(last+i);
                }
            }

            public void Bubble(float x, float y, float z, float rx, float ry, float rz, Color32 color)
            {
                Profile(new Vector3(x,y,z), new Vector3(rx,ry,rz),
                    new[] { -.94f,-.55f,.12f,.70f,.97f }, new[] { .25f,.82f,1f,.69f,.15f }, color);
            }

            public Mesh Finish()
            {
                var mesh = new Mesh();
                mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(indices,0);
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                return mesh;
            }
        }

        static readonly Color32 Aqua = new Color32(93,190,189,255), Lilac = new Color32(170,151,207,255),
            Peach = new Color32(238,171,138,255), Ivory = new Color32(230,242,231,255);

        static MeshData WritingPencil()
        {
            var m = new MeshData();
            m.Profile(Vector3.zero,Vector3.one,new[]{0f,.004f},new[]{.0004f,.0014f},new Color32(52,66,76,255));
            m.Profile(Vector3.zero,Vector3.one,new[]{.004f,.014f},new[]{.0014f,.0042f},new Color32(210,174,133,255));
            m.Profile(Vector3.zero,Vector3.one,new[]{.014f,.117f},new[]{.0042f,.0042f},new Color32(76,150,152,255));
            m.Profile(Vector3.zero,Vector3.one,new[]{.117f,.126f},new[]{.0042f,.0036f},Peach);
            return m;
        }

        static MeshData StirringRod()
        {
            var m = new MeshData();
            m.Profile(Vector3.zero,Vector3.one,new[]{0f,.003f,.112f,.115f},new[]{.0016f,.0028f,.0028f,.0016f},new Color32(129,193,196,255));
            return m;
        }

        static MeshData FoamCrown()
        {
            var m = new MeshData();
            m.Bubble(0,.012f,0,.021f,.019f,.021f,Aqua);
            m.Bubble(-.015f,.014f,.005f,.016f,.012f,.013f,Lilac);
            m.Bubble(.014f,.018f,-.004f,.014f,.014f,.015f,Peach);
            m.Bubble(.002f,.033f,.003f,.013f,.013f,.014f,Ivory);
            m.Bubble(-.010f,.027f,-.010f,.009f,.011f,.009f,Aqua);
            m.Bubble(.014f,.005f,.010f,.011f,.010f,.012f,Lilac);
            return m;
        }

        static MeshData FoamSpill()
        {
            var m = new MeshData();
            // The rim is the growth origin. Full-size drips descend one side and pool inside the dish.
            m.Bubble(.011f,-.005f,-.004f,.012f,.016f,.012f,Peach);
            m.Bubble(.014f,-.025f,-.006f,.010f,.014f,.012f,Ivory);
            m.Bubble(.017f,-.046f,-.008f,.011f,.017f,.014f,Aqua);
            m.Bubble(.023f,-.067f,-.011f,.014f,.017f,.014f,Lilac);
            m.Bubble(.027f,-.089f,-.012f,.014f,.018f,.015f,Peach);
            m.Bubble(.033f,-.105f,-.013f,.019f,.012f,.018f,Aqua);
            m.Bubble(.046f,-.109f,-.008f,.013f,.009f,.014f,Ivory);
            return m;
        }
    }
}
