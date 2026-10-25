using System.Collections;
using System.Collections.Generic;
using DrMole.Application;
using DrMole.Content;
using DrMole.Domain;
using DrMole.Interaction;
using DrMole.Platform.Common;
using DrMole.Platform.Pico;
using DrMole.Platform.Quest;
using DrMole.Presentation;
using UnityEngine;
using UnityEngine.XR.Management;

namespace DrMole.App
{
    public enum TargetRuntime { None, Pico, Quest }

    // Composition root: selects platform adapters from the active XR loader, builds services,
    // and constructs the lab. Product logic never branches on headset names beyond this point.
    public sealed class LabBootstrap : MonoBehaviour
    {
        // Scene objects that call PICO-native APIs. Disabled on the Quest path (also stripped at build time).
        public static readonly string[] PicoOnlyObjects =
        {
            "[PICO_MCP] Hand Left", "[PICO_MCP] Hand Right",
            "[PICO_MCP] Left Controller Model", "[PICO_MCP] Right Controller Model",
            "[PICO_MCP] Spatial Mesh", "[PICO_MCP] Plane",
        };

        [SerializeField] LabTheme theme;

        public LabTheme Theme
        {
            get => theme;
            set => theme = value;
        }

        LabContext _ctx;
        IPassthroughAdapter _passthrough;
        HandTrackingMonitor _tracking;
        GuidePanel _guide;
        BenchController _bench;
        BenchPlacement _placement;
        readonly List<GameObject> _stations = new List<GameObject>();
        bool _paused;

        public TargetRuntime Runtime { get; private set; }
        public LabContext Context => _ctx;

        public static TargetRuntime DetectRuntime()
        {
            var loader = XRGeneralSettings.Instance != null && XRGeneralSettings.Instance.Manager != null
                ? XRGeneralSettings.Instance.Manager.activeLoader
                : null;
            if (loader == null) return TargetRuntime.None;
            var name = loader.GetType().Name;
            if (name.Contains("PXR")) return TargetRuntime.Pico;
            if (name.Contains("OpenXR")) return TargetRuntime.Quest;
            return TargetRuntime.None;
        }

        void Start()
        {
            if (theme == null)
            {
                Debug.LogError("[DrMole] LabBootstrap has no LabTheme. Run DrMole > Setup Lab Scene.");
                enabled = false;
                return;
            }

            Runtime = DetectRuntime();
            if (Runtime == TargetRuntime.Quest)
                foreach (var name in PicoOnlyObjects)
                {
                    var go = GameObject.Find(name);
                    if (go != null) go.SetActive(false);
                }

            LabContent content;
            try
            {
                content = ContentLoader.LoadBundled();
            }
            catch (ContentException e)
            {
                Debug.LogError("[DrMole] Content failed to load: " + e.Message);
                enabled = false;
                return;
            }

            // Dev builds may run Draft content; release builds are blocked at build time if any remains.
            var policy = new ContentPolicy(allowDraft: Debug.isDebugBuild);
            _tracking = gameObject.AddComponent<HandTrackingMonitor>();
            var editor = new GraphEditor();
            var gate = new PreviewGate(editor);
            var samples = new SampleService(content.Catalog, content.Profiles, policy);
            var discoveries = new DiscoveryService(FileDiscoveryStore.Default(), content.Catalog, content.Profiles, policy);
            discoveries.Open();
            var guide = new GuideFlow(editor, samples, content.Catalog, "water", discoveries, "ethanol", "dimethyl-ether");

            var labRoot = new GameObject("[DrMole] Lab").transform;
            _ctx = new LabContext(content, editor, gate, samples, guide, _tracking, theme, labRoot);
            _ctx.Discoveries = discoveries;

            ConfigureCamera();
            Tooltip.Init(theme);
            BuildLab(content);
            _passthrough = CreatePassthrough();
            StartCoroutine(PlaceBenchWhenTracked());
            StartCoroutine(MonitorCapabilities());
        }

        void OnDestroy() => _ctx?.Guide.Dispose();

        ISurfaceSource CreateSurfaceSource()
        {
            var trackingSpace = Camera.main != null ? Camera.main.transform.parent : null;
            switch (Runtime)
            {
                case TargetRuntime.Pico: return new PicoSurfaceSource(trackingSpace);
                case TargetRuntime.Quest: return new QuestSurfaceSource();
                default:
#if UNITY_EDITOR
                    var simulated = SimulatedSurfaceSource.EditorMode;
                    if (simulated != SimulatedSurface.Off)
                        return new SimulatedSurfaceSource(simulated, Camera.main != null ? Camera.main.transform : null);
#endif
                    return null;
            }
        }

        IPassthroughAdapter CreatePassthrough()
        {
            switch (Runtime)
            {
                case TargetRuntime.Pico: return new PicoPassthroughAdapter();
                case TargetRuntime.Quest: return new QuestPassthroughAdapter();
                default: return null;
            }
        }

        void ConfigureCamera()
        {
            var cam = Camera.main;
            if (cam == null || Runtime == TargetRuntime.None) return;
            // Transparent clear so the compositor's passthrough shows behind the lab. No fake camera background.
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0, 0, 0, 0);
        }

        void BuildLab(LabContent content)
        {
            var head = Camera.main != null ? Camera.main.transform : null;
            _bench = BenchController.Create(_ctx, head);
            _placement = BenchPlacement.Create(_ctx, _bench, CreateSurfaceSource(), head);
            var bench = _bench.transform;

            _ctx.Workspace = WorkspacePresenter.Create(_ctx, bench);
            _ctx.Tray = RecoveryTray.Create(_ctx, bench, new Vector3(-0.33f, 0, 0.15f));
            var table = PeriodicTable.Create(_ctx, bench, new Vector3(-0.25f, 0.005f, -0.2f));
            var maker = MatterMaker.Create(_ctx, bench, new Vector3(0.12f, 0, 0.02f));
            var chamber = ThermalChamber.Create(_ctx, bench, new Vector3(0.29f, 0, 0.15f), new Vector3(0.29f, 0.07f, -0.07f));
            var lens = WhyLens.Create(_ctx, bench, new Vector3(0.41f, 0, 0.0f), chamber);
            maker.SampleMade += chamber.Show;
            var stand = ComparisonStand.Create(_ctx, bench, new Vector3(-0.07f, 0, 0.17f));
            var discoveries = DiscoveryCabinet.Create(_ctx, bench, new Vector3(-0.36f, 0.1f, 0.22f), maker, stand);

            bool drafts = content.DraftEntries().Count > 0;
            string badge = drafts ? "<color=#FFB000>DEV: unverified content</color>" : "Content: source-verified";
            _guide = GuidePanel.Create(_ctx, bench, new Vector3(0, 0.26f, 0.24f), badge);
            var menu = BuildHandMenu(stand, discoveries);

            _stations.Add(_ctx.Workspace.gameObject);
            _stations.Add(table.gameObject);
            _stations.Add(maker.gameObject);
            _stations.Add(chamber.gameObject);
            _stations.Add(lens.gameObject);
            _stations.Add(stand.gameObject);
            _stations.Add(discoveries.gameObject);
            _stations.Add(menu.gameObject);
            _stations.Add(GuideCue.Create(_ctx, bench, menu).gameObject);
        }

        // Palm-up menu replaces the buttons that used to sit on the bench and its stations.
        HandMenu BuildHandMenu(ComparisonStand stand, DiscoveryCabinet discoveries)
        {
            var guide = _ctx.Guide;
            var menu = HandMenu.Create(_ctx);
            bool Placed() => guide.Step != GuideStep.PlaceBench;
            menu.Add("Confirm bench", _bench.ConfirmPlacement, () => _bench.CanConfirm);
            menu.Add("Undo", () => _guide.Edit(new GraphCommand.Undo()), Placed);
            menu.Add("Reset", () => _guide.Edit(new GraphCommand.Reset()), Placed);
            menu.Add("Undock", _ctx.Workspace.Undock, () => _ctx.Workspace.HasDocked);
            menu.Add("Load comparison", stand.Load, Placed);
            menu.Add("Save discovery", discoveries.RequestSave, Placed);
            menu.Add("Skip intro", guide.Skip, () => Placed() && guide.Step != GuideStep.Sandbox);
            menu.Add("Replay intro", guide.Replay, () => guide.Step == GuideStep.Sandbox);
            menu.Add("Move bench", _bench.RequestMove, () => _bench.CanMove);
            menu.Add("Swap sides", () =>
            {
                _bench.Mirror();
                menu.LeftHanded = _bench.Mirrored;
            }, Placed);
            menu.AddToggle(_bench.transform, new Vector3(BenchController.Width / 2f - 0.05f, 0.03f, -BenchController.Depth / 2f + 0.02f));
            return menu;
        }

        IEnumerator PlaceBenchWhenTracked()
        {
            // Head pose is often zero for the first frames of an XR session.
            for (int i = 0; i < 60; i++)
            {
                var cam = Camera.main;
                if (cam != null && cam.transform.position.sqrMagnitude > 0.01f) break;
                yield return null;
            }
            _placement.Begin();
            var head = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            Debug.Log($"[DrMole] Lab ready. Runtime={Runtime} camera={(Camera.main != null ? Camera.main.name : "none")} " +
                      $"head={head} bench={_bench.transform.position} hands={_tracking.Hands.Availability}");
        }

        IEnumerator MonitorCapabilities()
        {
            var wait = new WaitForSeconds(1f);
            yield return wait;
            int tick = 0;
            while (true)
            {
                if (++tick == 10 && Camera.main != null)
                    Debug.Log($"[DrMole] 10s check: head={Camera.main.transform.position} bench={_bench.transform.position}");
                var messages = new List<string>();
                if (Runtime != TargetRuntime.None)
                {
                    var hands = _tracking.Hands;
                    if (hands.Availability == Availability.Unavailable)
                        messages.Add("Hand tracking is off or unsupported. Turn it on in system settings; this lab is built for hands.");

                    var passthrough = _passthrough != null ? _passthrough.Request(true) : new CapabilityState(Availability.Unknown);
                    bool missing = passthrough.Availability == Availability.Unavailable || passthrough.Availability == Availability.Denied;
                    SetPaused(missing);
                    if (missing) messages.Add("Passthrough is unavailable, so the tabletop lab is paused. " + passthrough.Reason);
                }
                _guide.SetStatus(string.Join("\n", messages));
                yield return wait;
            }
        }

        // Missing passthrough pauses tabletop interaction instead of inviting reaches toward unseen furniture.
        void SetPaused(bool paused)
        {
            if (paused == _paused) return;
            _paused = paused;
            if (paused) _ctx.Gate.InvalidateSpace();
            _placement.SetPaused(paused);
            foreach (var station in _stations) station.SetActive(!paused);
        }
    }
}
