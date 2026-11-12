using System.Collections;
using System.Collections.Generic;
using System.Globalization;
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

        SandboxHints _hints;
        LabContext _ctx;
        IPassthroughAdapter _passthrough;
        HandTrackingMonitor _tracking;
        GuidePanel _guide;
        BenchController _bench;
        BenchPlacement _placement;
        Transform _frame;
        Toolkit _kit;
        ToolkitPanel _toolkitPanel;
        ExperimentLibrary _library;
        ReactionStation _reactionStation;
        HandMenu _menu;
        DiscoveryCabinet _cabinet;
        TitleScreen _title;
        LabAmbience _ambience;
        LabEnvironment _environment;
        ModelMagnifier _magnifier;
        public ModelMagnifier Magnifier => _magnifier;
        // F17 depth occlusion and room anchors (null without a headset runtime unless a test supplies them).
        IDepthOcclusion _depth;
        IRoomAnchors _anchors;
        public static IDepthOcclusion DepthOverride;
        public static IRoomAnchors AnchorsOverride;
        public IDepthOcclusion Depth => _depth;
        // The anchor at this lab's spot in the room, once the headset kept one (saved with the session).
        string _spotId;
        public string SpotId => _spotId;
        // What Settings > Room and view says about the spot.
        string _spotState = "";
        public string SpotState => _spotState;
        // Bumped by every New Lab and Load Lab, so a late anchor result never moves or replaces a different lab.
        int _labToken;
        // F01: the mode currently shown (null until first applied).
        bool? _virtual;
        // VR starts at a workbench without overwriting the user's optional MR bench preference.
        bool _vrAutomaticBench;
        public bool VirtualLab => _virtual == true;
        public LabEnvironment Environment => _environment;
        readonly LabSettings _settings = new LabSettings();
        ILabSessionStore _session;
        string _savedLab;
        // F16: why the last autosave failed (low storage, unwritable folder), shown until a save succeeds.
        string _saveProblem;
        public string SaveProblem => _saveProblem;
        // A one-off message (restore problem, unavailable experiment) kept on the guide panel for NoticeSeconds; the
        // capability check rewrites the panel every second, so these go through it.
        string _notice;
        float _noticeUntil;
        const float NoticeSeconds = 12f;

        void Notice(string text)
        {
            _notice = text;
            _noticeUntil = Time.unscaledTime + NoticeSeconds;
            _guide.SetStatus(text);
        }
        // A lab is running (New Lab or Load Lab chosen); false while the start screen is up.
        bool _inLab;
        // Hidden while passthrough is missing; tools are paused through the toolkit.
        readonly List<GameObject> _pausable = new List<GameObject>();
        bool _paused;

        // Test hook: where the lab session is saved (app-private storage when null).
        public static string SessionDirectoryOverride;
        // Test hook: where discoveries and progress are saved (app-private storage when null).
        public static string DiscoveryDirectoryOverride;
        const float AutosaveInterval = 10f;

        public TargetRuntime Runtime { get; private set; }
        public LabContext Context => _ctx;
        public TitleScreen Title => _title;
        public ExperimentLibrary Library => _library;
        public LabSettings Settings => _settings;
        public LabAmbience Ambience => _ambience;
        public bool InLab => _inLab;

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
            // Development stress run (StressRun): separate session and discovery folders keep the user's lab untouched.
            bool stress = StressRun.Requested();
            if (stress)
            {
                SessionDirectoryOverride = System.IO.Path.Combine(StressRun.Folder, "session");
                DiscoveryDirectoryOverride = System.IO.Path.Combine(StressRun.Folder, "discoveries");
                System.IO.Directory.CreateDirectory(SessionDirectoryOverride);
                System.IO.Directory.CreateDirectory(DiscoveryDirectoryOverride);
            }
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
                // F16: never a silent empty room. The board says what failed and what to do.
                Debug.LogError("[DrMole] Content failed to load: " + e.Message);
                ConfigureCamera();
                StartupProblem.Show(theme, "Dr. Mole's Lab could not load its chemistry content, so the lab cannot open.",
                    "Reinstall or update the app. Your saved discoveries are kept on the headset. Detail: " + e.Message);
                enabled = false;
                return;
            }

            // Dev builds may run Draft content; release builds are blocked at build time if any remains.
            var policy = new ContentPolicy(allowDraft: Debug.isDebugBuild);
            _tracking = gameObject.AddComponent<HandTrackingMonitor>();
            var editor = new GraphEditor();
            var gate = new PreviewGate(editor);
            var samples = new SampleService(content.Catalog, content.Profiles, policy);
            var store = DiscoveryDirectoryOverride != null ? new FileDiscoveryStore(DiscoveryDirectoryOverride) : FileDiscoveryStore.Default();
            var discoveries = new DiscoveryService(store, content.Catalog, content.Profiles, policy);
            discoveries.Open();
            var guide = new GuideFlow(editor, samples, content.Catalog, "water", discoveries, "ethanol", "dimethyl-ether");

            var labRoot = new GameObject("[DrMole] Lab").transform;
            _ctx = new LabContext(content, editor, gate, samples, guide, _tracking, theme, labRoot);
            _ctx.Discoveries = discoveries;
            _ctx.Reactions = new ReactionService(editor, content);
            _ctx.Experiments = new ExperimentRunner(editor, samples, content, discoveries, _ctx.Reactions);
            _hints = new SandboxHints(editor, _settings.HintsDone) { Enabled = _settings.Hints };
            _hints.Changed += () => { if (!stress && _settings.HintsDone != _hints.DoneMask) _settings.HintsDone = _hints.DoneMask; };
            _ctx.Hints = _hints;
            _session = SessionDirectoryOverride != null
                ? new FileLabSessionStore(SessionDirectoryOverride)
                : FileLabSessionStore.Default();
            _settings.Apply();

            ConfigureCamera();
            Tooltip.Init(theme);
            _passthrough = CreatePassthrough();
            _depth = DepthOverride ?? CreateDepth();
            _anchors = AnchorsOverride ?? CreateAnchors();
            BuildLab(content);
            StartCoroutine(StartWhenTracked());
            StartCoroutine(MonitorCapabilities());
            StartCoroutine(Autosave());
            if (stress) gameObject.AddComponent<StressRun>().Lab = this;
        }

        void OnDestroy()
        {
            _ctx?.Guide.Dispose();
            _ctx?.Experiments?.Dispose();
        }

        // Headsets suspend or kill apps without a clean quit, so the session is also saved on pause and focus loss.
        void OnApplicationPause(bool paused)
        {
            if (!paused) return;
            CancelInteractions();
            SaveSession();
        }

        void OnApplicationFocus(bool focused)
        {
            if (focused) return;
            CancelInteractions();
            SaveSession();
        }

        void CancelInteractions()
        {
            _ctx?.Gate.InvalidateSpace();
            _ctx?.Trash?.Cancel();
            _menu?.Close();
        }

        void OnApplicationQuit() => SaveSession();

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

        IDepthOcclusion CreateDepth()
        {
            var trackingSpace = Camera.main != null ? Camera.main.transform.parent : null;
            switch (Runtime)
            {
                case TargetRuntime.Pico: return new PicoDepthOcclusion(trackingSpace);
                case TargetRuntime.Quest: return new QuestDepthOcclusion();
                default: return null;
            }
        }

        IRoomAnchors CreateAnchors()
        {
            var trackingSpace = Camera.main != null ? Camera.main.transform.parent : null;
            switch (Runtime)
            {
                case TargetRuntime.Pico: return new PicoRoomAnchors(trackingSpace);
                case TargetRuntime.Quest: return new QuestRoomAnchors();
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

        // The lab starts free-floating: a workspace frame in front of the user, the guide panel, and tools
        // that the guide or the Toolkit takes out. The workbench is optional (palm menu).
        void BuildLab(LabContent content)
        {
            var head = Camera.main != null ? Camera.main.transform : null;
            var root = _ctx.LabRoot;
            _frame = Shapes.Empty("Workspace Frame", root).transform;
            _kit = new Toolkit(_ctx, _frame);
            _ctx.Toolkit = _kit;
            _bench = BenchController.Create(_ctx, head);
            _kit.Bench = _bench;
            _placement = BenchPlacement.Create(_ctx, _bench, CreateSurfaceSource(), head);
            _placement.SpaceChanged += OnSpaceChanged;
            _ctx.Workspace = WorkspacePresenter.Create(_ctx, _frame);
            _ctx.Workspace.Built += OnBuilt;
            _ctx.Reactions.ReactionRun += OnReactionRun;
            _magnifier = ModelMagnifier.Create(_ctx, root);

            // Built at the lab origin, then stored; default slots are the old bench layout, relative to the frame.
            bool drafts = content.DraftEntries().Count > 0;
            string badge = drafts ? "<color=#FFB000>DEV: unverified content</color>" : "Content: source-verified";
            _guide = GuidePanel.Create(_ctx, root, badge);
            Tool(_guide.gameObject, ToolId.Guide, "Dr. Mole", "Talk to Dr. Mole for tips and lab status.",
                new Vector3(0, 0.26f, 0.24f), new Vector3(-0.045f, -0.255f, -.19f), 0.20f, snaps: false);

            var table = PeriodicTable.Create(_ctx, root);
            Tool(table.gameObject, ToolId.PeriodicTable, "Periodic table", "Pinch a bright tile and pull to take an atom.",
                new Vector3(-0.25f, 0.005f, -0.2f), new Vector3(0, 0.006f, -0.105f), 0.3f);

            var cradle = _ctx.Workspace.CreateCradle(root);
            var cradleTool = Tool(cradle, ToolId.Cradle, "Construction cradle", "Dock a model to pull atoms off it.",
                new Vector3(0, 0, -0.12f), new Vector3(0, 0.006f, -0.075f), 0.1f);
            cradleTool.Stowing += () => { if (_ctx.Workspace.HasDocked) _ctx.Workspace.Undock(); };

            var maker = MatterMaker.Create(_ctx, root);
            Tool(maker.gameObject, ToolId.MatterMaker, "Matter Maker", "Rest a model on the pad to make a sample.",
                new Vector3(0.12f, 0, 0.02f), new Vector3(0, 0.004f, -0.09f), 0.12f);

            var chamber = ThermalChamber.Create(_ctx, root);
            Tool(chamber.gameObject, ToolId.ThermalChamber, "Thermal chamber", "Heat or cool a sample with the dial.",
                new Vector3(0.29f, 0, 0.15f), new Vector3(0, 0.006f, -0.085f), 0.12f);
            maker.SampleMade += chamber.Show;
            maker.AfterMakeHint = () => _kit.IsOut(ToolId.ThermalChamber) ? null : "Take out the thermal chamber from the Toolkit to heat it.";

            var lens = WhyLens.Create(_ctx, root, chamber);
            var lensTool = Tool(lens.Dock.gameObject, ToolId.WhyLens, "Why Lens", "Hold near a model or the chamber.",
                new Vector3(0.41f, 0, 0f), new Vector3(0, 0.004f, -0.04f), 0.1f);
            lensTool.AddCompanion(lens.gameObject);
            lensTool.Stowing += lens.Stow;

            var stand = ComparisonStand.Create(_ctx, root);
            Tool(stand.gameObject, ToolId.ComparisonStand, "Comparison stand", "Same atoms, different structure.",
                new Vector3(-0.07f, 0, 0.17f), new Vector3(0, 0.004f, -0.055f), 0.26f);

            _reactionStation = ReactionStation.Create(_ctx, root);
            Tool(_reactionStation.gameObject, ToolId.ReactionStation, "Reaction station", "Turn molecules into new ones; atoms are counted.",
                new Vector3(0.3f, 0, -0.2f), new Vector3(0, 0.004f, -0.105f), 0.2f);

            var discoveries = DiscoveryCabinet.Create(_ctx, root, maker, stand);
            _cabinet = discoveries;
            Tool(discoveries.gameObject, ToolId.DiscoveryCabinet, "Discovery Cabinet", "Saved experiments as cards.",
                new Vector3(-0.36f, 0.1f, 0.22f), new Vector3(0, 0.004f, -0.03f), 0.16f);

            _ctx.Tray = RecoveryTray.Create(_ctx, root);
            Tool(_ctx.Tray.gameObject, ToolId.RecoveryTray, "Recovery tray", "Lost atoms come back here.",
                new Vector3(-0.33f, 0, 0.15f), new Vector3(0, 0.004f, -0.07f), 0.15f);

            foreach (var tool in _kit.All) tool.SetVisible(false);

            _toolkitPanel = ToolkitPanel.Create(_ctx, _kit);
            _library = ExperimentLibrary.Create(_ctx, _kit);
            _library.StartRequested += StartExperiment;
            _menu = BuildHandMenu(stand, discoveries);
            // Menu button for runtimes without hand joints or controllers; the guide panel is always at hand.
            _menu.AddToggle(_guide.transform, new Vector3(0.19f, -0.255f, -.19f));
            _menu.gameObject.SetActive(false);
            _ambience = LabAmbience.Create(root);
            var headCamera = Camera.main;
            var rig = headCamera != null ? headCamera.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() : null;
            // In device-origin mode the camera's immediate parent includes eye height. The
            // Origin remains the floor reference for both device- and floor-tracked rigs.
            Transform floor = rig != null && rig.Origin != null ? rig.Origin.transform
                : headCamera != null && headCamera.transform.parent != null ? headCamera.transform.root : null;
            _environment = LabEnvironment.Create(theme, floor);
            _environment.FollowBench(_bench);
            _ctx.Trash = BubbleTrash.Create(_ctx);
            _ctx.Trash.gameObject.SetActive(false);
            _pausable.Add(_ctx.Workspace.gameObject);
            _pausable.Add(GuideCue.Create(_ctx, _menu).gameObject);
            _ctx.Guide.GuidanceStepChanged += TakeOutForStep;
            _ctx.Guide.GuidanceStepChanged += EndExperimentOutsideSandbox;
            _ctx.Experiments.Changed += TakeOutForObjective;

            ApplySettings();
            _settings.Changed += ApplySettings;
            _savedLab = DescribeSavedLab();
            _title = TitleScreen.Create(_ctx, _settings, () => _savedLab);
            _title.NewLabChosen += NewLab;
            _title.LoadLabChosen += () => LoadLab();
            _title.SpotStatus = () => _spotState;
            _title.ForgetSpotChosen += ForgetSpot;
        }

        void ApplySettings()
        {
            _menu.LeftHanded = _settings.LeftHanded;
            _kit.Mirrored = _settings.LeftHanded;
            _kit.Seated = _settings.Seated;
            _kit.ShortReach = _settings.ShortReach;
            _ctx.Workspace.ShowNames = _settings.NameLabels;
            _ctx.Workspace.ShowElectrons = _settings.ElectronView;
            ApplyMode(_settings.VirtualLab);
            ApplyOcclusion();
            ApplyWorkHeight();
            _settings.Apply();
            if (_hints != null) _hints.Enabled = _settings.Hints;
        }

        // F15 work height: a change moves the running lab (frame, models and floating tools) by the difference.
        float _appliedHeight;
        void ApplyWorkHeight()
        {
            float height = _settings.WorkHeight;
            if (Mathf.Approximately(height, _appliedHeight)) return;
            if (_inLab) _kit.Shift(Vector3.up * (height - _appliedHeight));
            _appliedHeight = height;
        }

        // F17: real things hide models only over passthrough; the virtual lab has no real world to show.
        void ApplyOcclusion()
        {
            if (_depth == null) return;
            var state = _depth.Request(_virtual != true && _settings.Occlusion);
            Debug.Log($"[DrMole] Depth occlusion: requested={_virtual != true && _settings.Occlusion} state={state.Availability} {state.Reason}");
        }

        // F01 MR/VR switch: the same lab, tools, models and samples in both; only the surroundings, passthrough and the
        // bench's table option change. Transient previews are canceled so nothing commits across the switch.
        void ApplyMode(bool vr)
        {
            if (vr && !_environment.TryPrepareRoom(out string problem))
            {
                // A missing optional environment must never prevent MR startup or hide passthrough.
                Debug.LogError("[DrMole] " + problem);
                Notice("The virtual laboratory is unavailable. Mixed reality is still selected.");
                _settings.VirtualLab = false;
                vr = false;
            }
            if (_virtual == vr) return;
            bool first = _virtual == null;
            _virtual = vr;
            if (!first) CancelInteractions();
            if (vr) _environment.AlignToWorkspace(_frame);
            _environment.gameObject.SetActive(vr);
            _placement.SetVirtual(vr);
            if (_inLab && vr && !_bench.IsOn)
            {
                _vrAutomaticBench = !_settings.Workbench;
                _placement.SetEnabled(true);
            }
            else if (!vr && _vrAutomaticBench)
            {
                _kit.LiftOffBench();
                _placement.SetEnabled(false);
                _vrAutomaticBench = false;
            }
            var cam = Camera.main;
            if (cam != null && Runtime != TargetRuntime.None)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = vr ? LabEnvironment.Background : new Color(0, 0, 0, 0);
            }
            _passthrough?.Request(!vr);
            // Leaving MR for VR clears any passthrough pause: the virtual lab needs no camera view.
            if (vr) SetPaused(false);
            Debug.Log($"[DrMole] Mode: {(vr ? "virtual lab" : "mixed reality")}");
        }

        ToolBody Tool(GameObject root, ToolId id, string title, string blurb, Vector3 slot, Vector3 grip, float gripWidth,
            bool snaps = true) =>
            ToolBody.Attach(_ctx, _kit, root, id, title, blurb, slot, grip, gripWidth, snaps);

        // During the introduction each step's tool appears when that step starts; sandbox spawns nothing.
        void TakeOutForStep(GuideStep step)
        {
            switch (step)
            {
                case GuideStep.TakeAtom:
                    _kit.Ensure(ToolId.PeriodicTable);
                    _kit.Ensure(ToolId.Cradle);
                    break;
                case GuideStep.BuildWater: _kit.Ensure(ToolId.Cradle); break;
                case GuideStep.MakeSample: _kit.Ensure(ToolId.MatterMaker); break;
                case GuideStep.ChangeTemperature: _kit.Ensure(ToolId.ThermalChamber); break;
                case GuideStep.InspectLens:
                    _kit.Ensure(ToolId.ThermalChamber);
                    _kit.Ensure(ToolId.WhyLens);
                    break;
                case GuideStep.Compare: _kit.Ensure(ToolId.ComparisonStand); break;
                case GuideStep.SaveDiscovery: _kit.Ensure(ToolId.DiscoveryCabinet); break;
            }
        }

        // F10: experiments run in free play. Starting one from the introduction skips the rest of it; the
        // workspace and samples stay, so work already done counts.
        public void StartExperiment(string id)
        {
            if (_ctx.Guide.Step != GuideStep.Sandbox) _ctx.Guide.Skip();
            _guide.SetStatus("");
            if (!_ctx.Experiments.Start(id)) Notice("That experiment is not available.");
            Debug.Log($"[DrMole] Experiment {id}: objective {_ctx.Experiments.ObjectiveIndex} complete={_ctx.Experiments.IsComplete}");
        }

        // Replaying the intro or returning to the start screen ends a running experiment.
        void EndExperimentOutsideSandbox(GuideStep step)
        {
            if (step != GuideStep.Sandbox) _ctx.Experiments.Quit();
        }

        // Each objective's tools appear when it becomes current, as the introduction's steps do.
        void TakeOutForObjective()
        {
            var objective = _ctx.Experiments.IsRunning ? _ctx.Experiments.Objective : null;
            if (objective == null) return;
            switch (objective.Kind)
            {
                case ObjectiveKind.Build:
                    _kit.Ensure(ToolId.PeriodicTable);
                    _kit.Ensure(ToolId.Cradle);
                    break;
                case ObjectiveKind.Sample:
                    _kit.Ensure(ToolId.MatterMaker);
                    if (objective.Phase != null) _kit.Ensure(ToolId.ThermalChamber);
                    break;
                case ObjectiveKind.Compare: _kit.Ensure(ToolId.ComparisonStand); break;
                case ObjectiveKind.Lens:
                    _kit.Ensure(ToolId.ThermalChamber);
                    _kit.Ensure(ToolId.WhyLens);
                    break;
                case ObjectiveKind.Save: _kit.Ensure(ToolId.DiscoveryCabinet); break;
                case ObjectiveKind.React:
                    _kit.Ensure(ToolId.ReactionStation);
                    _reactionStation.Select(objective.Reaction);
                    break;
            }
        }

        // Palm-up menu: lab actions, the Toolkit and the optional workbench.
        HandMenu BuildHandMenu(ComparisonStand stand, DiscoveryCabinet discoveries)
        {
            var guide = _ctx.Guide;
            var menu = HandMenu.Create(_ctx);
            bool Ready() => guide.Step != GuideStep.PlaceBench;
            menu.Add("Confirm bench", _bench.ConfirmPlacement, () => _bench.IsOn && _bench.CanConfirm);
            menu.Add("Toolkit", _toolkitPanel.Open, () => Ready() && !_paused && !_toolkitPanel.IsOpen);
            var experiments = _ctx.Experiments;
            menu.Add("Experiments", _library.Open, () => Ready() && !_library.IsOpen);
            menu.Add("Hint", experiments.RequestHint,
                () => experiments.IsRunning && experiments.HintLevel < ExperimentObjective.HintLevels);
            menu.Add("End experiment", () =>
            {
                experiments.Quit();
                _guide.SetStatus("");
            }, () => experiments.Current != null);
            menu.Add("Workbench on", () => SetWorkbench(true), () => Ready() && !_bench.IsOn);
            menu.Add("Workbench off", () => SetWorkbench(false), () => _bench.IsOn);
            menu.Add("Electrons on", () => _settings.ElectronView = true, () => Ready() && !_settings.ElectronView);
            menu.Add("Electrons off", () => _settings.ElectronView = false, () => _settings.ElectronView);
            menu.Add("Undo", () => _guide.Edit(new GraphCommand.Undo()), Ready);
            menu.Add("Redo", () => _guide.Edit(new GraphCommand.Redo()), () => Ready() && _ctx.Editor.CanRedo);
            menu.Add("Reset", () => _guide.Edit(new GraphCommand.Reset()), Ready);
            menu.Add("Undock", _ctx.Workspace.Undock, () => _ctx.Workspace.HasDocked);
            menu.Add("Load comparison", () =>
            {
                _kit.Ensure(ToolId.ComparisonStand);
                stand.Load();
            }, Ready);
            menu.Add("Save discovery", () =>
            {
                _kit.Ensure(ToolId.DiscoveryCabinet);
                discoveries.RequestSave();
            }, Ready);
            menu.Add("Skip tour", guide.Skip, () => Ready() && guide.Step != GuideStep.Sandbox);
            menu.Add("Water tour", guide.Replay, () => guide.Step == GuideStep.Sandbox);
            menu.Add("Hide hints", () => _settings.Hints = false, () => Ready() && _hints.Enabled && _hints.Next != null);
            menu.Add("Show hints", () =>
            {
                if (_hints.AllDone) _hints.Reset();
                _settings.Hints = true;
            }, () => Ready() && (!_hints.Enabled || _hints.AllDone));
            menu.Add("Move bench", _bench.RequestMove, () => _bench.IsOn && _bench.CanMove);
            menu.Add("Swap hands", () => _settings.LeftHanded = !_settings.LeftHanded, Ready);
            menu.Add("Main menu", ReturnToTitle, Ready);
            return menu;
        }

        // F12 compound log: the first time a user build is recognized as a catalog compound it joins the log, with a
        // short chime and note when Settings allow. Building never waits on it.
        void OnBuilt(string atomId)
        {
            var model = _ctx.Editor.Current.ComponentOf(atomId);
            if (model == null) return;
            var recognition = _ctx.Content.Catalog.Recognize(model);
            if (recognition.Status == RecognitionStatus.Recognized) Found(recognition.Compound, atomId);
        }

        void OnReactionRun(string reactionId)
        {
            foreach (var reaction in _ctx.Content.Reactions)
                if (reaction.Id == reactionId)
                    foreach (var term in reaction.Products)
                    {
                        var compound = _ctx.Content.Catalog.Find(term.CompoundId);
                        if (compound != null) Found(compound, null);
                    }
        }

        void Found(CompoundDefinition compound, string atomId)
        {
            if (!_ctx.Discoveries.MarkFound(compound.Id)) return;
            Debug.Log($"[DrMole] Compound log: {compound.Id} ({_ctx.Discoveries.FoundCompounds.Count} of {_ctx.Content.Catalog.Compounds.Count})");
            if (_settings.Celebrations) StartCoroutine(Celebrate(compound, atomId));
        }

        public int Celebrations { get; private set; }

        // After the model view is rebuilt for the edit, a note on it (or the guide panel) and one chime.
        IEnumerator Celebrate(CompoundDefinition compound, string atomId)
        {
            yield return null;
            yield return null;
            Celebrations++;
            string note = $"<b>New in your compound log:</b> {compound.DisplayName}\n<size=75%>{_ctx.Discoveries.FoundCompounds.Count} of {_ctx.Content.Catalog.Compounds.Count} found</size>";
            GameObject target = _guide.gameObject;
            if (atomId != null)
                foreach (var view in _ctx.Workspace.Models)
                    if (view != null && view.Atoms.Exists(a => a.AtomId == atomId)) { target = view.gameObject; break; }
            var tip = target.GetComponent<Tooltip>();
            if (tip == null) tip = Tooltip.Add(target, () => null);
            tip.Flash(note);
            LabAudio.Play(SoundCue.Celebrate, target.transform.position);
        }

        // Palm menu "Workbench on/off"; remembered for the next launch.
        public void SetWorkbench(bool on)
        {
            _vrAutomaticBench = false;
            if (!on) _kit.LiftOffBench();
            _placement.SetEnabled(on);
            _settings.Workbench = on;
        }

        IEnumerator StartWhenTracked()
        {
            // Head pose is often zero for the first frames of an XR session.
            for (int i = 0; i < 60; i++)
            {
                var cam = Camera.main;
                if (cam != null && cam.transform.position.sqrMagnitude > 0.01f) break;
                yield return null;
            }
            PlaceFrame(out var position, out var rotation);
            _frame.SetPositionAndRotation(position, rotation);
            _environment.AlignToWorkspace(_frame);
            _title.Open();
            var head = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            Debug.Log($"[DrMole] Start screen. Runtime={Runtime} camera={(Camera.main != null ? Camera.main.name : "none")} " +
                      $"head={head} savedLab={_savedLab != null} hands={_tracking.Hands.Availability}");
        }

        // Start screen New Lab: an empty lab in front of the user, with the intro when Settings say so.
        public void NewLab()
        {
            string previousSpot = SavedSpot();
            ClearLab();
            BeginLab();
            _spotId = null;
            KeepSpot(previousSpot);
            _kit.Ensure(ToolId.Guide);
            _ctx.Guide.Begin(_settings.Intro(_ctx.Discoveries.IntroCompleted));
            // F09: the sandbox opens directly; with the first hint pending, the periodic table is ready to take from.
            if (_ctx.Guide.Step == GuideStep.Sandbox && _hints.Next == HintSkill.Take) _kit.Ensure(ToolId.PeriodicTable);
            Debug.Log($"[DrMole] New lab. step={_ctx.Guide.Step} workbench={_bench.IsOn}");
        }

        // Start screen Load Lab: the auto-saved session (experiment and tool layout) in free play. A session
        // that cannot be read or no longer matches the content leaves the start screen up with the reason.
        public bool LoadLab()
        {
            var status = _session.Read(out var session, out var detail);
            if (status != StoreStatus.Ok)
            {
                _title.SetMessage(status == StoreStatus.Missing ? "There is no saved lab yet."
                    : status == StoreStatus.NewerVersion ? "Your saved lab comes from a newer version of Dr. Mole's Lab."
                    : "Your saved lab could not be read. " + detail);
                return false;
            }
            session.Experiment.Id = LabSessionRecord.ExperimentId;
            bool hasExperiment = session.Experiment.Workspace.Atoms.Count > 0 || session.Experiment.Samples.Count > 0;
            if (hasExperiment)
            {
                var check = _ctx.Discoveries.Validate(session.Experiment);
                if (!check.Ok)
                {
                    _title.SetMessage("Your saved lab could not be opened: " + check.Detail);
                    return false;
                }
            }

            ClearLab();
            BeginLab();
            RestoreBench(session.Bench);
            _spotId = session.RoomAnchor;
            foreach (var placed in session.Tools)
                if (System.Enum.TryParse(placed.Tool, out ToolId id))
                    _kit.Place(id, new Vector3((float)placed.X, (float)placed.Y, (float)placed.Z), (float)placed.Yaw);
            _kit.Ensure(ToolId.Guide);
            _ctx.Guide.Begin(intro: false);
            if (hasExperiment && !_cabinet.TryRestore(session.Experiment, out detail))
                Notice("Some of your saved lab could not be restored: " + detail);
            _ctx.Editor.ForgetHistory();
            if (_spotId != null) FindSpot(_spotId);
            else KeepSpot(null);
            Debug.Log($"[DrMole] Loaded lab saved {session.SavedUtc}: {session.Tools.Count} tools, " +
                      $"{session.Experiment.Workspace.Atoms.Count} atoms, {session.Experiment.Samples.Count} samples");
            return true;
        }

        // F17: the bench comes back as saved before the tools, so tools saved on it rest on it again. A bench on a
        // detected table searches again (the room may have changed) and falls back to digital as usual.
        void RestoreBench(BenchRecord bench)
        {
            if (bench == null) return;
            if (!bench.On)
            {
                if (_bench.IsOn) _placement.SetEnabled(false);
                _vrAutomaticBench = false;
                return;
            }
            if (!_bench.IsOn) _placement.SetEnabled(true);
            if (bench.Digital)
                _placement.RestoreDigital(_frame.TransformPoint(new Vector3((float)bench.X, (float)bench.Y, (float)bench.Z)),
                    _frame.rotation * Quaternion.Euler(0, (float)bench.Yaw, 0));
        }

        // ---------- F17 room anchors ----------

        // The lab's spot as anchored: the frame pose without the work height setting, so changing it later still fits.
        RoomPose SpotPose()
        {
            var p = _frame.position - Vector3.up * _appliedHeight;
            return new RoomPose(p.x, p.y, p.z, _frame.eulerAngles.y);
        }

        string SavedSpot() => _session != null && _session.Read(out var saved, out _) == StoreStatus.Ok ? saved.RoomAnchor : null;

        // Anchors the lab where it now stands. The new anchor replaces `replaces` once the headset has kept it.
        void KeepSpot(string replaces)
        {
            if (_anchors == null || !_settings.RememberSpot)
            {
                _spotState = _anchors == null ? "" : "Remember spot is off.";
                return;
            }
            int token = _labToken;
            _spotState = "Remembering this spot...";
            _anchors.Save(SpotPose(), (id, problem) =>
            {
                if (token != _labToken || !_inLab)
                {
                    if (id != null) _anchors.Forget(id, _ => { });
                    return;
                }
                if (id == null)
                {
                    _spotState = "This spot could not be remembered. " + problem;
                    Debug.LogWarning("[DrMole] Anchors: could not keep the spot: " + problem);
                    return;
                }
                if (replaces != null && replaces != id) _anchors.Forget(replaces, _ => { });
                _spotId = id;
                _spotState = "Load Lab puts the lab back in this spot.";
                SaveSession();
                Debug.Log("[DrMole] Anchors: kept spot " + id);
            });
        }

        // Load Lab: the lab opens in front of the user and moves to its saved spot if the headset finds it here.
        // Not found (another room, a reset room map, an erased anchor): it stays in front and keeps this spot instead.
        void FindSpot(string id)
        {
            if (_anchors == null || !_settings.RememberSpot)
            {
                _spotState = _anchors == null ? "" : "Remember spot is off.";
                return;
            }
            int token = _labToken;
            _spotState = "Looking for the lab's saved spot...";
            _anchors.Find(id, (pose, problem) =>
            {
                if (token != _labToken || !_inLab) return;
                if (pose is RoomPose p)
                {
                    MoveLab(new Vector3((float)p.X, (float)p.Y + _appliedHeight, (float)p.Z), Quaternion.Euler(0, (float)p.Yaw, 0));
                    _spotState = "The lab is back in its saved spot.";
                    Debug.Log($"[DrMole] Anchors: found spot {id} at {_frame.position}");
                    return;
                }
                Debug.Log("[DrMole] Anchors: saved spot not found: " + problem);
                Notice("Your lab's saved spot is not in this room, so the lab opened in front of you. It remembers this spot now.");
                _spotId = null;
                KeepSpot(id);
            });
        }

        // The whole lab moves rigidly: frame (and models on it), floating tools and a digital bench.
        void MoveLab(Vector3 position, Quaternion rotation)
        {
            CancelInteractions();
            bool digitalBench = _bench.IsOn && _bench.Mode == BenchMode.Digital;
            var benchLocal = _frame.InverseTransformPoint(_bench.transform.position);
            float benchYaw = Mathf.DeltaAngle(_frame.eulerAngles.y, _bench.transform.eulerAngles.y);
            _kit.Move(position, rotation);
            _environment.AlignToWorkspace(_frame);
            if (digitalBench) _placement.RestoreDigital(_frame.TransformPoint(benchLocal), _frame.rotation * Quaternion.Euler(0, benchYaw, 0));
        }

        // Settings > Room and view > Forget spot: the anchor is erased and the saved lab no longer refers to it.
        public void ForgetSpot()
        {
            string id = _inLab ? _spotId : SavedSpot() ?? _spotId;
            _spotId = null;
            _labToken++;
            if (_inLab) SaveSession();
            else if (_session != null && _session.Read(out var saved, out _) == StoreStatus.Ok && saved.RoomAnchor != null)
            {
                saved.RoomAnchor = null;
                _session.Write(saved, out _);
            }
            if (id == null)
            {
                _spotState = "No spot is saved.";
                return;
            }
            if (_anchors == null)
            {
                _spotState = "The saved spot is forgotten.";
                return;
            }
            _spotState = "Forgetting the saved spot...";
            _anchors.Forget(id, ok =>
            {
                _spotState = ok ? "The saved spot is forgotten." : "The headset could not erase the spot; the lab will not use it.";
                _title.RefreshSpot();
                Debug.Log($"[DrMole] Anchors: forgot spot {id} ok={ok}");
            });
        }

        // Palm menu Main menu: the lab is saved, cleared and the start screen opens.
        public void ReturnToTitle()
        {
            SaveSession();
            ClearLab();
            _inLab = false;
            _ctx.Guide.Suspend();
            _menu.Close();
            _menu.gameObject.SetActive(false);
            _ctx.Trash.gameObject.SetActive(false);
            _ambience.SetPlaying(false);
            _title.Open();
        }

        void BeginLab()
        {
            _labToken++;
            _title.Close();
            // The lab is laid out in front of wherever the user is now.
            PlaceFrame(out var position, out var rotation);
            _frame.SetPositionAndRotation(position, rotation);
            _environment.AlignToWorkspace(_frame);
            _inLab = true;
            _ambience.SetPlaying(true);
            // The palm menu stays usable while passthrough is missing, so the virtual lab is one choice away.
            _menu.gameObject.SetActive(true);
            _ctx.Trash.gameObject.SetActive(!_paused);
            _vrAutomaticBench = _virtual == true && !_settings.Workbench;
            if (_settings.Workbench || _virtual == true) _placement.SetEnabled(true);
        }

        // Empty workspace, no samples, every tool stored and the workbench off (its setting is kept).
        void ClearLab()
        {
            _ctx.Trash.Cancel();
            _magnifier.Close();
            _toolkitPanel.Close();
            if (_ctx.Workspace.HasDocked) _ctx.Workspace.Undock();
            if (!_ctx.Editor.Current.IsEmpty) _ctx.Editor.Apply(new GraphCommand.Reset(), _ctx.Editor.Current.Revision);
            _ctx.Editor.ForgetHistory();
            _cabinet.Clear();
            _kit.LiftOffBench();
            _placement.SetEnabled(false);
            _vrAutomaticBench = false;
            _kit.StowAll();
            _guide.SetStatus("");
        }

        // Auto-save of the running lab for Load Lab: the experiment (as a discovery record) and tool layout.
        public void SaveSession()
        {
            if (!_inLab || _session == null) return;
            var session = new LabSessionRecord { SavedUtc = System.DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) };
            session.Experiment = _cabinet.Capture();
            session.Experiment.Id = LabSessionRecord.ExperimentId;
            session.Experiment.CreatedUtc = null;
            session.RoomAnchor = _spotId;
            float frameYaw = _frame.eulerAngles.y;
            var benchLocal = _frame.InverseTransformPoint(_bench.transform.position);
            session.Bench = new BenchRecord
            {
                On = _bench.IsOn, Digital = _bench.Mode == BenchMode.Digital,
                X = benchLocal.x, Y = benchLocal.y, Z = benchLocal.z, Yaw = Mathf.DeltaAngle(frameYaw, _bench.transform.eulerAngles.y),
            };
            foreach (var tool in _kit.All)
            {
                if (!_kit.IsOut(tool.Id)) continue;
                var local = _frame.InverseTransformPoint(tool.transform.position);
                session.Tools.Add(new ToolPlacementRecord
                {
                    Tool = tool.Id.ToString(), X = local.x, Y = local.y, Z = local.z,
                    Yaw = Mathf.DeltaAngle(frameYaw, tool.transform.eulerAngles.y),
                });
            }
            if (_session.Write(session, out var detail))
            {
                _savedLab = Describe(session.SavedUtc);
                if (_saveProblem != null) Debug.Log("[DrMole] Autosave works again.");
                _saveProblem = null;
            }
            else
            {
                if (_saveProblem == null) Debug.LogWarning("[DrMole] Autosave failed: " + detail);
                _saveProblem = "Your lab could not be saved (" + detail + "). It stays open. Free up storage on the headset; " +
                               "the lab saves again by itself every few seconds.";
            }
        }

        IEnumerator Autosave()
        {
            var wait = new WaitForSeconds(AutosaveInterval);
            while (true)
            {
                yield return wait;
                SaveSession();
            }
        }

        string DescribeSavedLab()
        {
            if (!_session.Exists) return null;
            return _session.Read(out var session, out _) == StoreStatus.Ok ? Describe(session.SavedUtc) : "Saved lab";
        }

        static string Describe(string savedUtc)
        {
            if (!System.DateTime.TryParse(savedUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var saved))
                return "Saved lab";
            return "Saved " + saved.ToLocalTime().ToString("MMM d, HH:mm", CultureInfo.InvariantCulture);
        }

        // Seated-or-standing working height: a little below the chest, within arm's reach, facing the user.
        void PlaceFrame(out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            var head = Camera.main != null ? Camera.main.transform : null;
            if (head == null) return;
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            forward.Normalize();
            position = head.position + forward * 0.5f + Vector3.down * 0.38f + Vector3.up * _settings.WorkHeight;
            rotation = Quaternion.LookRotation(forward, Vector3.up);
        }

        // Recenter: the lab follows so it is in front of the user again.
        void OnSpaceChanged()
        {
            _ctx.Trash.Cancel();
            if (_title.IsOpen) _title.PlaceInFront();
            PlaceFrame(out var position, out var rotation);
            _kit.Shift(position - _frame.position);
            _frame.rotation = rotation;
            _environment.AlignToWorkspace(_frame);
            // The lab now stands somewhere else in the room; that is the spot to remember.
            if (_inLab) KeepSpot(_spotId);
        }

        float _worstFrame;

        // Frame timing for device checks (logcat "[DrMole] Frames:"), e.g. with the 118-tile periodic table out.
        void Update() => _worstFrame = Mathf.Max(_worstFrame, Time.unscaledDeltaTime);

        IEnumerator MonitorCapabilities()
        {
            var wait = new WaitForSeconds(1f);
            yield return wait;
            int tick = 0;
            int frames = Time.frameCount;
            float since = Time.unscaledTime;
            while (true)
            {
                if (++tick == 10 && Camera.main != null)
                {
                    Debug.Log($"[DrMole] 10s check: head={Camera.main.transform.position} frame={_frame.position} workbench={_bench.IsOn}");
                    Debug.Log("[DrMole] Input: " + InputProbe.Describe());
                }
                if (tick % 30 == 0)
                {
                    float seconds = Mathf.Max(0.001f, Time.unscaledTime - since);
                    Debug.Log($"[DrMole] Frames: {(Time.frameCount - frames) / seconds:0.0} fps average, worst {_worstFrame * 1000f:0} ms over {seconds:0} s; " +
                              $"periodic table out={_kit.IsOut(ToolId.PeriodicTable)}");
                    frames = Time.frameCount;
                    since = Time.unscaledTime;
                    _worstFrame = 0f;
                }
                var messages = new List<string>();
                if (_saveProblem != null && _inLab) messages.Add(_saveProblem);
                if (_notice != null && Time.unscaledTime < _noticeUntil) messages.Add(_notice);
                if (Runtime != TargetRuntime.None)
                {
                    var hands = _tracking.Hands;
                    if (hands.Availability == Availability.Unavailable)
                        messages.Add("Hand tracking is off or unsupported. Turn it on in system settings; this lab is built for hands.");

                    if (!VirtualLab)
                    {
                        var passthrough = _passthrough != null ? _passthrough.Request(true) : new CapabilityState(Availability.Unknown);
                        bool missing = passthrough.Availability == Availability.Unavailable || passthrough.Availability == Availability.Denied;
                        SetPaused(missing);
                        if (missing) messages.Add("Passthrough is unavailable, so the tabletop lab is paused. " + passthrough.Reason +
                                                  " To use Dr. Mole's virtual lab instead: palm menu Main menu, Settings, Access, Surroundings.");
                    }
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
            _kit.SetPaused(paused);
            _guide.Character.SetSuspended(paused);
            _environment.SetAmbientPaused(paused);
            if (paused) _toolkitPanel.Close();
            foreach (var go in _pausable) go.SetActive(!paused);
            _menu.gameObject.SetActive(_inLab);
            _ctx.Trash.gameObject.SetActive(!paused && _inLab);
        }
    }
}
