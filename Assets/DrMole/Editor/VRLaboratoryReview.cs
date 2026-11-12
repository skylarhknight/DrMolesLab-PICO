using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using DrMole.Presentation;
using DrMole.App;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DrMole.Editor
{
    // Captures the running product, including its real workbench and existing tools.
    // Deliberately does not create a substitute bench or alter the player's camera.
    public static class VRLaboratoryReview
    {
        const string DirectoryPath = "artifacts/vr-laboratory/review";
        const string DirectoryKey = "DrMole.VRLabReviewDirectory";
        const string SessionKey = "DrMole.VRLabReviewSession";
        const string AppendKey = "DrMole.VRLabAppendSeatedReview";

        [Serializable] sealed class View
        {
            public string name;
            public Vector3 eye, target, benchViewport;
            public float fieldOfView, nearClipPlane;
            public int cullingMask;
            public View(string name, Vector3 eye, Vector3 target, float fieldOfView)
            { this.name = name; this.eye = eye; this.target = target; this.fieldOfView = fieldOfView; }
        }
        [Serializable] sealed class ControllerPose
        {
            public string name;
            public bool tracked, active;
            public Vector3 positionInHead, forwardInHead;
        }
        [Serializable] sealed class Posture
        {
            public string name;
            public Vector3 headInRoom, benchInRoom, trackingFloorWorld;
            public bool digitalBenchActive, surroundActive, floatingWorktopVisible, originalWorkbenchVisible, originalLegsVisible, placementConfirmed;
            public string[] restingTools;
            public ControllerPose[] controllers;
        }
        [Serializable] sealed class CaptureReport
        {
            public string status, utc, unityVersion, session;
            public int frameCount;
            public float time;
            public bool playing, virtualRoomActive, liveBenchActive;
            public View[] views;
            public Posture[] postures;
            public string scope = "Mono Editor rendering of the running LabMain session. Cameras use room-local coordinates; the overview is a separate camera behind the player.";
        }

        [MenuItem("DrMole/VR Laboratory/Capture running room")]
        public static void CaptureRuntimeViews()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isPaused) throw new InvalidOperationException("Enter unpaused Play Mode before capturing the running lab.");
            var lab = Object.FindFirstObjectByType<LabBootstrap>();
            if (lab == null || !lab.InLab || lab.Environment == null || !lab.Environment.gameObject.activeInHierarchy)
                throw new InvalidOperationException("Open a new lab in VR mode before capturing it.");
            var kit = lab.Context.Toolkit;
            var bench = kit.Bench;
            var head = Camera.main;
            if (head == null || bench == null || !bench.gameObject.activeInHierarchy || bench.Mode != BenchMode.Digital)
                throw new InvalidOperationException("A player camera and active digital workbench are required for the workbench views.");
            var room = lab.Environment.transform;
            var eye = room.InverseTransformPoint(head.transform.position);
            var top = room.InverseTransformPoint(bench.transform.position);
            var forward = room.InverseTransformDirection(bench.transform.forward);
            var surround = lab.Environment.BenchSurround;
            if (top.y <= 0 || surround == null || !surround.gameObject.activeInHierarchy)
                throw new InvalidOperationException($"Workbench is outside its visible VR surround. Room-local head {eye}, tabletop {top}.");
            var worktop = lab.Environment.FloatingWorktop;
            bool floatingTopVisible = HasVisibleMesh(worktop);
            bool originalVisible = HasVisibleMesh(bench.transform.Find("Chemistry Art - Workbench"));
            bool legsVisible = HasVisibleMesh(bench.transform.Find("Legs"));
            if (!floatingTopVisible || originalVisible || legsVisible)
                throw new InvalidOperationException("The VR workbench capture requires the floating laboratory top with the original digital furniture hidden.");
            if (Vector3.Distance(worktop.position, bench.transform.position) > .001f || Quaternion.Angle(worktop.rotation, bench.transform.rotation) > .01f)
                throw new InvalidOperationException("The floating worktop must align with the live bench before capture.");
            bool seated = lab.Settings.Seated;
            bool append = SessionState.GetBool(AppendKey, false);
            string session = SessionState.GetString(SessionKey, "");
            string directory = SessionState.GetString(DirectoryKey, DirectoryPath);
            string path = Path.Combine(directory, "capture.json");
            Directory.CreateDirectory(directory);
            var report = new CaptureReport { session = session, views = Array.Empty<View>(), postures = Array.Empty<Posture>() };
            if (append)
            {
                report = JsonUtility.FromJson<CaptureReport>(File.ReadAllText(path));
                if (!seated || string.IsNullOrEmpty(session) || report.session != session || report.postures.Length != 1 || report.postures[0].name != "standing")
                    throw new InvalidOperationException("The seated capture needs the standing view from the same review session.");
            }
            var views = new List<View> {
                new View(seated ? "02-seated-forward" : "01-standing-forward", eye, top + forward + Vector3.up * .035f, 78),
                new View(seated ? "10-seated-workbench" : "08-workbench", eye, top + forward * .035f + Vector3.up * .035f, 72) };
            if (!append)
            {
                views.Add(new View("03-left-researcher", eye, new Vector3(-2.15f,.92f,1.25f), 68));
                views.Add(new View("04-right-researcher", eye, new Vector3(2.15f,.95f,1.25f), 68));
                views.Add(new View("05-rear-researcher", eye, new Vector3(2.25f,.82f,-1.2f), 68));
                views.Add(new View("06-wash-and-entry", eye, new Vector3(-1.7f,1.15f,-2.6f), 90));
                views.Add(new View("07-ceiling", eye, new Vector3(0,2.9f,.6f), 85));
                views.Add(new View("09-laboratory-overview", new Vector3(0,1.68f,-1.75f), new Vector3(0,1.12f,1.25f), 68));
            }
            var cameraObject = new GameObject("Temporary laboratory review camera", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            camera.enabled = false; camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = LabEnvironment.Background;
            camera.cullingMask = head.cullingMask; camera.farClipPlane = head.farClipPlane;
            camera.allowHDR = false; camera.allowMSAA = true; camera.stereoTargetEye = StereoTargetEyeMask.None;
            camera.aspect = 1.6f;
            try
            {
                foreach (var view in views)
                {
                    var origin = room.TransformPoint(view.eye); var target = room.TransformPoint(view.target);
                    camera.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(target - origin, Vector3.up));
                    camera.fieldOfView = view.fieldOfView;
                    camera.nearClipPlane = view.name.Contains("overview") ? .025f : head.nearClipPlane;
                    view.nearClipPlane = camera.nearClipPlane;
                    view.cullingMask = camera.cullingMask;
                    view.benchViewport = camera.WorldToViewportPoint(bench.transform.position);
                    if ((view.name.EndsWith("forward") || view.name.Contains("workbench") || view.name.Contains("overview")) && !InFrame(view.benchViewport))
                        throw new InvalidOperationException(view.name + " does not contain the real workbench center.");
                    if (view.name.Contains("overview"))
                    {
                        var front = room.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => room.InverseTransformPoint(r.bounds.center).z > 0).ToArray();
                        if (front.Length != 2 || front.Any(r => !InFrame(camera.WorldToViewportPoint(r.bounds.center))))
                            throw new InvalidOperationException("The overview must include both front researchers.");
                    }
                    Capture(camera, Path.Combine(directory, view.name + ".png"), 1600, 1000);
                }
                var posture = new Posture { name = seated ? "seated" : "standing", headInRoom = eye, benchInRoom = top,
                    trackingFloorWorld = room.position, digitalBenchActive = bench.IsOn, surroundActive = surround.gameObject.activeInHierarchy,
                    floatingWorktopVisible = floatingTopVisible, originalWorkbenchVisible = originalVisible, originalLegsVisible = legsVisible,
                    controllers = ControllerPoses(head.transform),
                    placementConfirmed = bench.CanMove, restingTools = kit.All.Where(t => t.IsOut && t.transform.IsChildOf(bench.transform)).Select(t => t.Id.ToString()).ToArray() };
                report.status = "CAPTURED"; report.utc = DateTime.UtcNow.ToString("o"); report.unityVersion = UnityEngine.Application.unityVersion;
                report.playing = UnityEngine.Application.isPlaying; report.frameCount = Time.frameCount; report.time = Time.time;
                report.virtualRoomActive = room.gameObject.activeInHierarchy; report.liveBenchActive = bench.gameObject.activeInHierarchy;
                report.postures = report.postures.Concat(new[] { posture }).ToArray();
                report.views = report.views.Concat(views).OrderBy(v => v.name, StringComparer.Ordinal).ToArray();
                File.WriteAllText(path, JsonUtility.ToJson(report, true) + "\n");
            }
            finally { Object.DestroyImmediate(cameraObject); }
        }

        static bool HasVisibleMesh(Transform root) => root != null && root.gameObject.activeInHierarchy
            && root.GetComponentsInChildren<MeshRenderer>().Any(r => r.enabled && !r.forceRenderingOff);

        static ControllerPose[] ControllerPoses(Transform head)
        {
            var poses = new List<ControllerPose>();
            foreach (bool left in new[] { true, false })
            {
                var controller = head.parent?.Find(left ? "Left Controller" : "Right Controller");
                if (controller == null) continue;
                poses.Add(new ControllerPose { name = controller.name, active = controller.gameObject.activeInHierarchy,
                    tracked = HandPoses.TryGetController(left, out _), positionInHead = head.InverseTransformPoint(controller.position),
                    forwardInHead = head.InverseTransformDirection(controller.forward) });
            }
            return poses.ToArray();
        }

        static bool InFrame(Vector3 point) => point.z > 0 && point.x > .02f && point.x < .98f && point.y > .02f && point.y < .98f;

        static void Capture(Camera camera, string path, int width, int height)
        {
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var previous = RenderTexture.active;
            Texture2D texture = null;
            try
            {
                camera.targetTexture = target; camera.aspect = (float)width / height; camera.Render();
                RenderTexture.active = target;
                texture = new Texture2D(width, height, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0,0,width,height),0,0); texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null; RenderTexture.active = previous;
                if (texture != null) Object.DestroyImmediate(texture);
                Object.DestroyImmediate(target);
            }
        }
    }
}
