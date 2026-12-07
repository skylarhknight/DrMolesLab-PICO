using System.Collections.Generic;
using DrMole.Application;
using DrMole.Domain;
using DrMole.Interaction;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

namespace DrMole.Presentation
{
    public sealed class AtomView : MonoBehaviour
    {
        public string AtomId { get; private set; }
        public Element Element { get; private set; }
        public SphereCollider Collider { get; private set; }
        public XRSimpleInteractable PullHandle { get; set; }
        // Settle animation target in the owning model's local space.
        public Vector3? SettleTarget { get; set; }
        public bool ShowSymbol { get; set; } = true;
        Vector3 _settleVelocity;

        public static AtomView Create(string id, Element element, Transform parent, LabTheme theme)
        {
            float r = LabMetrics.AtomRadius(element);
            var go = Shapes.Primitive(PrimitiveType.Sphere, $"Atom {element} {id}", parent, Vector3.zero,
                Vector3.one * r * 2f, theme.Atom(element), keepCollider: true);
            go.GetComponent<MeshFilter>().sharedMesh = theme.AtomMesh;
            var view = go.AddComponent<AtomView>();
            view.AtomId = id;
            view.Element = element;
            view.Collider = go.GetComponent<SphereCollider>();
            var symbol = Shapes.Label("Symbol", go.transform, Vector3.zero, element.ToString(), 3f, 1f);
            symbol.color = LabTheme.SymbolColor(element);
            view._symbol = symbol.transform;
            view._symbolText = symbol;
            return view;
        }

        Transform _symbol;
        TMPro.TextMeshPro _symbolText;
        int _charge;
        GameObject _stereoMark;

        // CHEM11 G3: a thin band around the atom marks a specified stereo configuration (center or C=C end).
        public void SetStereoMarked(bool marked, Material material)
        {
            if (marked && _stereoMark == null)
                _stereoMark = Shapes.Primitive(PrimitiveType.Cylinder, "Stereo mark", transform, Vector3.zero,
                    new Vector3(1.3f, 0.015f, 1.3f), material);
            if (_stereoMark != null) _stereoMark.SetActive(marked);
        }

        public bool StereoMarked => _stereoMark != null && _stereoMark.activeSelf;

        // F19 electron view: the sphere shrinks toward a nucleus so electron clouds show; the grab collider keeps
        // its full world size.
        public float NucleusScale { get; private set; } = 1f;

        public void SetNucleusScale(float scale)
        {
            NucleusScale = scale;
            transform.localScale = Vector3.one * LabMetrics.AtomRadius(Element) * 2f * scale;
            Collider.radius = 0.5f / scale;
        }

        // CHEM11: an atom shows its explicit charge (Na+, Mg2+, Cl-, O2-, N+), linked or not.
        public void SetCharge(int charge)
        {
            if (charge == _charge) return;
            _charge = charge;
            // ASCII minus: U+2212 is not in the font's static atlas, and dynamic fallback glyphs can drop out.
            string sign = charge > 0 ? "+" : "-";
            int size = Mathf.Abs(charge);
            _symbolText.text = charge == 0 ? Element.ToString()
                : $"{Element}<sup>{(size > 1 ? size.ToString() : "")}{sign}</sup>";
        }

        void Update()
        {
            if (SettleTarget == null) { _settleVelocity = Vector3.zero; return; }
            // Reduced motion eases faster so settling reads as a short step rather than a glide.
            transform.localPosition = Vector3.SmoothDamp(transform.localPosition, SettleTarget.Value,
                ref _settleVelocity, LabMotion.Reduced ? 0.03f : 0.1f, LabMotion.Reduced ? 2f : 0.6f, Time.deltaTime);
            if ((transform.localPosition - SettleTarget.Value).sqrMagnitude < 1e-8f) SettleTarget = null;
        }

        // The element symbol sits on the side of the atom facing the viewer.
        void LateUpdate()
        {
            _symbol.gameObject.SetActive(ShowSymbol);
            if (!_symbol.gameObject.activeSelf) return;
            var cam = Camera.main;
            if (cam == null) return;
            var toViewer = cam.transform.position - transform.position;
            if (toViewer.sqrMagnitude < 1e-8f) return;
            toViewer.Normalize();
            _symbol.SetPositionAndRotation(transform.position + toViewer * LabMetrics.AtomRadius(Element) * 1.02f,
                Quaternion.LookRotation(-toViewer, cam.transform.up));
        }
    }

    // A second hand stretches a fragment; it must not scale/rotate the entire molecule.
    // Single-hand movement remains XRI's normal dynamic-attach grab.
    public sealed class MoleculeAnchorTransformer : XRBaseGrabTransformer
    {
        protected override RegistrationMode registrationMode => RegistrationMode.None;
        Vector3 _position;
        Quaternion _rotation;

        public override void OnGrabCountChanged(XRGrabInteractable grab, Pose pose, Vector3 scale)
        {
            if (grab.interactorsSelecting.Count < 2) return;
            var hand = grab.interactorsSelecting[0].GetAttachTransform(grab);
            _position = hand.InverseTransformPoint(pose.position);
            _rotation = Quaternion.Inverse(hand.rotation) * pose.rotation;
        }

        public override void Process(XRGrabInteractable grab, XRInteractionUpdateOrder.UpdatePhase phase,
            ref Pose pose, ref Vector3 scale)
        {
            if (grab.interactorsSelecting.Count < 2) return;
            var hand = grab.interactorsSelecting[0].GetAttachTransform(grab);
            pose.position = hand.TransformPoint(_position);
            pose.rotation = hand.rotation * _rotation;
        }
    }

    // F15 one-handed rotation with a controller: while one controller holds a model, its thumbstick turns the model
    // about the grab point (left/right around the vertical, up/down around the view's horizontal). Hands have no
    // thumbstick and keep turning the model with the wrist; the stick input is read from the interactor's
    // controller only (a HapticImpulsePlayer marks the starter rig's controllers).
    public sealed class ControllerTwistTransformer : XRBaseGrabTransformer
    {
        public const float DegreesPerSecond = 120f;
        const float DeadZone = 0.2f;
        // Test hook: stick input per interactor instead of the XR device.
        public static System.Func<IXRSelectInteractor, Vector2> StickOverride;

        protected override RegistrationMode registrationMode => RegistrationMode.None;
        Quaternion _twist = Quaternion.identity;
        IXRSelectInteractor _holder;

        public override void OnGrab(XRGrabInteractable grab)
        {
            base.OnGrab(grab);
            _twist = Quaternion.identity;
            _holder = null;
        }

        public override void Process(XRGrabInteractable grab, XRInteractionUpdateOrder.UpdatePhase phase,
            ref Pose pose, ref Vector3 scale)
        {
            if (grab.interactorsSelecting.Count != 1) return;
            var holder = grab.interactorsSelecting[0];
            if (holder != _holder) { _holder = holder; _twist = Quaternion.identity; }
            if (phase == XRInteractionUpdateOrder.UpdatePhase.Dynamic)
            {
                var stick = Stick(holder);
                var cam = Camera.main;
                var right = cam != null ? cam.transform.right : Vector3.right;
                _twist = Step(_twist, stick, Vector3.up, right, Time.deltaTime);
            }
            var pivot = holder.GetAttachTransform(grab).position;
            pose = Apply(pose, pivot, _twist);
        }

        // Accumulates stick input (dead zone applied) into a world-space rotation.
        public static Quaternion Step(Quaternion twist, Vector2 stick, Vector3 up, Vector3 right, float dt)
        {
            float x = Mathf.Abs(stick.x) > DeadZone ? stick.x : 0f;
            float y = Mathf.Abs(stick.y) > DeadZone ? stick.y : 0f;
            if (x == 0f && y == 0f) return twist;
            var delta = Quaternion.AngleAxis(-x * DegreesPerSecond * dt, up) * Quaternion.AngleAxis(y * DegreesPerSecond * dt, right);
            return delta * twist;
        }

        public static Pose Apply(Pose pose, Vector3 pivot, Quaternion twist) =>
            new Pose(pivot + twist * (pose.position - pivot), twist * pose.rotation);

        static Vector2 Stick(IXRSelectInteractor holder)
        {
            if (StickOverride != null) return StickOverride(holder);
            var component = holder as Component;
            if (component == null || component.GetComponentInParent<UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics.HapticImpulsePlayer>() == null)
                return Vector2.zero;
            var side = holder.handedness == InteractorHandedness.Left ? UnityEngine.XR.InputDeviceCharacteristics.Left
                : holder.handedness == InteractorHandedness.Right ? UnityEngine.XR.InputDeviceCharacteristics.Right
                : UnityEngine.XR.InputDeviceCharacteristics.None;
            if (side == UnityEngine.XR.InputDeviceCharacteristics.None) return Vector2.zero;
            Devices.Clear();
            UnityEngine.XR.InputDevices.GetDevicesWithCharacteristics(UnityEngine.XR.InputDeviceCharacteristics.Controller | side, Devices);
            foreach (var device in Devices)
                if (device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxis, out var axis)) return axis;
            return Vector2.zero;
        }

        static readonly List<UnityEngine.XR.InputDevice> Devices = new List<UnityEngine.XR.InputDevice>();
    }

    // One connected component; grabbed and moved as a unit. Movement never edits topology.
    public sealed class ModelView : MonoBehaviour
    {
        public XRGrabInteractable Grab { get; private set; }
        public readonly List<AtomView> Atoms = new List<AtomView>();
        public bool Docked { get; set; }
        public LineRenderer HeldIndicator { get; set; }
        public LineRenderer PullIndicator { get; set; }
        public AtomView HeldAtom { get; set; }
        // Floating name above the model (Settings > Name labels); null when the model has no name yet.
        public TMPro.TextMeshPro NameTag { get; set; }
        // F19 electron view; null while the view is off.
        public ElectronOverlay Electrons { get; set; }
        public double SelectTime { get; set; }
        // Where a one-hand grab started, to tell a deliberate move from a pick-up and put-back (F09 Move hint).
        public Vector3 GrabStart { get; set; }
        public int SelectSpaceRevision { get; set; }
        public bool IsHeld => Grab != null && Grab.enabled && Grab.isSelected;

        public static ModelView Create(Transform parent, Vector3 worldCentroid, List<AtomView> atoms, bool docked)
        {
            var go = new GameObject("Model");
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            go.transform.position = worldCentroid;
            go.transform.rotation = parent.rotation;
            var view = go.AddComponent<ModelView>();
            foreach (var atom in atoms)
            {
                atom.transform.SetParent(go.transform, true);
                view.Atoms.Add(atom);
            }

            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            var grab = go.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.throwOnDetach = false;
            grab.useDynamicAttach = true;
            grab.selectMode = InteractableSelectMode.Multiple;
            grab.AddMultipleGrabTransformer(go.AddComponent<MoleculeAnchorTransformer>());
            // Single grabs keep XRI's general follow, then the controller twist on top of it.
            grab.AddSingleGrabTransformer(go.AddComponent<XRGeneralGrabTransformer>());
            grab.AddSingleGrabTransformer(go.AddComponent<ControllerTwistTransformer>());
            foreach (var atom in atoms) grab.colliders.Add(atom.Collider);
            grab.enabled = !docked;
            view.Grab = grab;
            view.Docked = docked;

            go.SetActive(true);
            return view;
        }

        public Vector3 Centroid()
        {
            if (Atoms.Count == 0) return transform.position;
            var sum = Vector3.zero;
            foreach (var a in Atoms) sum += a.transform.position;
            return sum / Atoms.Count;
        }

        public bool Contains(string atomId) => Atoms.Exists(a => a.AtomId == atomId);
    }

    // Mirrors workspace snapshots as views and turns hand input into join/detach previews.
    public sealed class WorkspacePresenter : MonoBehaviour
    {
        LabContext _ctx;
        Transform _cradle;
        MoleculeFeedback _feedback;
        string _formingBondId;
        float _formationElapsed;
        bool _syncing;

        readonly Dictionary<string, AtomView> _atoms = new Dictionary<string, AtomView>();
        readonly List<ModelView> _models = new List<ModelView>();
        readonly List<BondVisual> _bonds = new List<BondVisual>();

        const float BondRadius = LabMetrics.BondRadius;
        const int IonicDots = 4;

        // One bond: a stick per bond order (CHEM07), or a dotted ionic link (CHEM08). Docked covalent bonds get
        // an invisible pinch target that changes the bond order.
        sealed class BondVisual
        {
            public string BondId;
            public int Order;
            public bool Ionic;
            public AtomView A, B;
            public GameObject Root;
            public readonly List<Transform> Parts = new List<Transform>();
            public readonly List<Renderer> Renderers = new List<Renderer>();
            public Transform Hit;
        }
        // Last known pose per atom, local to the workspace frame. Restores positions after undo.
        readonly Dictionary<string, Vector3> _poses = new Dictionary<string, Vector3>();
        // Poses requested for the next sync (new atoms, detached fragments), frame-local.
        readonly Dictionary<string, Vector3> _pending = new Dictionary<string, Vector3>();
        ModelView _dockRequest;
        // Deferred: a pinch on a bond rebuilds the views, unsafe inside the interactable's own select callback.
        string _bondOrderRequest;
        string _dockAnchor;
        Vector3 _cradleFramePosition;
        Quaternion _cradleFrameRotation;
        float _retryRecoveryAt;
        // Cradle taps (CHEMISTRY "Application"): the first atom of a ring closure, and stereo units whose last tap
        // mirrored them (the next tap clears). Taps are pinches released without pulling.
        string _ringStart;
        readonly HashSet<string> _mirrored = new HashSet<string>();
        BondPress _bondPress;
        const float TapDistance = 0.015f;
        const double TapSeconds = 0.4, RemoveHoldSeconds = 0.6;

        // A pinch on a docked bond: released quickly it changes the order; held, it previews removing that bond.
        sealed class BondPress
        {
            public string BondId;
            public double Start;
            public bool Armed;
        }
        bool _dirty;
        int _defaultSlot;
        bool _showNames = true;

        const float NameTagGap = 0.025f;

        // Settings > Name labels: each recognized compound shows its name above it, a lone atom its element.
        public bool ShowNames
        {
            get => _showNames;
            set
            {
                _showNames = value;
                foreach (var m in _models)
                    if (m.NameTag != null) m.NameTag.gameObject.SetActive(value);
            }
        }

        // F19 electron view. The ledger is rebuilt on every sync, on or off, so the next change can be diffed.
        bool _showElectrons;
        ElectronLedger _ledger;
        string _electronJoinPair;
        (string atomId, ElectronGroupKind kind) _electronJoinA, _electronJoinB;

        // Settings > Electrons / hand menu: electron clouds and dots on every model.
        public bool ShowElectrons
        {
            get => _showElectrons;
            set
            {
                if (_showElectrons == value) return;
                _showElectrons = value;
                foreach (var atom in _atoms.Values) atom.SetNucleusScale(value ? ElectronOverlay.NucleusScale : 1f);
                var ws = _ctx.Editor.Current;
                if (_ledger == null) _ledger = BuildLedger(ws);
                foreach (var model in _models)
                {
                    if (model.Electrons != null) Destroy(model.Electrons.gameObject);
                    model.Electrons = null;
                    if (value && model.Atoms.Count > 0)
                        model.Electrons = ElectronOverlay.Create(model, ws.ComponentOf(model.Atoms[0].AtomId), _ledger, AtomViewOf,
                            _ctx.Theme, null, null);
                }
                _electronJoinPair = null;
            }
        }

        public IEnumerable<ElectronOverlay> ElectronOverlays
        {
            get
            {
                foreach (var m in _models) if (m.Electrons != null) yield return m.Electrons;
            }
        }

        public ElectronLedger Electrons => _ledger;

        ElectronLedger BuildLedger(MolecularGraph graph) =>
            ElectronLedger.Build(graph, _ctx.Content.Electronegativity, _ctx.Content.Geometry.PolarBondDifference);

        AtomView AtomViewOf(string id) => _atoms.TryGetValue(id, out var view) ? view : null;

        PullState _pull;
        readonly List<RetainedGrip> _retainedGrips = new List<RetainedGrip>();

        // CHEMISTRY G2: each multi-atom model relaxes through the catalog-independent solver, a bounded slice
        // per frame. Work is counted in objective terms so slicing does not depend on wall-clock time.
        readonly Dictionary<ModelView, GeometryJob> _solvers = new Dictionary<ModelView, GeometryJob>();
        readonly Dictionary<string, Vec3> _geometry = new Dictionary<string, Vec3>();
        // Identity keys of components whose geometry converged and has not been disturbed since; Sync re-solves
        // only components whose key is not here (the edited ones).
        readonly HashSet<string> _settled = new HashSet<string>();
        const int GeometryWorkPerFrame = 40000;

        sealed class GeometryJob
        {
            public GeometrySolver Solver;
            public string Key;
            public string Anchor;
        }

        sealed class RetainedGrip
        {
            public IXRSelectInteractor Hand;
            public XRInteractionManager Manager;
            public string AtomId;
            public double Started;
            public int SpaceRevision;
        }

        sealed class PullState
        {
            public AtomView Atom;
            // A relaxation interrupted by this pull; resumed if the pull is cancelled.
            public GeometryJob Interrupted;
            public ModelView Model;
            public IXRSelectInteractor Interactor;
            public Vector3 RestLocal;
            public double StartTime;
            public int SpaceRevision;
            public string BondId;
            public bool TwoHanded;
            public IXRSelectInteractable Handle;
            public Vector3 AttachOffset;
            // Hand travel since the pinch began; a short pinch with little travel is a tap.
            public Vector3? StartPull;
            public float MaxTravel;
            public readonly Dictionary<AtomView, Vector3> FragmentRest = new Dictionary<AtomView, Vector3>();
        }

        // Atoms live under the workspace frame; poses are stored relative to it.
        public static WorkspacePresenter Create(LabContext ctx, Transform frame)
        {
            var go = Shapes.Empty("Workspace", frame, Vector3.zero);
            var presenter = go.AddComponent<WorkspacePresenter>();
            presenter._ctx = ctx;
            presenter._feedback = MoleculeFeedback.Create(go.transform, ctx.Theme);
            ctx.Editor.WorkspaceChanged += presenter.OnWorkspaceChanged;
            ctx.Gate.PreviewChanged += presenter.OnPreviewChanged;
            ctx.Tracking.TrackingLost += presenter.OnTrackingLost;
            return presenter;
        }

        void OnDestroy()
        {
            if (_ctx == null) return;
            _ctx.Editor.WorkspaceChanged -= OnWorkspaceChanged;
            _ctx.Gate.PreviewChanged -= OnPreviewChanged;
            _ctx.Tracking.TrackingLost -= OnTrackingLost;
        }

        // The construction cradle is its own tool; returns its root (base on the ground, dock point 10 cm up).
        public GameObject CreateCradle(Transform parent)
        {
            var root = Shapes.Empty("Cradle", parent);
            _cradle = Shapes.Empty("Construction Cradle", root.transform, new Vector3(0, 0.1f, 0)).transform;
            var cradleBase = Shapes.Primitive(PrimitiveType.Cylinder, "Cradle Base", _cradle, new Vector3(0, -0.095f, 0),
                new Vector3(0.12f, 0.005f, 0.12f), _ctx.Theme.trim, keepCollider: true);
            var post = Shapes.Primitive(PrimitiveType.Cylinder, "Cradle Post", _cradle, new Vector3(0, -0.05f, 0),
                new Vector3(0.01f, 0.045f, 0.01f), _ctx.Theme.trim);
            cradleBase.GetComponent<MeshRenderer>().enabled = false;
            post.GetComponent<MeshRenderer>().enabled = false;
            ChemistryToolAssets.Create("Cradle", root.transform);
            Tooltip.Add(cradleBase, () => !HasDocked ? "<b>Construction cradle</b>\nLet go of a model here to dock it."
                : LabInput.Pick(
                    "<b>Construction cradle</b>\nPull an atom away to detach it. Pinch a bond to make it double or triple; hold the pinch to remove it. " +
                    "Tap two atoms with free sites to close a ring. Tap a stereocenter to fix its shape, again to mirror it, again to release it. Hand menu: Undock.",
                    "<b>Construction cradle</b>\nGrip an atom and pull it away to detach it. Click grip on a bond to make it double or triple; hold grip to remove it. " +
                    "Click grip on two atoms with free sites to close a ring. Click grip on a stereocenter to fix its shape, again to mirror it, again to release it. Hand menu: Undock.")).HoverOnly();
            return root;
        }

        bool CradleOut => _cradle != null && _cradle.gameObject.activeInHierarchy;

        // F12 compound log: a user construction edit (join, ring closure, bond order, stereo) committed on this atom's
        // model. Prepared models (comparison, reactants, restores) never raise it.
        public event System.Action<string> Built;
        // A deliberate final-hand release. Stations may use it to arm placement without treating
        // a held model, a graph rebuild, or tracking cancellation as a newly placed object.
        public event System.Action<ModelView> ModelReleased;

        public void SetPose(string atomId, Vector3 worldPos) => _pending[atomId] = transform.parent.InverseTransformPoint(worldPos);

        public IEnumerable<ModelView> Models => _models;

        // F09 contextual help: the model in hand, or null.
        public ModelView HeldModel
        {
            get
            {
                foreach (var m in _models) if (m != null && m.IsHeld && m.Atoms.Count > 0) return m;
                return null;
            }
        }

        // Frame-local pose of a workspace atom: its view if shown, else its last known or pending pose.
        public Vector3 FramePose(string atomId)
        {
            if (_pending.TryGetValue(atomId, out var pending)) return pending;
            if (_atoms.TryGetValue(atomId, out var view) && view != null) return transform.parent.InverseTransformPoint(view.transform.position);
            return _poses.TryGetValue(atomId, out var pose) ? pose : Vector3.zero;
        }

        public Vector3 AtomPosition(string atomId) => transform.parent.TransformPoint(FramePose(atomId));

        public ModelView ModelNear(Vector3 worldPos, float radius)
        {
            ModelView best = null;
            float bestDist = radius;
            foreach (var m in _models)
            {
                float d = Vector3.Distance(m.Centroid(), worldPos);
                if (d < bestDist) { best = m; bestDist = d; }
            }
            return best;
        }

        // Every model whose center is within radius (reaction tray).
        public List<ModelView> ModelsNear(Vector3 worldPos, float radius)
        {
            var near = new List<ModelView>();
            foreach (var m in _models)
                if (Vector3.Distance(m.Centroid(), worldPos) < radius) near.Add(m);
            return near;
        }

        void OnWorkspaceChanged(int revision) => _dirty = true;

        void OnTrackingLost()
        {
            // Freeze held objects at their last pose and cancel uncommitted edits.
            _ctx.Gate.InvalidateSpace();
            if (_pull != null) EndPull(commit: false);
            _joinModel = null;
            _formingBondId = null;
            _bondPress = null;
            _bondOrderRequest = null;
            _retainedGrips.Clear();
            _feedback.Clear();
        }

        void OnDisable()
        {
            if (_ctx == null) return;
            OnTrackingLost();
            foreach (var model in _models)
            {
                if (model.HeldIndicator != null) model.HeldIndicator.enabled = false;
                if (model.PullIndicator != null) model.PullIndicator.enabled = false;
            }
        }

        void OnPreviewChanged(TopologyPreview preview)
        {
            if (preview == null || preview.Kind != PreviewKind.Join) _feedback.HideJoin();
        }

        void Update()
        {
            FollowCradle();
            if (_dockRequest != null)
            {
                var request = _dockRequest;
                _dockRequest = null;
                if (_models.Contains(request) && _dockAnchor == null && !request.IsHeld) Dock(request);
            }
            if (_bondOrderRequest != null)
            {
                var bondId = _bondOrderRequest;
                _bondOrderRequest = null;
                ChangeBondOrder(bondId);
            }
            // The docked pull owns the topology preview until it ends.
            if (_pull == null && _bondPress == null) UpdateJoinPreview();
            UpdateBondPress();
            UpdatePull();
            RelaxModels();
            ReturnLostModels();
        }

        void LateUpdate()
        {
            FollowCradle();
            if (_dirty)
            {
                _dirty = false;
                Sync();
            }
            var preview = _ctx.Gate.Active;
            foreach (var bond in _bonds)
            {
                var a = bond.A.transform.position;
                var b = bond.B.transform.position;
                float radius = BondRadius;
                bool stretching = (_pull != null || _bondPress != null) && preview?.Kind == PreviewKind.Detach && preview.BondId == bond.BondId;
                foreach (var r in bond.Renderers) r.sharedMaterial = stretching ? _feedback.StretchedMaterial : _ctx.Theme.Connection;
                if (stretching)
                    radius *= 1f + 0.12f * Mathf.Sin(Time.unscaledTime * 18f); // shape cue as well as red
                if (bond.BondId == _formingBondId)
                {
                    float t = Mathf.Clamp01(_formationElapsed / MoleculeFeedback.FormDuration);
                    float grow = 1f - Mathf.Pow(1f - t, 3f);
                    var mid = (a + b) * 0.5f;
                    a = Vector3.Lerp(mid, a, grow);
                    b = Vector3.Lerp(mid, b, grow);
                    radius *= 1f + 0.3f * Mathf.Sin(t * Mathf.PI);
                    // Keep a visible forming beat even if a shader/import hitch delays the next frame.
                    _formationElapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                    if (t >= 1f) _formingBondId = null;
                }
                PlaceBond(bond, a, b, radius);
            }
            var viewer = Camera.main;
            foreach (var model in _models)
            {
                bool held = model.IsHeld && model.SelectSpaceRevision == _ctx.Gate.SpaceRevision && !_ctx.Tracking.LostSince(model.SelectTime);
                var pulled = _pull != null && _pull.Model == model ? _pull.Atom : null;
                // The first atom of a ring closure keeps its ring until the second tap.
                if (pulled == null && Editable(model) && _ringStart != null && _atoms.TryGetValue(_ringStart, out var start)
                    && model.Atoms.Contains(start)) pulled = start;
                _feedback.ShowHeld(model, held || pulled != null, viewer != null ? viewer.transform : null, pulled);
                // Connected structures have one model label, including while held or pulled.
                // Only a standalone atom uses a symbol when floating labels are switched off.
                foreach (var atom in model.Atoms)
                    atom.ShowSymbol = model.Atoms.Count == 1 && !_showNames;
            }
            if (_showNames && viewer != null)
                foreach (var model in _models) PlaceNameTag(model, viewer.transform);
            // Update after XRI and geometry settling so previews follow the final displayed poses.
            bool joining = preview?.Kind == PreviewKind.Join && _joinModel != null && _joinHeldAtom != null && _joinOtherAtom != null;
            if (joining) ShowJoin();
            if (_showElectrons)
            {
                UpdateElectronJoin(joining);
                foreach (var model in _models) if (model.Electrons != null) model.Electrons.Place();
            }
        }

        // F19: during a join preview, light the electrons the bond would use, by the same rule the editor validates.
        void UpdateElectronJoin(bool joining)
        {
            string pair = joining ? _joinHeldAtom.AtomId + "|" + _joinOtherAtom.AtomId : null;
            if (pair == _electronJoinPair) return;
            _electronJoinPair = pair;
            _electronJoinA = _electronJoinB = (null, ElectronGroupKind.Available);
            if (joining)
            {
                var ws = _ctx.Editor.Current;
                string a = _joinHeldAtom.AtomId, b = _joinOtherAtom.AtomId;
                if (ChemistryRules.JoinKind(ws, a, b, out var kind, out _) == ErrorCode.None)
                {
                    if (kind == BondKind.Covalent)
                    {
                        _electronJoinA = (a, ElectronGroupKind.Available);
                        _electronJoinB = (b, ElectronGroupKind.Available);
                    }
                    else if (kind == BondKind.Coordinate)
                        _electronJoinA = (ChemistryRules.Donor(ws, a, b), ElectronGroupKind.LonePair);
                }
            }
            foreach (var model in _models)
            {
                if (model.Electrons == null) continue;
                var target = _electronJoinA.atomId != null && model.Contains(_electronJoinA.atomId) ? _electronJoinA
                    : _electronJoinB.atomId != null && model.Contains(_electronJoinB.atomId) ? _electronJoinB
                    : (null, ElectronGroupKind.Available);
                model.Electrons.Highlight(target.atomId, target.kind);
            }
        }

        // ---------- Synchronization ----------

        void Sync()
        {
            _syncing = true;
            _ctx.Gate.Cancel();
            _joinModel = null;
            _dockRequest = null;
            var ws = _ctx.Editor.Current;
            var frame = transform.parent;
            if (_pull != null) EndPull(commit: false);
            foreach (var pair in _atoms) _poses[pair.Key] = frame.InverseTransformPoint(pair.Value.transform.position);
            foreach (var pair in _pending) _poses[pair.Key] = pair.Value;
            _pending.Clear();
            var electronCenters = new Dictionary<string, Vector3>();
            foreach (var m in _models)
                if (m.Electrons != null) m.Electrons.CollectCenters(electronCenters);
            foreach (var m in _models)
            {
                foreach (var a in m.Atoms)
                {
                    if (a == null) continue;
                    RemovePullHandle(a);
                    a.transform.SetParent(transform, true);
                    // Settled models are not re-solved, so an easing target must survive the rebuild.
                    if (a.SettleTarget is Vector3 target)
                        a.SettleTarget = transform.InverseTransformPoint(m.transform.TransformPoint(target));
                }
                m.Grab.enabled = false;
                m.gameObject.SetActive(false);
                Destroy(m.gameObject);
            }
            _models.Clear();
            _solvers.Clear();
            foreach (var b in _bonds) Destroy(b.Root);
            _bonds.Clear();

            var live = new HashSet<string>();
            foreach (var atom in ws.Atoms) live.Add(atom.Id);
            var stale = new List<string>();
            foreach (var id in _atoms.Keys) if (!live.Contains(id)) stale.Add(id);
            foreach (var id in stale)
            {
                Destroy(_atoms[id].gameObject);
                _atoms.Remove(id);
            }

            foreach (var atom in ws.Atoms)
            {
                if (_atoms.TryGetValue(atom.Id, out var existing))
                {
                    existing.transform.position = frame.TransformPoint(_poses[atom.Id]);
                    continue;
                }
                var view = AtomView.Create(atom.Id, atom.Element, transform, _ctx.Theme);
                if (_showElectrons) view.SetNucleusScale(ElectronOverlay.NucleusScale);
                view.transform.position = _poses.TryGetValue(atom.Id, out var local)
                    ? frame.TransformPoint(local)
                    : frame.TransformPoint(DefaultSlot());
                _atoms[atom.Id] = view;
            }

            if (_dockAnchor != null && ws.FindAtom(_dockAnchor) == null) _dockAnchor = null;

            // F19: what each electron did since the last sync (bond formed, broken, charge changed, undo).
            var ledger = BuildLedger(ws);
            if (!ledger.Conserved)
                Debug.LogWarning($"[DrMole] Electron bookkeeping: {ledger.Total} placed, {ledger.Expected} expected.");
            var electronMoves = ElectronLedger.Diff(_ledger, ledger);
            _ledger = ledger;
            _electronJoinPair = null;

            var settled = new HashSet<string>();
            foreach (var component in ws.Components())
            {
                var views = new List<AtomView>();
                var sum = Vector3.zero;
                foreach (var atom in component.Atoms)
                {
                    views.Add(_atoms[atom.Id]);
                    sum += _atoms[atom.Id].transform.position;
                }
                bool docked = _dockAnchor != null && component.FindAtom(_dockAnchor) != null;
                var model = ModelView.Create(transform, sum / views.Count, views, docked);
                foreach (var view in views)
                    if (view.SettleTarget is Vector3 target)
                        view.SettleTarget = model.transform.InverseTransformPoint(transform.TransformPoint(target));
                model.HeldIndicator = _feedback.CreateHeldIndicator(model.transform);
                model.PullIndicator = _feedback.CreateHeldIndicator(model.transform);
                model.Grab.selectEntered.AddListener(args => OnModelGrabbed(model, args.interactorObject));
                model.Grab.selectExited.AddListener(args => OnSelectionEnded(model, args));
                _models.Add(model);

                foreach (var bond in component.Bonds)
                    _bonds.Add(CreateBond(model.transform, bond, component.IsIonic(bond), docked));
                foreach (var atom in component.Atoms)
                {
                    _atoms[atom.Id].SetCharge(atom.Charge);
                    bool marked = false;
                    foreach (var spec in component.Stereo) marked |= spec.Marks(atom.Id);
                    _atoms[atom.Id].SetStereoMarked(marked, _ctx.Theme.Connection);
                }

                if (docked) AddPullHandles(model);
                // Recognition only names the model; geometry comes from the chemistry rules alone.
                var recognition = component.Atoms.Count > 1 ? _ctx.Content.Catalog.Recognize(component) : null;
                AddNameTag(model, component, recognition);
                if (_showElectrons)
                    model.Electrons = ElectronOverlay.Create(model, component, ledger, AtomViewOf, _ctx.Theme, electronMoves, electronCenters);
                if (component.Atoms.Count > 1)
                {
                    var key = GeometryKey(component);
                    if (_settled.Contains(key)) settled.Add(key);
                    else StartGeometry(model, component, key, docked ? _dockAnchor : null);
                }
            }
            _settled.Clear();
            _settled.UnionWith(settled);
            _bondPress = null;
            if (_ringStart != null && !_models.Exists(m => Editable(m) && m.Contains(_ringStart))) _ringStart = null;
            _mirrored.RemoveWhere(key => ws.FindStereo(key) == null);
            _syncing = false;
            foreach (var grip in _retainedGrips)
            {
                if (!(grip.Hand is Behaviour hand) || hand == null || !hand.isActiveAndEnabled
                    || grip.Manager == null || !grip.Hand.isSelectActive || grip.Hand.interactablesSelected.Count != 0
                    || grip.SpaceRevision != _ctx.Gate.SpaceRevision || _ctx.Tracking.LostSince(grip.Started)) continue;
                var model = _models.Find(m => m.Contains(grip.AtomId));
                if (model != null && !model.Docked && !model.Grab.isSelected)
                {
                    model.Grab.interactionManager = grip.Manager;
                    grip.Manager.SelectEnter(grip.Hand, model.Grab);
                }
            }
            _retainedGrips.Clear();
        }

        BondVisual CreateBond(Transform parent, Bond bond, bool ionic, bool docked)
        {
            var visual = new BondVisual
            {
                BondId = bond.Id, Order = bond.Order, Ionic = ionic,
                A = _atoms[bond.AtomA], B = _atoms[bond.AtomB],
                Root = Shapes.Empty("Bond " + bond.Id, parent),
            };
            int parts = ionic ? IonicDots : bond.Order;
            // A coordinate bond (shared lone pair) is one stick in a paler blue; its tooltip names the donor.
            var material = bond.Kind == BondKind.Coordinate
                ? _ctx.Theme.Tint(_ctx.Theme.Connection, "Coordinate connector", new Color(0.62f, 0.84f, 0.96f))
                : _ctx.Theme.Connection;
            for (int i = 0; i < parts; i++)
            {
                var part = Shapes.Primitive(ionic ? PrimitiveType.Sphere : PrimitiveType.Cylinder, "Part " + i,
                    visual.Root.transform, Vector3.zero, Vector3.one, material).transform;
                visual.Parts.Add(part);
                visual.Renderers.Add(part.GetComponent<Renderer>());
            }
            SetBondTarget(visual, docked);
            return visual;
        }

        void SetBondTarget(BondVisual visual, bool enabled)
        {
            if (visual.Ionic) return;
            if (enabled && visual.Hit == null)
            {
                // Pinch target over the whole bond; only on the cradle, where atoms are not grabbed.
                var hit = Shapes.Primitive(PrimitiveType.Cylinder, "Bond Target", visual.Root.transform, Vector3.zero,
                    Vector3.one, _ctx.Theme.Connection, keepCollider: true);
                hit.SetActive(false);
                hit.GetComponent<Renderer>().enabled = false;
                var capsule = hit.GetComponent<Collider>();
                var target = hit.AddComponent<XRSimpleInteractable>();
                target.colliders.Add(capsule);
                var bondId = visual.BondId;
                target.selectEntered.AddListener(_ => BeginBondPress(bondId));
                target.selectExited.AddListener(args => EndBondPress(bondId, args.isCanceled));
                Tooltip.Add(hit, () => BondTip(bondId));
                visual.Hit = hit.transform;
                PlaceBond(visual, visual.A.transform.position, visual.B.transform.position, BondRadius);
            }
            if (visual.Hit != null) visual.Hit.gameObject.SetActive(enabled);
        }

        static readonly string[] OrderNames = { "", "Single", "Double", "Triple" };

        string BondTip(string bondId)
        {
            var ws = _ctx.Editor.Current;
            var bond = ws.FindBond(bondId);
            if (bond == null) return null;
            if (bond.Kind == BondKind.Coordinate)
                return $"<b>Coordinate bond</b>\n{ws.FindAtom(bond.AtomA).Element} shares a lone pair with {ws.FindAtom(bond.AtomB).Element}.";
            int next = GraphEditor.NextBondOrder(ws, bondId);
            return next == 0
                ? $"<b>{OrderNames[bond.Order]} bond</b>\nBoth atoms are full; free a connection to change it."
                : $"<b>{OrderNames[bond.Order]} bond</b>\n{LabInput.Pick("Pinch", "Click grip")} to make it {OrderNames[next].ToLowerInvariant()}.";
        }

        // Parallel sticks for double/triple bonds lie in the plane of a neighbor (or face the viewer).
        void PlaceBond(BondVisual bond, Vector3 a, Vector3 b, float radius)
        {
            if (bond.Ionic)
            {
                // Dots only in the gap between the two ions' surfaces.
                var gap = (b - a).normalized;
                a += gap * LabMetrics.AtomRadius(bond.A.Element);
                b -= gap * LabMetrics.AtomRadius(bond.B.Element);
                for (int i = 0; i < bond.Parts.Count; i++)
                {
                    float t = (i + 1f) / (bond.Parts.Count + 1f);
                    var dot = bond.Parts[i];
                    dot.position = Vector3.Lerp(a, b, t);
                    var parentScale = dot.parent.lossyScale;
                    float d = radius * 1.4f;
                    dot.localScale = new Vector3(d / parentScale.x, d / parentScale.y, d / parentScale.z);
                }
                return;
            }
            if (bond.Hit != null)
            {
                // Between the atom surfaces only, so pinching an atom still starts a pull.
                var dir = (b - a).normalized;
                Shapes.Span(bond.Hit, a + dir * LabMetrics.AtomRadius(bond.A.Element),
                    b - dir * LabMetrics.AtomRadius(bond.B.Element), 0.014f);
            }
            if (bond.Parts.Count == 1)
            {
                Shapes.Span(bond.Parts[0], a, b, radius);
                return;
            }
            var axis = b - a;
            var side = Vector3.Cross(axis, ReferenceNormal(bond, a, b));
            if (side.sqrMagnitude < 1e-10f) side = Vector3.Cross(axis, Vector3.up);
            if (side.sqrMagnitude < 1e-10f) side = Vector3.Cross(axis, Vector3.right);
            side = side.normalized;
            float strand = radius * 0.7f;
            float spacing = strand * 2.6f;
            for (int i = 0; i < bond.Parts.Count; i++)
            {
                var offset = side * spacing * (i - (bond.Parts.Count - 1) * 0.5f);
                Shapes.Span(bond.Parts[i], a + offset, b + offset, strand);
            }
        }

        Vector3 ReferenceNormal(BondVisual bond, Vector3 a, Vector3 b)
        {
            // A non-collinear neighbor of either end defines the molecular plane; the sticks lie in it.
            // Linear molecules (CO2, HCN) have none, so the sticks spread across the viewer's line of sight.
            var ws = _ctx.Editor.Current;
            var axis = b - a;
            foreach (var id in ws.Neighbors(bond.A.AtomId))
                if (id != bond.B.AtomId && _atoms.TryGetValue(id, out var n) && Planar(axis, n.transform.position - a, out var normal))
                    return normal;
            foreach (var id in ws.Neighbors(bond.B.AtomId))
                if (id != bond.A.AtomId && _atoms.TryGetValue(id, out var n) && Planar(axis, n.transform.position - b, out var normal))
                    return normal;
            var cam = Camera.main;
            return cam != null ? cam.transform.position - (a + b) * 0.5f : Vector3.forward;
        }

        static bool Planar(Vector3 axis, Vector3 toNeighbor, out Vector3 normal)
        {
            normal = Vector3.Cross(axis, toNeighbor);
            return normal.sqrMagnitude > 1e-4f * axis.sqrMagnitude * toNeighbor.sqrMagnitude;
        }

        Vector3 DefaultSlot()
        {
            int i = _defaultSlot++ % 6;
            return new Vector3(-0.15f + i * 0.06f, 0.08f, 0.02f);
        }

        // ---------- Name tags ----------

        // Compact reference-style labels. Partial graphs show their formula without inventing a compound name.
        void AddNameTag(ModelView model, ModelSnapshot component, Recognition recognition)
        {
            string name = null;
            if (component.Atoms.Count == 1)
            {
                var element = component.Atoms[0].Element;
                name = element + " · " + (_ctx.Content.Card(element)?.Name ?? element.ToString());
            }
            else if (recognition.Status == RecognitionStatus.Recognized)
            {
                var compoundName = recognition.Compound.Id == "water"
                    ? "Dihydrogen Oxide" : recognition.Compound.DisplayName;
                name = compoundName + " · " + component.Formula();
            }
            // Only stereoisomer entries fit: name nothing until the stereocentre is set.
            else if (recognition.Status == RecognitionStatus.StereoUnspecified) name = component.Formula() + " · which isomer?";
            else
            {
                // Not in the catalog: a name from the naming rules when one applies (no sourced facts with it).
                var systematic = Nomenclature.Name(component, ElementName);
                name = systematic?.Name != null ? Capitalized(systematic.Name) + " · " + component.Formula() : component.Formula();
            }
            // F07: the CIP descriptor of each specified stereo unit, e.g. "(R)" or "(Z)".
            var stereo = StereoDescriptors(component);
            if (stereo != null) name += " · " + stereo;
            // Author TMP at normal point sizes then scale into meters; sub-point fonts lose SDF detail.
            var tag = Shapes.Label("Name Tag", model.transform, Vector3.zero, name, 16f, 32f);
            tag.rectTransform.sizeDelta = new Vector2(32f, 5f);
            tag.transform.localScale = Vector3.one * 0.01f;
            tag.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            tag.gameObject.SetActive(_showNames);
            model.NameTag = tag;
        }

        string ElementName(Element element) => _ctx.Content.Card(element)?.Name ?? element.ToString();

        // "(R)", "(S)", "(E)", "(Z)" or several, e.g. "(R,S)"; null without specified stereo. A unit CIP cannot rank
        // shows "?" instead of a guessed descriptor.
        public static string StereoDescriptors(MolecularGraph component)
        {
            if (component.Stereo.Count == 0) return null;
            var parts = new List<string>();
            foreach (var spec in component.Stereo) parts.Add(Cip.Descriptor(component, spec) ?? "?");
            return "(" + string.Join(",", parts) + ")";
        }

        static string Capitalized(string text) => string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);

        // Just above the model's highest atom, turned to the viewer.
        static void PlaceNameTag(ModelView model, Transform viewer)
        {
            if (model.NameTag == null || model.Atoms.Count == 0) return;
            float top = float.MinValue;
            foreach (var atom in model.Atoms)
                top = Mathf.Max(top, atom.transform.position.y + LabMetrics.AtomRadius(atom.Element));
            var center = model.Centroid();
            var position = new Vector3(center.x, top + NameTagGap, center.z);
            var away = position - viewer.position;
            if (away.sqrMagnitude < 1e-8f) return;
            model.NameTag.transform.SetPositionAndRotation(position, Quaternion.LookRotation(away, Vector3.up));
        }

        // ---------- Geometry ----------

        // Identity, charge and connectivity: what the solver's targets depend on. Positions are not part of it.
        static string GeometryKey(ModelSnapshot component)
        {
            var key = new System.Text.StringBuilder();
            foreach (var atom in component.Atoms) key.Append(atom.Id).Append(':').Append(atom.Element).Append(atom.Charge).Append(';');
            foreach (var bond in component.Bonds)
                key.Append(bond.AtomA).Append('-').Append(bond.AtomB).Append(bond.Kind).Append(bond.Order).Append(';');
            foreach (var spec in component.Stereo) key.Append(spec.Key).Append(spec.Sign).Append(';');
            return key.ToString();
        }

        void StartGeometry(ModelView model, ModelSnapshot component, string key, string anchor)
        {
            var job = new GeometryJob { Solver = new GeometrySolver(component, _ctx.Content.Geometry), Key = key, Anchor = anchor };
            GeometryStarts++;
            RestartGeometry(model, job);
        }

        // Model-local positions in angstrom; the display scale is applied exactly once, here.
        void RestartGeometry(ModelView model, GeometryJob job)
        {
            _geometry.Clear();
            foreach (var atom in model.Atoms)
            {
                var p = atom.transform.localPosition / LabMetrics.MetersPerAngstrom;
                _geometry[atom.AtomId] = new Vec3(p.x, p.y, p.z);
            }
            job.Solver.Start(_geometry, job.Anchor);
            _solvers[model] = job;
        }

        void RelaxModels()
        {
            if (_solvers.Count == 0 || _syncing) return;
            int work = GeometryWorkPerFrame;
            ModelView finished = null;
            foreach (var pair in _solvers)
            {
                if (work <= 0) break;
                var solver = pair.Value.Solver;
                int iterations = System.Math.Max(1, work / System.Math.Max(1, solver.TermCount));
                work -= iterations * solver.TermCount;
                bool done = solver.Step(iterations);
                // Publish only coherent iterates; each atom eases toward its target.
                _geometry.Clear();
                solver.Read(_geometry);
                foreach (var atom in pair.Key.Atoms)
                    if (_geometry.TryGetValue(atom.AtomId, out var p) && IsFinite(p))
                        atom.SettleTarget = new Vector3((float)p.X, (float)p.Y, (float)p.Z) * LabMetrics.MetersPerAngstrom;
                if (done && finished == null) finished = pair.Key;
            }
            if (finished == null) return;
            _settled.Add(_solvers[finished].Key);
            _solvers.Remove(finished);
        }

        static bool IsFinite(Vec3 p) => !(double.IsNaN(p.X) || double.IsNaN(p.Y) || double.IsNaN(p.Z)
            || double.IsInfinity(p.X) || double.IsInfinity(p.Y) || double.IsInfinity(p.Z));

        // Tests and diagnostics: true while any model still has geometry work scheduled.
        public bool Relaxing => _solvers.Count > 0;

        // F06 Why Lens: a model is settled once its solve finished (or none was needed).
        public bool IsSettled(ModelView model) => model != null && !_solvers.ContainsKey(model);

        // F06: the model's pose in angstroms, model-local frame; settle targets when known, else the shown pose.
        public Dictionary<string, Vec3> PoseOf(ModelView model)
        {
            var pose = new Dictionary<string, Vec3>();
            foreach (var atom in model.Atoms)
            {
                var p = (atom.SettleTarget ?? atom.transform.localPosition) / LabMetrics.MetersPerAngstrom;
                pose[atom.AtomId] = new Vec3(p.x, p.y, p.z);
            }
            return pose;
        }
        // Solves started since boot; each re-solve of an edited model counts once.
        public int GeometryStarts { get; private set; }

        // ---------- Join ----------

        ModelView _joinModel;
        AtomView _joinHeldAtom;
        AtomView _joinOtherAtom;

        void UpdateJoinPreview()
        {
            ModelView held = null;
            foreach (var m in _models)
                if (m.IsHeld && m.Grab.interactorsSelecting.Count == 1 && m.SelectSpaceRevision == _ctx.Gate.SpaceRevision
                    && !_ctx.Tracking.LostSince(m.SelectTime)) { held = m; break; }

            if (held == null || _ctx.Trash?.IsReadyFor(held) == true)
            {
                if (_joinModel != null && _ctx.Gate.Active?.Kind == PreviewKind.Join) _ctx.Gate.Cancel();
                _joinModel = null;
                _rejectedPair = null;
                return;
            }

            var ws = _ctx.Editor.Current;
            AtomView bestA = null, bestB = null;
            float best = LabMetrics.JoinRadius;
            foreach (var a in held.Atoms)
            {
                if (!ws.CanJoinMore(a.AtomId)) continue;
                foreach (var other in _models)
                {
                    if (other == held) continue;
                    foreach (var b in other.Atoms)
                    {
                        if (!ws.CanJoinMore(b.AtomId)) continue;
                        float d = Vector3.Distance(a.transform.position, b.transform.position);
                        // Same rule the editor validates with, so an incompatible nearer atom cannot hide a valid join.
                        if (d < best && ChemistryRules.JoinKind(ws, a.AtomId, b.AtomId, out _, out _) == ErrorCode.None)
                        { best = d; bestA = a; bestB = b; }
                    }
                }
            }

            if (bestA == null)
            {
                if (_ctx.Gate.Active?.Kind == PreviewKind.Join) _ctx.Gate.Cancel();
                _joinModel = null;
                ExplainRejectedJoin(held, ws);
                return;
            }
            _rejectedPair = null;

            var preview = _ctx.Gate.ProposeJoin(bestA.AtomId, bestB.AtomId);
            if (preview == null) return;
            _joinModel = held;
            _joinHeldAtom = bestA;
            _joinOtherAtom = bestB;
            ShowJoin();
        }

        // F03 rejection reasons: a held atom brought into contact with another model's atom where no join is valid
        // says why once per pair (the same rule the editor validates with), instead of silently doing nothing.
        const float RejectRadius = 0.08f;
        string _rejectedPair;
        public string LastJoinRejection { get; private set; }

        void ExplainRejectedJoin(ModelView held, WorkspaceSnapshot ws)
        {
            AtomView nearA = null, nearB = null;
            float best = RejectRadius;
            foreach (var a in held.Atoms)
                foreach (var other in _models)
                {
                    if (other == held) continue;
                    foreach (var b in other.Atoms)
                    {
                        float d = Vector3.Distance(a.transform.position, b.transform.position);
                        if (d < best) { best = d; nearA = a; nearB = b; }
                    }
                }
            if (nearA == null) { _rejectedPair = null; return; }
            var key = nearA.AtomId + "|" + nearB.AtomId;
            if (key == _rejectedPair) return;
            _rejectedPair = key;
            if (ChemistryRules.JoinKind(ws, nearA.AtomId, nearB.AtomId, out _, out var detail) == ErrorCode.None || detail == null) return;
            LastJoinRejection = detail;
            var tip = held.GetComponent<Tooltip>();
            if (tip == null) tip = Tooltip.Add(held.gameObject, () => null);
            tip.Flash("<b>Can't join here</b>\n" + detail);
            // F14: the tooltip carries the reason; the sound and pulse only draw attention to it.
            LabAudio.Play(SoundCue.Reject, nearB.transform.position);
            foreach (var holder in held.Grab.interactorsSelecting) LabHaptics.Pulse(holder as Object, LabHaptics.Light, 0.04f);
        }

        // Join assistance (CHEMISTRY G2): the incoming atom lands on a free local site of its partner at the parameter
        // bond length, the equivalent site nearest where the hand brought it. The solver then relaxes both models.
        Vector3 JoinSite(AtomView incoming, AtomView partner)
        {
            var ws = _ctx.Editor.Current;
            var frame = partner.transform.parent;
            var center = frame.InverseTransformPoint(partner.transform.position);
            var hint = ToVec(frame.InverseTransformPoint(incoming.transform.position) - center);
            var geometry = _ctx.Content.Geometry;
            ChemistryRules.JoinKind(ws, incoming.AtomId, partner.AtomId, out var kind, out _);
            Vec3 direction;
            double length;
            if (kind == BondKind.Ionic)
            {
                direction = GeometryParameters.FreeSite(new Vec3[0], 0, hint);
                length = geometry.AssociationLength;
            }
            else
            {
                var neighbors = new List<Vec3>();
                foreach (var bond in ws.Bonds)
                    if (bond.Kind != BondKind.Ionic && bond.Touches(partner.AtomId))
                        neighbors.Add(ToVec(frame.InverseTransformPoint(_atoms[bond.Other(partner.AtomId)].transform.position) - center));
                var info = ChemistryAnalysis.Analyze(ws).Atom(partner.AtomId);
                int domains = GeometryParameters.Domains(info.State, neighbors.Count, info.OpenUnits, ws.Donated(partner.AtomId));
                direction = GeometryParameters.FreeSite(neighbors, domains, hint);
                length = geometry.BondLength(incoming.Element, partner.Element, 1);
            }
            var offset = new Vector3((float)direction.X, (float)direction.Y, (float)direction.Z);
            return frame.TransformPoint(center + offset * (float)(length * LabMetrics.MetersPerAngstrom));
        }

        static Vec3 ToVec(Vector3 v) => new Vec3(v.x, v.y, v.z);

        void ShowJoin() => _feedback.ShowJoin(_joinHeldAtom.transform.position, _joinOtherAtom.transform.position,
            LabMetrics.AtomRadius(_joinHeldAtom.Element), LabMetrics.AtomRadius(_joinOtherAtom.Element));

        static AtomView NearestAtom(ModelView model, Vector3 point)
        {
            AtomView best = null;
            float distance = float.MaxValue;
            foreach (var atom in model.Atoms)
            {
                float d = (atom.transform.position - point).sqrMagnitude;
                if (d < distance) { best = atom; distance = d; }
            }
            return best;
        }

        // Second-hand quick pinch on a held molecule: a tap on a bond changes its order, a tap on an atom starts or
        // completes a ring closure (or cycles a stereo configuration). Holding and pulling still cuts a bond.
        sealed class HeldTap
        {
            public ModelView Model;
            public IXRSelectInteractor Hand;
            public double Start;
            public Vector3 Point;
        }
        HeldTap _heldTap;
        const float TapTravel = 0.02f;

        void OnModelGrabbed(ModelView model, IXRSelectInteractor hand)
        {
            if (model.Grab.interactorsSelecting.Count > 1)
            {
                var attach = hand.GetAttachTransform(model.Grab);
                _heldTap = attach == null ? null : new HeldTap
                    { Model = model, Hand = hand, Start = Time.realtimeSinceStartupAsDouble, Point = attach.position };
                _ctx.Trash?.Cancel(model);
                BeginTwoHandPull(model, hand);
                return;
            }
            model.SelectTime = _ctx.Tracking.Now;
            model.SelectSpaceRevision = _ctx.Gate.SpaceRevision;
            model.GrabStart = model.transform.position;
            model.HeldAtom = NearestAtom(model, hand.GetAttachTransform(model.Grab).position);
            _ctx.Trash?.BeginModel(model, hand);
        }

        void OnSelectionEnded(ModelView model, SelectExitEventArgs args)
        {
            var tap = _heldTap;
            if (tap != null && tap.Model == model && tap.Hand == args.interactorObject)
            {
                _heldTap = null;
                var attach = args.interactorObject.GetAttachTransform(model.Grab);
                bool quick = !args.isCanceled && Time.realtimeSinceStartupAsDouble - tap.Start < TapSeconds
                             && (attach == null || Vector3.Distance(attach.position, tap.Point) < TapTravel);
                if (quick && model.Grab.interactorsSelecting.Count > 0)
                {
                    if (_pull != null && _pull.Model == model) EndPull(commit: false);
                    TapHeld(model, tap.Point);
                    model.HeldAtom = NearestAtom(model, model.Grab.interactorsSelecting[0].GetAttachTransform(model.Grab).position);
                    return;
                }
            }
            if (_pull != null && _pull.TwoHanded && _pull.Model == model)
            {
                _ctx.Trash?.Cancel(model);
                // Releasing the anchoring hand cancels. Only the pulling hand can confirm the cut.
                EndPull(!args.isCanceled && args.interactorObject == _pull.Interactor);
                if (model.Grab.interactorsSelecting.Count > 0)
                    model.HeldAtom = NearestAtom(model, model.Grab.interactorsSelecting[0].GetAttachTransform(model.Grab).position);
                return;
            }
            if (model.Grab.interactorsSelecting.Count > 0) return;
            if (args.isCanceled) CancelModelGesture(model);
            else OnModelReleased(model, args.interactorObject);
        }

        void CancelModelGesture(ModelView model)
        {
            _ctx.Trash?.Cancel(model);
            if (_joinModel != model) return;
            _ctx.Gate.Cancel();
            _joinModel = null;
        }

        const float MoveHintDistance = 0.05f;

        void OnModelReleased(ModelView model, IXRSelectInteractor owner)
        {
            if (_syncing || _dirty || !isActiveAndEnabled)
            {
                _ctx.Trash?.Cancel(model);
                return;
            }
            var preview = _ctx.Gate.Active;
            if (_ctx.Tracking.LostSince(model.SelectTime) || model.SelectSpaceRevision != _ctx.Gate.SpaceRevision)
            {
                // Release caused by tracking loss: never commit, never throw.
                _ctx.Trash?.Cancel(model);
                _ctx.Gate.Cancel();
                _joinModel = null;
                return;
            }

            if (_ctx.Trash?.ReleaseModel(model, owner, false) == true)
            {
                _ctx.Gate.Cancel();
                _joinModel = null;
                return;
            }

            ModelReleased?.Invoke(model);
            if (Vector3.Distance(model.transform.position, model.GrabStart) > MoveHintDistance) _ctx.Hints?.NotifyMoved();

            if (preview != null && preview.Kind == PreviewKind.Join && _joinModel == model)
            {
                var a = _joinHeldAtom;
                var b = _joinOtherAtom;
                if (a == null || b == null || _ctx.Gate.IsStale(preview)
                    || Vector3.Distance(a.transform.position, b.transform.position) > LabMetrics.JoinRadius)
                {
                    CancelModelGesture(model);
                    return;
                }
                var target = JoinSite(a, b);
                var previousPosition = model.transform.position;
                model.transform.position += target - a.transform.position;
                var result = _ctx.Gate.Commit(preview);
                if (result.Ok)
                {
                    _formingBondId = result.Workspace.FindBondBetween(a.AtomId, b.AtomId).Id;
                    _formationElapsed = 0;
                    _feedback.PlayJoin(a.transform.position, b.transform.position);
                    LabHaptics.Pulse(owner as Object, LabHaptics.Medium, 0.06f);
                    Built?.Invoke(a.AtomId);
                }
                else model.transform.position = previousPosition;
                _joinModel = null;
                return;
            }

            // Deferred: changing interactables inside their own select callback is unsafe.
            if (_dockAnchor == null && CradleOut && Vector3.Distance(model.Centroid(), _cradle.position) < 0.07f)
                _dockRequest = model;
        }

        // ---------- Cradle and detach ----------

        // A cradle tap (also used by tests). On an atom with a free site it starts or completes a ring closure
        // inside the docked model through the same join validator; on a complete stereocenter or C=C end it cycles
        // the configuration: fixed as shown, mirrored, unspecified.
        public void TapAtom(string atomId)
        {
            if (_syncing || _dirty || _pull != null) return;
            var model = _models.Find(m => Editable(m) && m.Contains(atomId));
            if (model == null) return;
            if (_ctx.Editor.Current.HasOpenSite(atomId)) { TapRingSite(model, atomId); return; }
            _ringStart = null;
            TapStereo(model, atomId);
        }

        // A tap on a held molecule: the closest bond (by its axis) or atom under the tapping hand.
        void TapHeld(ModelView model, Vector3 point)
        {
            var atom = NearestAtom(model, point);
            float atomDistance = atom != null ? Vector3.Distance(point, atom.transform.position) : float.MaxValue;
            BondVisual nearestBond = null;
            float bondDistance = float.MaxValue;
            foreach (var bond in _bonds)
            {
                if (bond.Ionic || bond.A == null || bond.B == null || !model.Atoms.Contains(bond.A)) continue;
                Vector3 a = bond.A.transform.position, b = bond.B.transform.position, ab = b - a;
                float t = ab.sqrMagnitude < 1e-8f ? 0f : Mathf.Clamp(Vector3.Dot(point - a, ab) / ab.sqrMagnitude, .2f, .8f);
                float d = Vector3.Distance(point, a + ab * t);
                if (d < bondDistance) { bondDistance = d; nearestBond = bond; }
            }
            if (nearestBond != null && bondDistance < atomDistance) _bondOrderRequest = nearestBond.BondId;
            else if (atom != null) TapAtom(atom.AtomId);
        }

        // Tests and diagnostics: the selected first atom of a ring closure, or null.
        public string RingStart => _ringStart;

        void TapRingSite(ModelView model, string atomId)
        {
            var start = _ringStart;
            if (start == null || start == atomId || !model.Contains(start) || !_ctx.Editor.Current.HasOpenSite(start))
            {
                _ringStart = start == atomId ? null : atomId;
                return;
            }
            _ctx.Gate.Cancel();
            var preview = _ctx.Gate.ProposeJoin(start, atomId);
            // Not a valid pair (already bonded, incompatible sites): the new tap becomes the start instead.
            if (preview == null) { _ringStart = atomId; return; }
            _ringStart = null;
            var result = _ctx.Gate.Commit(preview);
            if (!result.Ok) return;
            _formingBondId = result.Workspace.FindBondBetween(start, atomId).Id;
            _formationElapsed = 0;
            _feedback.PlayJoin(_atoms[start].transform.position, _atoms[atomId].transform.position);
            Built?.Invoke(atomId);
        }

        void TapStereo(ModelView model, string atomId)
        {
            var ws = _ctx.Editor.Current;
            var unit = StereoRules.UnitAt(ws, atomId);
            if (unit == null) return;
            var current = ws.FindStereo(unit.Key);
            GraphCommand command;
            if (current == null)
            {
                // Fix what the settled model shows; a pose that is still relaxing or easing is not read.
                if (_solvers.ContainsKey(model) || model.Atoms.Exists(a => a.SettleTarget != null)) return;
                _geometry.Clear();
                foreach (var atom in model.Atoms)
                {
                    var p = atom.transform.localPosition;
                    _geometry[atom.AtomId] = new Vec3(p.x, p.y, p.z);
                }
                int sign = StereoRules.Measure(unit, _geometry);
                if (sign == 0) return;
                command = new GraphCommand.SetStereo(unit.Kind, unit.Atoms, sign);
                _mirrored.Remove(unit.Key);
            }
            else if (!_mirrored.Contains(unit.Key))
            {
                command = new GraphCommand.SetStereo(current.Kind, current.Atoms, -current.Sign);
                _mirrored.Add(unit.Key);
            }
            else
            {
                command = new GraphCommand.SetStereo(current.Kind, current.Atoms, 0);
                _mirrored.Remove(unit.Key);
            }
            _ctx.Gate.Cancel();
            if (_ctx.Editor.Apply(command, ws.Revision).Ok) Built?.Invoke(atomId);
        }

        // Pinch on a docked bond (also used by tests). Release within TapSeconds changes the order; holding for
        // RemoveHoldSeconds shows the remove preview on exactly that bond, and releasing then removes it (Undo
        // restores it; atoms are kept). Releasing in between, or a cancelled select, changes nothing.
        public void BeginBondPress(string bondId)
        {
            if (_pull != null || _dirty || _syncing || !IsDockedBond(bondId)) return;
            _bondPress = new BondPress { BondId = bondId, Start = Time.realtimeSinceStartupAsDouble };
        }

        public void EndBondPress(string bondId, bool canceled = false)
        {
            var press = _bondPress;
            if (press == null || press.BondId != bondId) return;
            _bondPress = null;
            var preview = _ctx.Gate.Active;
            bool removing = press.Armed && preview != null && preview.Kind == PreviewKind.Detach && preview.BondId == bondId;
            if (canceled || !IsDockedBond(bondId) || (!press.Armed && Time.realtimeSinceStartupAsDouble - press.Start >= TapSeconds) || (press.Armed && !removing))
            {
                if (removing) _ctx.Gate.Cancel();
                return;
            }
            if (!press.Armed) { PinchBond(bondId); return; }
            var bond = _ctx.Editor.Current.FindBond(bondId);
            var a = _atoms[bond.AtomA].transform.position;
            var b = _atoms[bond.AtomB].transform.position;
            if (_ctx.Gate.Commit(preview).Ok) _feedback.PlayBreak(a, b);
        }

        void UpdateBondPress()
        {
            if (_bondPress == null || _bondPress.Armed) return;
            if (Time.realtimeSinceStartupAsDouble - _bondPress.Start < RemoveHoldSeconds) return;
            _bondPress.Armed = _ctx.Gate.ProposeDetach(_bondPress.BondId) != null;
            if (!_bondPress.Armed) _bondPress = null;
        }

        // A pinch on a docked bond (also used by tests). Applied next Update.
        public void PinchBond(string bondId) => _bondOrderRequest = bondId;

        // Docks the model holding this atom on the cradle (also used by tests).
        public void DockModelOf(string atomId)
        {
            var model = _models.Find(m => m.Contains(atomId));
            if (model != null && _dockAnchor == null && CradleOut) Dock(model);
        }

        // Bond order currently drawn for a bond (sticks), or 0 when it is not shown. For tests and diagnostics.
        public int DrawnOrder(string bondId)
        {
            var visual = _bonds.Find(b => b.BondId == bondId);
            return visual == null || visual.Ionic ? 0 : visual.Parts.Count;
        }

        void ChangeBondOrder(string bondId)
        {
            if (_pull != null || _dirty || _syncing || !IsDockedBond(bondId)) return;
            var ws = _ctx.Editor.Current;
            int next = GraphEditor.NextBondOrder(ws, bondId);
            var bond = ws.FindBond(bondId);
            if (next == 0 || bond == null) return;
            _ctx.Gate.Cancel();
            var result = _ctx.Editor.Apply(new GraphCommand.SetBondOrder(bondId, next), ws.Revision);
            if (!result.Ok) return;
            _formingBondId = bondId;
            _formationElapsed = 0;
            _feedback.PlayJoin(_atoms[bond.AtomA].transform.position, _atoms[bond.AtomB].transform.position);
            Built?.Invoke(bond.AtomA);
        }

        void Dock(ModelView model)
        {
            _dockAnchor = model.Atoms[0].AtomId;
            model.transform.position += _cradle.position - model.Centroid();
            model.Docked = true;
            model.Grab.enabled = false;
            AddPullHandles(model);
            foreach (var bond in _bonds)
                if (model.Contains(bond.A.AtomId)) SetBondTarget(bond, true);
            _cradleFramePosition = transform.InverseTransformPoint(_cradle.position);
            _cradleFrameRotation = Quaternion.Inverse(transform.rotation) * _cradle.rotation;
        }

        bool IsDockedBond(string bondId)
        {
            var bond = _ctx.Editor.Current.FindBond(bondId);
            return bond != null && _models.Exists(m => Editable(m) && m.Contains(bond.AtomA));
        }

        // Bond-order and ring/stereo taps apply to a docked model (cradle) or one held in the other hand.
        static bool Editable(ModelView model) => model.Docked || model.IsHeld;

        void FollowCradle()
        {
            if (_dockAnchor == null || _cradle == null) return;
            var position = transform.InverseTransformPoint(_cradle.position);
            var rotation = Quaternion.Inverse(transform.rotation) * _cradle.rotation;
            if ((position - _cradleFramePosition).sqrMagnitude < 1e-10f
                && Quaternion.Angle(rotation, _cradleFrameRotation) < .001f) return;
            if (_pull != null) EndPull(commit: false);
            _bondPress = null;
            _bondOrderRequest = null;
            _ctx.Gate.Cancel();
            var model = _models.Find(m => m.Docked);
            if (model != null)
            {
                var delta = rotation * Quaternion.Inverse(_cradleFrameRotation);
                var offset = transform.InverseTransformPoint(model.transform.position) - _cradleFramePosition;
                model.transform.position = transform.TransformPoint(position + delta * offset);
                model.transform.rotation = transform.rotation * delta * Quaternion.Inverse(transform.rotation) * model.transform.rotation;
            }
            _cradleFramePosition = position;
            _cradleFrameRotation = rotation;
        }

        public bool HasDocked => _models.Exists(m => m.Docked);

        // Hand menu: Undock.
        public void Undock()
        {
            FollowCradle();
            var model = _models.Find(m => m.Docked);
            _dockAnchor = null;
            _ringStart = null;
            _bondPress = null;
            _bondOrderRequest = null;
            _ctx.Gate.Cancel();
            if (model == null) return;
            if (_pull != null) EndPull(commit: false);
            foreach (var a in model.Atoms) RemovePullHandle(a);
            model.Docked = false;
            foreach (var bond in _bonds)
                if (model.Contains(bond.A.AtomId)) SetBondTarget(bond, false);
            model.transform.position += transform.parent.up * 0.1f + transform.parent.forward * -0.05f;
            model.Grab.enabled = true;
        }

        void AddPullHandles(ModelView model)
        {
            if (model.Atoms.Count < 2) return;
            foreach (var atom in model.Atoms)
            {
                var handle = atom.gameObject.AddComponent<XRSimpleInteractable>();
                handle.colliders.Add(atom.Collider);
                var captured = atom;
                handle.selectEntered.AddListener(args => BeginPull(captured, model, args.interactorObject));
                handle.selectExited.AddListener(args => { if (_pull != null && _pull.Atom == captured) EndPull(commit: !args.isCanceled); });
                atom.PullHandle = handle;
            }
        }

        static void RemovePullHandle(AtomView atom)
        {
            if (atom.PullHandle == null) return;
            DestroyImmediate(atom.PullHandle);
            atom.PullHandle = null;
        }

        void BeginPull(AtomView atom, ModelView model, IXRSelectInteractor interactor)
        {
            if (_pull != null || _dirty || _syncing) return;
            _ctx.Gate.Cancel();
            _joinModel = null;
            _solvers.TryGetValue(model, out var interrupted);
            _solvers.Remove(model);
            foreach (var member in model.Atoms) member.SettleTarget = null;
            _pull = new PullState
            {
                Interrupted = interrupted,
                Atom = atom,
                Model = model,
                Interactor = interactor,
                RestLocal = atom.transform.localPosition,
                StartTime = _ctx.Tracking.Now,
                SpaceRevision = _ctx.Gate.SpaceRevision,
                Handle = atom.PullHandle,
            };
            _pull.FragmentRest[atom] = atom.transform.localPosition;
        }

        void BeginTwoHandPull(ModelView model, IXRSelectInteractor hand)
        {
            if (_pull != null || _dirty || _syncing || model.Docked || model.Grab.interactorsSelecting.Count != 2
                || model.SelectSpaceRevision != _ctx.Gate.SpaceRevision || _ctx.Tracking.LostSince(model.SelectTime)) return;
            _ctx.Gate.Cancel();
            _joinModel = null;
            var point = hand.GetAttachTransform(model.Grab).position;
            var atom = NearestAtom(model, point);
            if (atom == null || atom == model.HeldAtom
                || Vector3.Distance(point, atom.transform.position) > LabMetrics.AtomRadius(atom.Element) + 0.04f) return;
            // Only a bridge that separates the two grasped atoms is a clear cut target. Rings stay intact.
            Bond cut = null;
            HashSet<string> fragment = null;
            foreach (var bond in _ctx.Editor.Current.Bonds)
            {
                if (!bond.Touches(atom.AtomId)) continue;
                var side = FragmentAfterCut(_ctx.Editor.Current, bond, atom.AtomId);
                if (side.Contains(model.HeldAtom.AtomId)) continue;
                if (cut != null) return;
                cut = bond;
                fragment = side;
            }
            if (cut == null) return;
            _solvers.TryGetValue(model, out var interrupted);
            _solvers.Remove(model);
            foreach (var member in model.Atoms) member.SettleTarget = null;
            _pull = new PullState
            {
                Interrupted = interrupted,
                Atom = atom, Model = model, Interactor = hand, Handle = model.Grab,
                RestLocal = atom.transform.localPosition, StartTime = model.SelectTime,
                SpaceRevision = model.SelectSpaceRevision, TwoHanded = true, BondId = cut.Id,
                AttachOffset = model.transform.InverseTransformVector(atom.transform.position - point),
            };
            foreach (var id in fragment) _pull.FragmentRest[_atoms[id]] = _atoms[id].transform.localPosition;
        }

        void UpdatePull()
        {
            if (_pull == null) return;
            if (_ctx.Tracking.LostSince(_pull.StartTime) || _pull.SpaceRevision != _ctx.Gate.SpaceRevision)
            { EndPull(commit: false); return; }
            var attach = _pull.Interactor.GetAttachTransform(_pull.Handle);
            var rest = _pull.Model.transform.TransformPoint(_pull.RestLocal);
            var pull = attach.position + _pull.Model.transform.TransformVector(_pull.AttachOffset) - rest;
            float distance = pull.magnitude;
            if (_pull.StartPull == null) _pull.StartPull = pull;
            _pull.MaxTravel = Mathf.Max(_pull.MaxTravel, (pull - _pull.StartPull.Value).magnitude);
            var offset = _pull.Model.transform.InverseTransformVector(Vector3.ClampMagnitude(pull, 0.14f));
            foreach (var member in _pull.FragmentRest) member.Key.transform.localPosition = member.Value + offset;

            var bond = _pull.TwoHanded ? _ctx.Editor.Current.FindBond(_pull.BondId) : ChooseBond(_pull.Atom, rest, pull);
            if (bond == null) return;
            if (distance > LabMetrics.DetachPullDistance)
            {
                var preview = _ctx.Gate.ProposeDetach(bond.Id);
                if (preview != null)
                {
                    _pull.BondId = bond.Id;
                    // Past the red zone the bond snaps while still held; each hand keeps its own piece.
                    if (distance > LabMetrics.DetachSnapDistance)
                        EndPull(commit: true, snapped: true);
                }
            }
            else if (distance < LabMetrics.DetachCancelDistance && _ctx.Gate.Active?.Kind == PreviewKind.Detach)
            {
                _ctx.Gate.Cancel();
                if (!_pull.TwoHanded) _pull.BondId = null;
            }
        }

        // Terminal atoms have one bond; otherwise take the bond most opposite the pull.
        Bond ChooseBond(AtomView atom, Vector3 rest, Vector3 pull)
        {
            var ws = _ctx.Editor.Current;
            Bond best = null;
            float bestScore = float.MaxValue;
            foreach (var bond in ws.Bonds)
            {
                if (!bond.Touches(atom.AtomId)) continue;
                // A ring bond has no side to pull away; it is removed with a hold on the bond instead.
                if (FragmentAfterCut(ws, bond, atom.AtomId).Contains(bond.Other(atom.AtomId))) continue;
                var neighbor = _atoms[bond.Other(atom.AtomId)];
                float score = Vector3.Dot((neighbor.transform.position - rest).normalized, pull.normalized);
                if (score < bestScore) { bestScore = score; best = bond; }
            }
            return best;
        }

        void EndPull(bool commit, bool snapped = false)
        {
            var pull = _pull;
            _pull = null;
            var stretchedPosition = pull.Atom.transform.position;
            foreach (var member in pull.FragmentRest)
                if (member.Key != null) member.Key.transform.localPosition = member.Value;
            var preview = _ctx.Gate.Active;
            bool lost = _ctx.Tracking.LostSince(pull.StartTime) || pull.SpaceRevision != _ctx.Gate.SpaceRevision;
            if (commit && !lost && !pull.TwoHanded && pull.MaxTravel < TapDistance && _ctx.Tracking.Now - pull.StartTime < TapSeconds)
            {
                if (preview != null && preview.Kind == PreviewKind.Detach) _ctx.Gate.Cancel();
                if (pull.Interrupted != null && _models.Contains(pull.Model)) RestartGeometry(pull.Model, pull.Interrupted);
                TapAtom(pull.Atom.AtomId);
                return;
            }
            if (!commit || lost || preview == null || preview.Kind != PreviewKind.Detach || preview.BondId != pull.BondId)
            {
                if (preview != null && preview.Kind == PreviewKind.Detach) _ctx.Gate.Cancel();
                // Topology is unchanged: an interrupted relaxation continues from the restored pose.
                if (pull.Interrupted != null && pull.Model != null && _models.Contains(pull.Model))
                    RestartGeometry(pull.Model, pull.Interrupted);
                return;
            }

            var ws = _ctx.Editor.Current;
            var bond = ws.FindBond(pull.BondId);
            if (bond == null) { _ctx.Gate.Cancel(); return; }
            string keepSide = bond.Other(pull.Atom.AtomId);
            var otherPosition = _atoms[keepSide].transform.position;
            var fragment = FragmentAfterCut(ws, bond, pull.Atom.AtomId);
            var direction = stretchedPosition - pull.Atom.transform.position;
            var offset = pull.TwoHanded ? direction
                : direction.sqrMagnitude > 1e-8f ? direction.normalized * 0.12f : transform.up * 0.12f;
            var result = _ctx.Gate.Commit(preview);
            if (!result.Ok) return;
            if (pull.TwoHanded)
                foreach (var anchorHand in pull.Model.Grab.interactorsSelecting)
                    if (anchorHand != pull.Interactor)
                        _retainedGrips.Add(new RetainedGrip
                        {
                            Hand = anchorHand, Manager = pull.Model.Grab.interactionManager,
                            AtomId = pull.Model.HeldAtom.AtomId, Started = pull.StartTime, SpaceRevision = pull.SpaceRevision,
                        });
            // A snap happens mid-gesture: the pulling hand is still closed, so it carries the freed piece.
            if (snapped && pull.Handle is XRBaseInteractable handle && handle.interactionManager != null)
                _retainedGrips.Add(new RetainedGrip
                {
                    Hand = pull.Interactor, Manager = handle.interactionManager,
                    AtomId = pull.Atom.AtomId, Started = pull.StartTime, SpaceRevision = pull.SpaceRevision,
                });
            var frame = transform.parent;
            foreach (var id in fragment)
                _pending[id] = frame.InverseTransformPoint(_atoms[id].transform.position + offset);
            if (fragment.Contains(_dockAnchor)) _dockAnchor = keepSide;
            foreach (var visual in _bonds)
                if (visual.BondId == bond.Id) visual.Root.SetActive(false);
            _feedback.PlayBreak(stretchedPosition, otherPosition);
            LabHaptics.Pulse(pull.Interactor as Object, LabHaptics.Strong, 0.08f);
        }

        static HashSet<string> FragmentAfterCut(MolecularGraph graph, Bond cut, string start)
        {
            var seen = new HashSet<string>();
            var stack = new Stack<string>();
            stack.Push(start);
            while (stack.Count > 0)
            {
                var id = stack.Pop();
                if (!seen.Add(id)) continue;
                foreach (var bond in graph.Bonds)
                    if (bond != cut && bond.Touches(id)) stack.Push(bond.Other(id));
            }
            return seen;
        }

        void ReturnLostModels()
        {
            if (_ctx.Tray == null || Time.unscaledTime < _retryRecoveryAt) return;
            foreach (var m in _models)
            {
                if (m.IsHeld || m.Docked) continue;
                if (_ctx.Tray.IsLost(m.Centroid()) && !ReturnModel(m))
                    _retryRecoveryAt = Time.unscaledTime + .5f;
            }
        }

        public string RecoveryProblem { get; private set; }

        // Explicit recovery also brings back models that are visible but awkward to reach.
        public int BringBackModels()
        {
            if (_ctx.Tray == null || !isActiveAndEnabled || _dirty || _syncing) return 0;
            RecoveryProblem = null;
            int count = 0;
            foreach (var model in _models)
            {
                if (model.IsHeld || model.Docked) continue;
                if (ReturnModel(model)) count++;
            }
            return count;
        }

        bool ReturnModel(ModelView model)
        {
            if (!_ctx.Tray.TryNextSlot(model, out var position))
            {
                RecoveryProblem = "Make some room nearby, then use Bring back models again.";
                return false;
            }
            model.transform.position += position - model.Centroid();
            var tip = model.GetComponent<Tooltip>();
            if (tip == null) tip = Tooltip.Add(model.gameObject, () => null);
            tip.Flash("Brought back within reach.");
            return true;
        }
    }
}
