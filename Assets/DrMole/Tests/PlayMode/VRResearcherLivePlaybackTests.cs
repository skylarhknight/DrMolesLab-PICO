#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using DrMole.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DrMole.Tests
{
    public partial class VRLaboratoryTests
    {
        [UnityTest]
        public IEnumerator Researchers_VisibleSkinAnimatesDuringLiveFramesAndRestsWithReducedMotion()
        {
            yield return EnterVR();
            EnableTestVisibility();
            var station = _room.GetComponentsInChildren<ResearcherStationProps>().Single(s => s.StationId == "C01");
            var skin = station.transform.parent.GetComponentInChildren<SkinnedMeshRenderer>();
            Assert.IsNotNull(skin);
            var joints = skin.bones;
            var cam = new GameObject("Live researcher playback test camera").AddComponent<Camera>();
            var target = new RenderTexture(160,160,24,RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(target.width,target.height,TextureFormat.RGBA32,false);
            int previousLayer = skin.gameObject.layer, renderedFrames = 0;
            bool previousMotion = _lab.Settings.ReducedMotion;
            const int actorLayer = 30;
            void Completed(ScriptableRenderContext context, Camera rendered) { if (rendered == cam) renderedFrames++; }
            try
            {
                // Isolate the real skinned renderer so moving props, hands, UI and dust cannot pass the pixel check.
                Assert.IsFalse(Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                    .Any(r => r != skin && r.gameObject.layer == actorLayer), "The capture layer must be unoccupied.");
                skin.gameObject.layer = actorLayer;
                cam.cullingMask = 1 << actorLayer;
                cam.targetTexture = target; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
                cam.allowHDR = false; cam.allowMSAA = false; cam.stereoTargetEye = StereoTargetEyeMask.None;
                cam.fieldOfView = 43; cam.nearClipPlane = .03f; cam.farClipPlane = 4;
                var center = station.transform.TransformPoint(new Vector3(0,.10f,-.43f));
                cam.transform.SetPositionAndRotation(center + station.transform.forward * 1.4f + Vector3.up * .20f,
                    Quaternion.LookRotation(-station.transform.forward * 1.4f - Vector3.up * .20f));
                RenderPipelineManager.endCameraRendering += Completed;
                _lab.Settings.ReducedMotion = true;
                yield return WaitForLiveCameraFrames(() => renderedFrames, 3);
                Assert.IsTrue(_room.AmbientMotionStopped);
                var rest = LivePixels(target,pixels);
                Assert.Greater(rest.Count(p => p.r > 12 || p.g > 12 || p.b > 12), 300, "The real researcher must be in the isolated camera view.");
                var restAngles = joints.Select(b => b.localRotation).ToArray();
                var lastAngles = (Quaternion[])restAngles.Clone();
                var lastPixels = rest;
                _lab.Settings.ReducedMotion = false;
                int consecutive = 0, lastRender = renderedFrames;
                float deadline = Time.realtimeSinceStartup + 16f, lastRead = Time.realtimeSinceStartup;
                while (consecutive < 2 && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                    // Read successive samples from independently completed renders. Unity owns playback and rendering.
                    if (renderedFrames <= lastRender || Time.realtimeSinceStartup - lastRead < .085f) continue;
                    lastRender = renderedFrames; lastRead = Time.realtimeSinceStartup;
                    var current = LivePixels(target,pixels);
                    bool moved = MaxJointChange(joints,lastAngles) > .12f && ChangedPixels(lastPixels,current) >= 6;
                    consecutive = moved ? consecutive + 1 : 0;
                    for (int i = 0; i < joints.Length; i++) lastAngles[i] = joints[i].localRotation;
                    lastPixels = current;
                }
                Assert.AreEqual(2, consecutive, "Two successive live samples must change both bone pose and rendered skin pixels.");
                _lab.Settings.ReducedMotion = true;
                yield return WaitForLiveCameraFrames(() => renderedFrames, 3);
                Assert.IsTrue(_room.AmbientMotionStopped);
                Assert.Less(MaxJointChange(joints,restAngles), .06f, "Reduced Motion must return to the original rest pose.");
                var stopped = LivePixels(target,pixels);
                Assert.LessOrEqual(ChangedPixels(rest,stopped), 3, "The resting skin should render as at the beginning.");
                yield return WaitForLiveCameraFrames(() => renderedFrames, 5);
                Assert.LessOrEqual(ChangedPixels(stopped,LivePixels(target,pixels)), 3, "The skin must stay still across more rendered frames.");
            }
            finally
            {
                RenderPipelineManager.endCameraRendering -= Completed;
                _lab.Settings.ReducedMotion = previousMotion;
                skin.gameObject.layer = previousLayer;
                cam.enabled = false; cam.targetTexture = null;
                target.Release();
                Object.Destroy(cam.gameObject); Object.Destroy(target); Object.Destroy(pixels);
            }
        }

        static IEnumerator WaitForLiveCameraFrames(Func<int> count, int required)
        {
            int first = count();
            float deadline = Time.realtimeSinceStartup + 5f;
            while (count() - first < required && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(count() - first, required, "The SRP must render actual camera frames during this Play Mode test.");
        }

        static Color32[] LivePixels(RenderTexture target, Texture2D readback)
        {
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);
                return readback.GetPixels32();
            }
            finally { RenderTexture.active = previous; }
        }

        static float MaxJointChange(Transform[] joints, Quaternion[] previous)
        {
            float max = 0;
            for (int i = 0; i < joints.Length; i++)
                max = Mathf.Max(max,Quaternion.Angle(joints[i].localRotation,previous[i]));
            return max;
        }

        static int ChangedPixels(Color32[] previous, Color32[] current)
        {
            int count = 0;
            for (int i = 0; i < previous.Length; i++)
                if (Math.Abs(previous[i].r-current[i].r)>6 || Math.Abs(previous[i].g-current[i].g)>6
                    || Math.Abs(previous[i].b-current[i].b)>6) count++;
            return count;
        }
    }
}
#endif
