#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DrMole.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DrMole.Tests
{
    public partial class VRLaboratoryTests
    {
        static readonly string[][] Routines = {
            new[] { "RaccoonWeigh", "RaccoonRecord", "RaccoonGoggles", "RaccoonThink" },
            new[] { "RabbitPipette", "RabbitShake", "RabbitListen", "RabbitStretch" },
            new[] { "HedgehogStir", "HedgehogInspect", "HedgehogDrowse", "HedgehogScratch" }
        };
        static readonly string[] RareClips = { "RaccoonCatch", null, "HedgehogFoam" };

        static Animation[] InCastOrder(Animation[] animations) => Routines.Select(names =>
            animations.Single(a => a[names[0]] != null)).ToArray();

        static void AssertRepertoire(Animation[] animations)
        {
            var ordered = InCastOrder(animations);
            for (int i = 0; i < ordered.Length; i++)
            {
                var expected = new List<string>(Routines[i]) { "WorkingRest" };
                if (RareClips[i] != null) expected.Add(RareClips[i]);
                var states = ordered[i].Cast<AnimationState>().ToArray();
                CollectionAssert.AreEquivalent(expected, states.Select(s => s.name).ToArray(), ordered[i].name);
                foreach (var state in states)
                {
                    Assert.IsNotNull(state.clip);
                    Assert.IsTrue(state.clip.legacy, state.name);
                    Assert.Greater(state.length, 0f);
                }
            }
        }

        [UnityTest]
        public IEnumerator Researchers_HaveDistinctMovingPosesAndRemainAtTheirStations()
        {
            yield return EnterVR();
            if (UnityEditor.SessionState.GetBool("DrMole.CheckResearcherFraming", false))
            {
                UnityEditor.SessionState.EraseBool("DrMole.CheckResearcherFraming");
                Assert.IsTrue(UnityEditor.EditorApplication.ExecuteMenuItem("DrMole/VR Laboratory/Check researcher camera framing"));
            }
            var animations = InCastOrder(_room.GetComponentsInChildren<Animation>(true));
            var stations = _room.GetComponentsInChildren<ResearcherStationProps>(true).ToDictionary(s => s.StationId);
            for (int i = 0; i < animations.Length; i++)
            {
                var animation = animations[i];
                var skin = animation.GetComponentInChildren<SkinnedMeshRenderer>();
                var bones = skin.bones;
                var rootPosition = animation.transform.position;
                var rootRotation = animation.transform.rotation;
                animation.cullingType = AnimationCullingType.AlwaysAnimate;
                SetPose(animation, "WorkingRest", 0f);
                var rest = bones.Select(b => b.localRotation).ToArray();
                var skeletonRoot = bones.Single(b => b.name == "Root");
                var restPosition = skeletonRoot.position;
                float restSole = i == 0 ? LowestSkinPoint(skin) : 0f;
                var authored = new Dictionary<string, List<Quaternion>>();
                var clips = Routines[i].Concat(RareClips[i] == null ? Array.Empty<string>() : new[] { RareClips[i] });
                foreach (var name in clips)
                {
                    var trajectory = new List<Quaternion>();
                    float strongest = 0f;
                    foreach (float phase in new[] { .2f, .4f, .6f, .8f })
                    {
                        SetPose(animation, name, phase);
                        for (int j = 0; j < bones.Length; j++)
                        {
                            trajectory.Add(bones[j].localRotation);
                            strongest = Mathf.Max(strongest, Quaternion.Angle(rest[j], bones[j].localRotation));
                        }
                        AssertSkinInsideCullingBounds(skin, name);
                        var displacement = skeletonRoot.position - restPosition;
                        Assert.Less(Vector3.ProjectOnPlane(displacement, Vector3.up).magnitude, .0005f, name + " has horizontal drift.");
                        if (name != "RaccoonCatch")
                            Assert.Less(Mathf.Abs(displacement.y), .0005f, name + " moves the feet.");
                        Assert.Less(Vector3.Distance(rootPosition, animation.transform.position), .0001f, name + " displaced its station.");
                        Assert.Less(Quaternion.Angle(rootRotation, animation.transform.rotation), .01f, name + " turned its station.");
                    }
                    Assert.Greater(strongest, 2f, name + " lacks visible skeletal action.");
                    foreach (var other in authored)
                        Assert.Greater(trajectory.Zip(other.Value, Quaternion.Angle).Max(), 1f, name + " duplicates " + other.Key);
                    if (name == "RaccoonCatch")
                    {
                        SetPose(animation, name, .56f);
                        Assert.That(LowestSkinPoint(skin) - restSole, Is.InRange(.035f, .052f), "The catch must lift the actual skinned soles off the perch.");
                        SetPose(animation, name, 1f);
                        Assert.AreEqual(restSole, LowestSkinPoint(skin), .001f, "The raccoon must land on the same perch.");
                    }
                    // Each clip holds its working pose through the handoff to the next activity.
                    SetPose(animation, name, 0f);
                    var beginning = bones.Select(b => b.localRotation).ToArray();
                    SetPose(animation, name, 1f);
                    for (int j = 0; j < bones.Length; j++)
                        Assert.Less(Quaternion.Angle(beginning[j], bones[j].localRotation), .5f, name + " has a loop seam.");
                    AssertToolHandoff(stations["C0" + (i + 1)], animation, name);
                    authored.Add(name, trajectory);
                }
                SetPose(animation, "WorkingRest", 0f);
            }
        }

        static void AssertToolHandoff(ResearcherStationProps station, Animation animation, string clip)
        {
            string propName;
            switch (clip)
            {
                case "RaccoonRecord": propName = "WritingPencil"; break;
                case "RabbitPipette": propName = "WorkingPipette"; break;
                case "RabbitShake": propName = "ShakingTube"; break;
                case "HedgehogStir": propName = "StirringRod"; break;
                default: return;
            }
            var prop = station.transform.Find(propName);
            Assert.IsNotNull(prop, clip + " requires " + propName);
            SetPose(animation, "WorkingRest", 0);
            station.Sample("WorkingRest", 0);
            var parked = prop.localPosition;
            var parkedRotation = prop.localRotation;
            foreach (float phase in new[] { 0f, .52f, 1f })
            {
                SetPose(animation, clip, phase);
                station.Sample(clip, phase);
                float distance = Vector3.Distance(prop.localPosition, parked);
                float angle = Quaternion.Angle(prop.localRotation, parkedRotation);
                if (phase == .52f)
                {
                    Assert.IsTrue(prop.GetComponentsInChildren<Renderer>().Any(r => r.enabled), propName + " lacks a visible mesh.");
                    Assert.IsTrue(distance > .01f || angle > 12f, propName + " stayed parked while the paw was working.");
                }
                else
                {
                    Assert.Less(distance, .0005f, propName + " missed its parked location at " + phase);
                    Assert.Less(angle, .1f, propName + " missed its parked orientation at " + phase);
                }
            }
        }

        static void AssertSkinInsideCullingBounds(SkinnedMeshRenderer skin, string clip)
        {
            var baked = new Mesh();
            try
            {
                skin.BakeMesh(baked);
                var envelope = skin.bounds;
                envelope.Expand(.002f);
                foreach (var vertex in baked.vertices)
                    if (!envelope.Contains(skin.transform.TransformPoint(vertex)))
                        Assert.Fail(clip + " has posed vertices outside the renderer culling volume.");
            }
            finally { UnityEngine.Object.DestroyImmediate(baked); }
        }

        static float LowestSkinPoint(SkinnedMeshRenderer skin)
        {
            var baked = new Mesh();
            try
            {
                skin.BakeMesh(baked);
                return baked.vertices.Min(v => skin.transform.TransformPoint(v).y);
            }
            finally { UnityEngine.Object.DestroyImmediate(baked); }
        }

        static void SetPose(Animation animation, string name, float phase)
        {
            animation.Stop();
            var state = animation[name];
            state.speed = 0;
            state.enabled = true;
            state.weight = 1;
            state.time = phase * state.length;
            animation.Sample();
        }

        const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        sealed class PerformanceProbe
        {
            readonly object target;
            readonly PropertyInfo clip, phase, transition, rare;
            public readonly ResearcherStationProps Station;
            public readonly Func<float,bool,bool,bool> Tick;
            public PerformanceProbe(object target)
            {
                this.target = target;
                var type = target.GetType();
                Station = (ResearcherStationProps)type.GetField("_station", Members).GetValue(target);
                clip = type.GetProperty("CurrentClip", Members);
                phase = type.GetProperty("NormalizedPhase", Members);
                transition = type.GetProperty("TransitionWeight", Members);
                rare = type.GetProperty("IsRare", Members);
                Tick = (Func<float,bool,bool,bool>)type.GetMethod("Tick", Members).CreateDelegate(typeof(Func<float,bool,bool,bool>), target);
            }
            public string Clip => (string)clip.GetValue(target);
            public float Phase => (float)phase.GetValue(target);
            public float Transition => (float)transition.GetValue(target);
            public bool IsRare => (bool)rare.GetValue(target);
        }

        PerformanceProbe[] ReadPerformances()
        {
            var cast = (Array)_room.GetType().GetField("_performances", Members).GetValue(_room);
            Assert.AreEqual(3, cast.Length);
            return cast.Cast<object>().Select(p => new PerformanceProbe(p)).ToArray();
        }

        void EnableTestVisibility()
        {
            _room.SendMessage("OnApplicationFocus", true);
            _room.SendMessage("OnApplicationPause", false);
            _room.SetAmbientPaused(false);
            Assert.IsFalse(_room.AmbientMotionStopped);
        }

        [UnityTest]
        public IEnumerator Researchers_ResetBothActiveRarePropsWhenMotionStops()
        {
            yield return EnterVR();
            EnableTestVisibility();
            var performances = ReadPerformances();
            foreach (var actor in performances.Where(p => p.Station.EventVisual != null))
            {
                var visual = actor.Station.EventVisual;
                var localPosition = visual.localPosition;
                var localRotation = visual.localRotation;
                var localScale = visual.localScale;
                for (int i = 0; i < 400 && !(actor.IsRare && actor.Phase >= .5f); i++)
                    actor.Tick(.1f, true, true);
                Assert.IsTrue(actor.IsRare && actor.Station.EventVisible, actor.Station.StationId);
                _lab.Settings.ReducedMotion = true;
                yield return AssertRestAndClearedDust();
                Assert.IsFalse(actor.Station.EventVisible);
                Assert.Less(Vector3.Distance(localPosition, visual.localPosition), .001f);
                Assert.Less(Quaternion.Angle(localRotation, visual.localRotation), .1f);
                Assert.Less(Vector3.Distance(localScale, visual.localScale), .001f);
                _lab.Settings.ReducedMotion = false;
                yield return null;
            }
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Researchers_SelectVariedRoutinesBlendAndRespectSharedEventCooldown()
        {
            yield return EnterVR();
            EnableTestVisibility();
            var type = _room.GetType();
            var performances = ReadPerformances();
            var tickRoom = (Action<float,bool>)type.GetMethod("TickResearchers", Members).CreateDelegate(typeof(Action<float,bool>), _room);
            var stations = performances.ToDictionary(p => p.Station.StationId, p => p.Station);
            CollectionAssert.AreEquivalent(new[] { "C01", "C02", "C03" }, stations.Keys);
            Assert.IsNull(stations["C02"].EventVisual);
            var visibleEvents = new HashSet<string>();
            var sequences = performances.Select(p => new List<string>()).ToArray();
            var timings = new List<float>();
            var rareSeen = new HashSet<string>();
            var seen = new HashSet<string>();
            var previous = new string[3];
            var blendSeen = new bool[3];
            const float step = .1f;
            for (int stepIndex = 0; stepIndex < 12000; stepIndex++)
            {
                tickRoom(step, false);
                int concurrentRare = 0;
                for (int actor = 0; actor < performances.Length; actor++)
                {
                    var p = performances[actor];
                    if (p.Transition > .01f && p.Transition < .99f) blendSeen[actor] = true;
                    if (p.IsRare) concurrentRare++;
                    string clip = p.Clip;
                    if (string.IsNullOrEmpty(clip) || clip == "WorkingRest") continue;
                    seen.Add(clip);
                    if (clip != previous[actor] && !p.IsRare) sequences[actor].Add(clip);
                    if (p.IsRare && p.Phase >= .46f && p.Phase <= .54f)
                    {
                        var station = stations[clip == "RaccoonCatch" ? "C01" : "C03"];
                        Assert.IsTrue(station.EventVisible, clip + " reached its action without a visible prop response.");
                        Assert.IsNotNull(station.EventVisual);
                        Assert.IsTrue(station.EventVisual.GetComponentsInChildren<Renderer>().Any(r => r.enabled), clip);
                        visibleEvents.Add(clip);
                    }
                    if (clip != previous[actor] && p.IsRare)
                    {
                        Assert.Contains(clip, RareClips);
                        rareSeen.Add(clip);
                        timings.Add(step * stepIndex);
                    }
                    previous[actor] = clip;
                }
                Assert.LessOrEqual(concurrentRare, 1, "Both rare station events played together.");
                if (seen.Count == 14 && timings.Count >= 3 && rareSeen.Count == 2 && visibleEvents.Count == 2 && concurrentRare == 0 && blendSeen.All(v => v)) break;
            }
            CollectionAssert.AreEquivalent(Routines.SelectMany(r => r).Concat(RareClips.Where(c => c != null)).ToList(), seen);
            CollectionAssert.AreEquivalent(RareClips.Where(c => c != null).ToArray(), rareSeen);
            CollectionAssert.AreEquivalent(rareSeen, visibleEvents);
            foreach (var sequence in sequences)
            {
                for (int j = 1; j < sequence.Count; j++) Assert.AreNotEqual(sequence[j - 1], sequence[j]);
                for (int j = 0; j + 4 <= sequence.Count; j += 4)
                    Assert.AreEqual(4, sequence.Skip(j).Take(4).Distinct().Count(), "Shuffled bag reused an activity before all four were visited.");
            }
            Assert.GreaterOrEqual(timings.Count, 3, "The room must schedule another rare event after its cooldown.");
            for (int i = 1; i < timings.Count; i++) Assert.GreaterOrEqual(timings[i] - timings[i - 1], 74.9f);
            Assert.IsTrue(blendSeen.All(v => v), "Each independently scheduled actor needs an observable blend.");
            foreach (var performance in performances)
            {
                var clip = performance.Clip;
                var phase = performance.Phase;
                performance.Tick(.1f, false, false);
                Assert.AreEqual(clip, performance.Clip);
                Assert.AreEqual(phase, performance.Phase, .0001f, "An offscreen researcher continued sampling.");
            }
            if (UnityEditor.SessionState.GetBool("DrMole.CaptureResearchers", false))
            {
                UnityEditor.SessionState.EraseBool("DrMole.CaptureResearchers");
                Assert.IsTrue(UnityEditor.EditorApplication.ExecuteMenuItem("DrMole/VR Laboratory/Capture researcher performances"));
            }
        }
    }
}
#endif
