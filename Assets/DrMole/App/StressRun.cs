using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using DrMole.Domain;
using DrMole.Presentation;
using Unity.Profiling;
using UnityEngine;

namespace DrMole.App
{
    // Development-build load test for the F19 electron view at the CHEMISTRY "Performance" engineering load:
    // 128 workspace atoms in four models (two decanes, two 1-hydroxydecan-2-ones for pi pairs, lone pairs and polar
    // bonds). Measures the same settled scene with electrons off and on, twice, and logs "[DrMole] Stress:" lines plus
    // a JSON report in persistentDataPath/stress. Runs in its own session and discovery folders, so the user's saved
    // lab and settings are untouched. Launch on device:
    //   adb shell am start -n com.drmoleslab.pico/com.unity3d.player.UnityPlayerGameActivity --es drmole_stress electrons
    // In the Editor or a desktop player: the -drmoleStress command-line argument.
    public sealed class StressRun : MonoBehaviour
    {
        public const string Extra = "drmole_stress";
        const float SettleTimeout = 25f;
        const int MaxSamples = 4096;

        public LabBootstrap Lab;
        public float PhaseWarmup = 3f;
        public float PhaseSeconds = 20f;
        public int Cycles = 2;
        // Null: Folder (persistentDataPath cannot be read in a field initializer).
        public string ReportFolder;
        public bool Done { get; private set; }
        public int PhaseCount => _report != null ? _report.phases.Count : 0;
        public (string phase, int atoms, int models, int clouds, int dots, int coreShells, int frames) Phase(int i)
        {
            var p = _report.phases[i];
            return (p.phase, p.atoms, p.models, p.clouds, p.dots, p.coreShells, p.frames);
        }
        public string ReportPath => Path.Combine(ReportFolder ?? Folder, "stress-report.json");

        public static string Folder => Path.Combine(UnityEngine.Application.persistentDataPath, "stress");

        public static bool Requested()
        {
            if (!Debug.isDebugBuild) return false;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-drmoleStress") >= 0) return true;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var intent = activity.Call<AndroidJavaObject>("getIntent"))
                    return !string.IsNullOrEmpty(intent.Call<string>("getStringExtra", Extra));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DrMole] Stress: could not read the launch intent: " + e.Message);
            }
#endif
            return false;
        }

        [Serializable]
        sealed class PhaseReport
        {
            public string phase;
            public int cycle;
            public int frames;
            public float seconds;
            public float refreshHz;
            public float frameP50Ms, frameP95Ms, frameMaxMs;
            public float droppedFraction;
            public float mainThreadP95Ms;
            public float gpuP95Ms;
            public float electronsP50Ms, electronsP95Ms;
            public long drawCalls, batches, setPassCalls, triangles;
            public int atoms, models, clouds, dots, coreShells;
        }

        [Serializable]
        sealed class Report
        {
            public string device, unity, startedUtc;
            public List<PhaseReport> phases = new List<PhaseReport>();
        }

        readonly float[] _frame = new float[MaxSamples];
        readonly float[] _main = new float[MaxSamples];
        readonly float[] _gpu = new float[MaxSamples];
        readonly float[] _electrons = new float[MaxSamples];
        readonly FrameTiming[] _timing = new FrameTiming[1];
        int _count;
        bool _sampling;
        Report _report;
        ProfilerRecorder _mainThread, _electronPlace, _drawCalls, _batches, _setPass, _triangles;

        void OnEnable()
        {
            _mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
            _electronPlace = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, ElectronOverlay.PlaceMarkerName, 15);
            _drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            _batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            _setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            _triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
        }

        void OnDisable()
        {
            _mainThread.Dispose();
            _electronPlace.Dispose();
            _drawCalls.Dispose();
            _batches.Dispose();
            _setPass.Dispose();
            _triangles.Dispose();
        }

        IEnumerator Start()
        {
            float waited = 0f;
            while ((Lab.Title == null || !Lab.Title.IsOpen) && waited < 60f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Lab.NewLab();
            var ctx = Lab.Context;
            ctx.Guide.Skip();
            ctx.Workspace.ShowElectrons = false;
            yield return null;

            var head = Camera.main != null ? Camera.main.transform : null;
            var origin = head != null ? head.position : Vector3.up * 1.5f;
            var forward = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (forward.sqrMagnitude < 0.5f) forward = Vector3.forward;
            var right = Vector3.Cross(Vector3.up, forward);
            for (int m = 0; m < 4; m++)
            {
                var graph = m % 2 == 0 ? Decane("m" + m) : HydroxyDecanone("m" + m);
                var result = ctx.Editor.Apply(new GraphCommand.AddModel(graph.graph), ctx.Editor.Current.Revision);
                if (!result.Ok)
                {
                    Debug.LogError("[DrMole] Stress: model rejected: " + result.Detail);
                    yield break;
                }
                var center = origin + forward * 1.2f + Vector3.up * (0.25f - m * 0.17f);
                foreach (var pair in graph.positions)
                    ctx.Workspace.SetPose(result.IdMap[pair.Key],
                        center + (right * pair.Value.x + Vector3.up * pair.Value.y + forward * pair.Value.z) * LabMetrics.MetersPerAngstrom);
            }

            // Views appear on the next sync; wait for all 128 before waiting for the geometry to settle.
            waited = 0f;
            while (waited < SettleTimeout && (AtomCount(ctx.Workspace) < ctx.Editor.Current.Atoms.Count || !AllSettled(ctx.Workspace)))
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Debug.Log($"[DrMole] Stress: {AtomCount(ctx.Workspace)} atoms in {ModelCount(ctx.Workspace)} models, " +
                      $"settled={AllSettled(ctx.Workspace)} after {waited:0.0} s");

            var report = _report = new Report
            {
                device = SystemInfo.deviceModel + " / " + SystemInfo.graphicsDeviceName,
                unity = UnityEngine.Application.unityVersion,
                startedUtc = DateTime.UtcNow.ToString("o"),
            };
            for (int cycle = 0; cycle < Cycles; cycle++)
                foreach (bool on in new[] { false, true })
                {
                    ctx.Workspace.ShowElectrons = on;
                    yield return new WaitForSecondsRealtime(PhaseWarmup);
                    _count = 0;
                    _sampling = true;
                    float start = Time.unscaledTime;
                    yield return new WaitForSecondsRealtime(PhaseSeconds);
                    _sampling = false;
                    var phase = Summarize(on ? "electrons-on" : "electrons-off", cycle, Time.unscaledTime - start, ctx.Workspace);
                    report.phases.Add(phase);
                    Debug.Log("[DrMole] Stress: " + JsonUtility.ToJson(phase));
                }
            ctx.Workspace.ShowElectrons = false;

            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath) ?? ".");
            File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true));
            Debug.Log("[DrMole] Stress: done, report " + ReportPath);
            Done = true;
        }

        void Update()
        {
            if (!_sampling || _count >= MaxSamples) return;
            FrameTimingManager.CaptureFrameTimings();
            float gpu = FrameTimingManager.GetLatestTimings(1, _timing) > 0 ? (float)_timing[0].gpuFrameTime : 0f;
            _frame[_count] = Time.unscaledDeltaTime * 1000f;
            _main[_count] = _mainThread.LastValue * 1e-6f;
            _electrons[_count] = _electronPlace.LastValue * 1e-6f;
            _gpu[_count] = gpu;
            _count++;
        }

        PhaseReport Summarize(string name, int cycle, float seconds, WorkspacePresenter workspace)
        {
            float refresh = RefreshRate();
            float interval = 1000f / refresh;
            int dropped = 0;
            for (int i = 0; i < _count; i++) if (_frame[i] > interval * 1.5f) dropped++;
            var phase = new PhaseReport
            {
                phase = name,
                cycle = cycle,
                frames = _count,
                seconds = seconds,
                refreshHz = refresh,
                frameP50Ms = Percentile(_frame, _count, 0.5f),
                frameP95Ms = Percentile(_frame, _count, 0.95f),
                frameMaxMs = Percentile(_frame, _count, 1f),
                droppedFraction = _count > 0 ? (float)dropped / _count : 0f,
                mainThreadP95Ms = Percentile(_main, _count, 0.95f),
                gpuP95Ms = Percentile(_gpu, _count, 0.95f),
                electronsP50Ms = Percentile(_electrons, _count, 0.5f),
                electronsP95Ms = Percentile(_electrons, _count, 0.95f),
                drawCalls = _drawCalls.LastValue,
                batches = _batches.LastValue,
                setPassCalls = _setPass.LastValue,
                triangles = _triangles.LastValue,
                atoms = AtomCount(workspace),
                models = ModelCount(workspace),
            };
            foreach (var overlay in workspace.ElectronOverlays)
            {
                phase.clouds += overlay.CloudCount;
                phase.dots += overlay.DotCount;
                phase.coreShells += overlay.CoreShells;
            }
            return phase;
        }

        static float RefreshRate()
        {
            float hz = 0f;
            var displays = new List<UnityEngine.XR.XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(displays);
            foreach (var display in displays)
            {
                if (display.running && display.TryGetDisplayRefreshRate(out float rate))
                {
                    hz = rate;
                    break;
                }
            }
            if (hz < 1f) hz = (float)Screen.currentResolution.refreshRateRatio.value;
            return hz > 1f ? hz : 72f;
        }

        // Sorts a copy of the first count samples; called once per phase, not per frame.
        static float Percentile(float[] samples, int count, float p)
        {
            if (count == 0) return 0f;
            var sorted = new float[count];
            Array.Copy(samples, sorted, count);
            Array.Sort(sorted);
            return sorted[Mathf.Clamp(Mathf.CeilToInt(p * count) - 1, 0, count - 1)];
        }

        static bool AllSettled(WorkspacePresenter workspace)
        {
            foreach (var model in workspace.Models) if (!workspace.IsSettled(model)) return false;
            return true;
        }

        static int AtomCount(WorkspacePresenter workspace)
        {
            int n = 0;
            foreach (var model in workspace.Models) n += model.Atoms.Count;
            return n;
        }

        static int ModelCount(WorkspacePresenter workspace)
        {
            int n = 0;
            foreach (var _ in workspace.Models) n++;
            return n;
        }

        // Start poses in angstroms (x along the chain, y up, z toward the viewer's forward); the geometry rules relax them.
        sealed class Built
        {
            public MolecularGraph graph;
            public readonly Dictionary<string, Vector3> positions = new Dictionary<string, Vector3>();
        }

        // C10H22: 32 atoms, sigma pairs and core shells only.
        static Built Decane(string prefix) => Chain(prefix, ketoneAt: -1, hydroxyAt: -1);

        // 1-hydroxydecan-2-one, C10H20O2: 32 atoms with a C=O pi pair, four O lone pairs and polar C-O/O-H bonds.
        static Built HydroxyDecanone(string prefix) => Chain(prefix, ketoneAt: 1, hydroxyAt: 0);

        static Built Chain(string prefix, int ketoneAt, int hydroxyAt)
        {
            const int carbons = 10;
            var built = new Built();
            var atoms = new List<Atom>();
            var bonds = new List<Bond>();
            int h = 0;
            void Add(string id, Element e, Vector3 at)
            {
                atoms.Add(new Atom(id, e));
                built.positions[id] = at;
            }
            void Hydrogen(string parent, Vector3 at)
            {
                string id = prefix + "H" + h++;
                Add(id, Element.H, at);
                bonds.Add(new Bond(parent + id, parent, id));
            }
            for (int i = 0; i < carbons; i++)
            {
                string c = prefix + "C" + i;
                var at = new Vector3((i - (carbons - 1) * 0.5f) * 1.27f, i % 2 == 0 ? 0.42f : -0.42f, 0f);
                Add(c, Element.C, at);
                if (i > 0) bonds.Add(new Bond(prefix + "C" + (i - 1) + c, prefix + "C" + (i - 1), c));
                float side = i % 2 == 0 ? 1f : -1f;
                int hydrogens = i == 0 || i == carbons - 1 ? 3 : 2;
                if (i == ketoneAt)
                {
                    string o = prefix + "O" + i;
                    Add(o, Element.O, at + new Vector3(0f, 1.2f * side, 0f));
                    bonds.Add(new Bond(c + o, c, o, 2));
                    hydrogens = 0;
                }
                if (i == hydroxyAt)
                {
                    string o = prefix + "O" + i;
                    Add(o, Element.O, at + new Vector3(-0.8f, 1.0f * side, 0f));
                    bonds.Add(new Bond(c + o, c, o));
                    Hydrogen(o, at + new Vector3(-1.6f, 1.3f * side, 0.3f));
                    hydrogens--;
                }
                var offsets = new[] { new Vector3(0f, 0.6f * side, 0.9f), new Vector3(0f, 0.6f * side, -0.9f), new Vector3(-0.9f, 0.3f * side, 0f) };
                for (int k = 0; k < hydrogens; k++) Hydrogen(c, at + offsets[k]);
            }
            built.graph = new MolecularGraph(atoms, bonds);
            return built;
        }
    }
}
