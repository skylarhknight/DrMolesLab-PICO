using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DrMole.App;
using DrMole.Presentation;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DrMole.Editor
{
    // The release rigs and props are sampled at a known cadence inside a live LabMain room.
    // The selector's real-time frequency and transitions are covered separately by PlayMode tests.
    public static class VRResearcherReview
    {
        const string Output = "artifacts/researcher-animations/review";
        const int Width = 576, Height = 448, Fps = 24;

        [Serializable] sealed class Take
        {
            public string actor, clip, frameDirectory;
            public int frames, firstEventFrame = -1, lastEventFrame = -1;
            public float seconds, midpointVertexTravel;
            public int midpointPixelsChanged;
            public Vector3 eye, target;
        }
        [Serializable] sealed class Report
        {
            public string utc, scene, unityVersion;
            public int width = Width, height = Height, samplesPerSecond = Fps;
            public string method = "Running LabMain in VR. Each shipped Legacy clip and its station props sampled together from phase 0 to 1. A temporary renderer displays the live rig’s CPU-skinned mesh, material and probe for each review frame. Mono Editor close-ups. Scheduler frequency validated separately.";
            public Take[] takes;
        }

        [MenuItem("DrMole/VR Laboratory/Capture researcher performances")]
        public static void Capture() => Capture(false);

        [MenuItem("DrMole/VR Laboratory/Check researcher camera framing")]
        public static void CheckFraming() => Capture(true);

        static void Capture(bool framingOnly)
        {
            var lab = Object.FindFirstObjectByType<LabBootstrap>();
            if (!EditorApplication.isPlaying || EditorApplication.isPaused || lab == null || !lab.InLab
                || !lab.Environment.isActiveAndEnabled || lab.Environment.AmbientMotionStopped || Camera.main == null)
                throw new InvalidOperationException("Researcher capture requires an active, unpaused VR lab with ambient motion enabled.");
            var room = lab.Environment;
            var actors = room.GetComponentsInChildren<Animation>(true);
            var stations = room.GetComponentsInChildren<ResearcherStationProps>(true);
            if (actors.Length != 3 || stations.Length != 3) throw new InvalidDataException("Missing the three shipped actor stations.");
            Directory.CreateDirectory(Output);
            var cameraObject = new GameObject("Temporary researcher review camera", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = LabEnvironment.Background;
            camera.cullingMask = Camera.main.cullingMask;
            camera.nearClipPlane = .025f;
            camera.farClipPlane = Camera.main.farClipPlane;
            camera.allowHDR = false;
            camera.allowMSAA = true;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            camera.fieldOfView = 42f;
            camera.aspect = (float)Width / Height;
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var texture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            var previousTarget = RenderTexture.active;
            var takes = new List<Take>();
            try
            {
                camera.targetTexture = target;
                foreach (var station in stations.OrderBy(s => s.StationId, StringComparer.Ordinal))
                {
                    string marker = station.StationId == "C01" ? "RaccoonWeigh" : station.StationId == "C02" ? "RabbitPipette" : "HedgehogStir";
                    var animation = actors.Single(a => a[marker] != null);
                    RecordStation(station, animation, camera, target, texture, room.transform, takes, framingOnly);
                }
                var report = new Report { utc = DateTime.UtcNow.ToString("o"), scene = lab.gameObject.scene.path,
                    unityVersion = UnityEngine.Application.unityVersion, takes = takes.ToArray() };
                File.WriteAllText(Path.Combine(Output, framingOnly ? "framing.json" : "capture.json"), JsonUtility.ToJson(report, true) + "\n");
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previousTarget;
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(cameraObject);
            }
        }

        static void RecordStation(ResearcherStationProps station, Animation animation, Camera camera,
            RenderTexture target, Texture2D texture, Transform room, List<Take> takes, bool framingOnly)
        {
            var frame = animation.transform;
            while (frame != null && !frame.name.EndsWith("_Researcher", StringComparison.Ordinal)) frame = frame.parent;
            if (frame == null) throw new InvalidDataException("Missing researcher placement frame for " + station.StationId);
            var states = animation.Cast<AnimationState>().ToArray();
            var previous = states.Select(s => (s.enabled, s.weight, s.time, s.speed)).ToArray();
            var dominant = states.Where(s => s.enabled).OrderByDescending(s => s.weight).FirstOrDefault();
            string originalClip = dominant == null ? "WorkingRest" : dominant.name;
            float originalPhase = dominant == null ? 0f : Mathf.Repeat(dominant.normalizedTime, 1f);
            var culling = animation.cullingType;
            var skin = animation.GetComponentInChildren<SkinnedMeshRenderer>();
            bool wasHidden = skin.forceRenderingOff;
            var preview = new GameObject("Temporary sampled researcher geometry", typeof(MeshFilter), typeof(MeshRenderer));
            var sampled = new Mesh { name = "Sampled shipped skin" };
            sampled.MarkDynamic();
            try
            {
                // Several samples are recorded inside one Unity frame. Camera.Render can reuse that
                // frame's GPU skinning buffer. Bake the live rig after each pose and render its result.
                preview.transform.SetParent(skin.transform, false);
                preview.layer = skin.gameObject.layer;
                var renderer = preview.GetComponent<MeshRenderer>();
                renderer.sharedMaterials = skin.sharedMaterials;
                renderer.lightProbeUsage = skin.lightProbeUsage;
                renderer.reflectionProbeUsage = skin.reflectionProbeUsage;
                renderer.shadowCastingMode = skin.shadowCastingMode;
                renderer.receiveShadows = skin.receiveShadows;
                var block = new MaterialPropertyBlock();
                skin.GetPropertyBlock(block);
                renderer.SetPropertyBlock(block);
                preview.GetComponent<MeshFilter>().sharedMesh = sampled;
                skin.forceRenderingOff = true;
                animation.cullingType = AnimationCullingType.AlwaysAnimate;
                animation.Stop();
                Sample(animation, station, animation["WorkingRest"], 0f);
                string id = station.StationId;
                var placement = animation.transform;
                while (placement.parent != frame) placement = placement.parent;
                float height = id == "C01" ? .845f : id == "C02" ? 1.001f : .683f;
                // StationProps sits on the actual work surface; the rig placement sits at its soles.
                // Keep the camera on the journal side of the balance and opposite the centrifuge.
                var center = station.transform.TransformPoint(new Vector3(0f, id == "C02" ? .19f : .12f, -.31f));
                float side = id == "C02" ? -.12f : .82f;
                float forward = id == "C02" ? 1.32f : .96f;
                var eye = center + frame.right * side + frame.forward * forward + Vector3.up * (id == "C03" ? .65f : .78f);
                camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(center - eye, Vector3.up));
                var head = camera.WorldToViewportPoint(placement.position + Vector3.up * (height + .055f));
                var feet = camera.WorldToViewportPoint(placement.position);
                if (head.z <= 0 || head.y >= .98f || feet.y <= .015f)
                    throw new InvalidDataException($"Researcher camera clips {id}. Head {head}, feet {feet}.");
                foreach (var state in states.OrderBy(s => s.name, StringComparer.Ordinal))
                {
                    string framingClip = id == "C01" ? "RaccoonCatch" : id == "C02" ? "RabbitPipette" : "HedgehogFoam";
                    if (framingOnly && state.name != framingClip) continue;
                    animation.Stop();
                    int frames = state.name == "WorkingRest" || framingOnly ? 1 : Mathf.RoundToInt(state.length * Fps) + 1;
                    string relative = Path.Combine(framingOnly ? "framing" : "frames", id, state.name);
                    string directory = Path.Combine(Output, relative);
                    Directory.CreateDirectory(directory);
                    var take = new Take { actor = station.StationId, clip = state.name, frameDirectory = relative, frames = frames,
                        seconds = state.length, eye = room.InverseTransformPoint(eye), target = room.InverseTransformPoint(center) };
                    Color32[] openingPixels = null;
                    Vector3[] openingVertices = null;
                    for (int i = 0; i < frames; i++)
                    {
                        float phase = framingOnly ? .56f : frames > 1 ? (float)i / (frames - 1) : 0f;
                        Sample(animation, station, state, phase);
                        if (station.EventVisible)
                        {
                            if (take.firstEventFrame < 0) take.firstEventFrame = i;
                            take.lastEventFrame = i;
                        }
                        skin.BakeMesh(sampled);
                        sampled.UploadMeshData(false);
                        camera.Render();
                        RenderTexture.active = target;
                        texture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                        texture.Apply();
                        if (i == 0 && frames > 1)
                        {
                            openingPixels = texture.GetPixels32();
                            openingVertices = sampled.vertices;
                        }
                        else if (frames > 1 && i == frames / 2)
                        {
                            var pixels = texture.GetPixels32();
                            for (int j = 0; j < pixels.Length; j++)
                            {
                                var a = openingPixels[j]; var b = pixels[j];
                                if (Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b) > 24)
                                    take.midpointPixelsChanged++;
                            }
                            var vertices = sampled.vertices;
                            for (int j = 0; j < vertices.Length; j++)
                                take.midpointVertexTravel = Mathf.Max(take.midpointVertexTravel, Vector3.Distance(vertices[j], openingVertices[j]));
                            if (take.midpointVertexTravel < .008f || take.midpointPixelsChanged < 128)
                                throw new InvalidDataException($"{state.name} capture lacks visible motion: {take.midpointPixelsChanged} changed pixels, {take.midpointVertexTravel:F4} m on the skinned mesh.");
                        }
                        File.WriteAllBytes(Path.Combine(directory, i.ToString("D4") + ".png"), texture.EncodeToPNG());
                    }
                    takes.Add(take);
                }
            }
            finally
            {
                skin.forceRenderingOff = wasHidden;
                Object.DestroyImmediate(preview);
                Object.DestroyImmediate(sampled);
                for (int i = 0; i < states.Length; i++)
                {
                    var s = states[i]; var saved = previous[i];
                    s.enabled = saved.enabled; s.weight = saved.weight; s.time = saved.time; s.speed = saved.speed;
                }
                animation.Sample();
                station.Sample(originalClip, originalPhase);
                animation.cullingType = culling;
            }
        }

        static void Sample(Animation animation, ResearcherStationProps station, AnimationState state, float phase)
        {
            state.enabled = true; state.weight = 1f; state.speed = 0f; state.time = phase * state.length;
            animation.Sample();
            station.Sample(state.name, phase);
        }
    }
}
