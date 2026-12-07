using System;
using System.Collections.Generic;
using DrMole.Application;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;

namespace DrMole.Presentation
{
    public enum ToolId { Guide, PeriodicTable, Cradle, MatterMaker, ThermalChamber, WhyLens, ComparisonStand, DiscoveryCabinet, RecoveryTray, ReactionStation }

    // A lab tool that can be taken out, picked up by its body and set down anywhere. Released over a
    // confirmed workbench it rests on the surface and rides along with the bench; elsewhere it floats.
    // Tools stay upright and turn to face the user when let go.
    //
    // Pick-up: an invisible volume around the tool's housing is grabbable from close by (pinch or grip
    // anywhere on the tool). The tool's own controls win: within ControlClearance of a tile, button, dial or
    // molecule the hand works that control instead. A soft footprint shows when a hand can pick the tool up.
    // The volume is on its own physics layer, which far rays ignore, so pointing still reaches the controls.
    //
    // Moving from afar: an invisible handle slab hangs just under each tool's base. Rays reach it (it holds no
    // controls), the footprint lights while it is targeted, and grabbing it carries the tool at ray distance.
    // A released tool is nudged clear of any tool it would overlap.
    public sealed class ToolBody : MonoBehaviour
    {
        const float SettleSpeed = 1.2f;
        // Physics layer of the pick-up volumes ("ToolGrab" in the tag manager).
        public const int GrabLayer = 8;
        const float GrabPadding = 0.012f;
        const float ControlClearance = 0.03f;

        Toolkit _kit;
        LabContext _ctx;
        XRGrabInteractable _grab;
        ToolBody _owner;
        bool _releasePending;
        bool _releaseCanceled;
        IXRSelectInteractor _releaseOwner;
        double _selectTime;
        int _selectSpaceRevision;
        float _baseLocalY;
        Vector3? _settleTarget;
        readonly List<GameObject> _companions = new List<GameObject>();

        public ToolId Id { get; private set; }
        public string Title { get; private set; }
        public string Blurb { get; private set; }
        // Where the guide puts the tool, relative to the workspace frame (the old bench layout).
        public Vector3 DefaultSlot { get; private set; }
        public bool Snaps { get; private set; }
        // Half the tool's horizontal footprint, for keeping spawned tools apart.
        public float Radius { get; private set; }
        public bool IsOut => _owner != null ? _owner.IsOut : gameObject.activeSelf;
        public ToolBody Owner => _owner != null ? _owner : this;
        public bool IsHeld => _owner != null ? _owner.IsHeld : _grab != null && _grab.isSelected;
        public XRGrabInteractable Grab => _grab;
        // Where the hand holds the tool: the pinch point of the current grab (the volume's top while idle).
        public Transform GripPoint { get; private set; }
        public BoxCollider GrabVolume { get; private set; }
        public BoxCollider MoveHandle { get; private set; }
        public const float HandleHeight = 0.04f;
        GameObject _footprint;
        internal bool ReleasePending => _releasePending;

        // Called before the tool is put away (e.g. the Why Lens returns to its dock).
        public event Action Stowing;

        public static ToolBody Attach(LabContext ctx, Toolkit kit, GameObject root, ToolId id, string title, string blurb,
            Vector3 defaultSlot, bool snaps = true)
        {
            // Measured while built at the origin, before the pick-up volume is added.
            var bounds = new Bounds(root.transform.position, Vector3.zero);
            foreach (var r in root.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);

            // Inactive while adding the grab so it registers only the grip collider, never the tool's own parts.
            root.SetActive(false);
            var tool = root.AddComponent<ToolBody>();
            tool._kit = kit;
            tool._ctx = ctx;
            tool.Id = id;
            tool.Title = title;
            tool.Blurb = blurb;
            tool.DefaultSlot = defaultSlot;
            tool.Snaps = snaps;
            tool.Radius = Mathf.Max(bounds.extents.x, bounds.extents.z, 0.05f);
            tool._baseLocalY = SupportHeight(root.transform, id);

            var housing = HousingBounds(root.transform, id, bounds);
            var volume = new GameObject("Grab Volume") { layer = GrabLayer };
            volume.transform.SetParent(root.transform, false);
            tool.GrabVolume = volume.AddComponent<BoxCollider>();
            tool.GrabVolume.center = housing.center;
            tool.GrabVolume.size = housing.size + Vector3.one * (2f * GrabPadding);
            tool.GripPoint = Shapes.Empty("Grab Point", root.transform,
                housing.center + Vector3.up * housing.extents.y).transform;
            tool._footprint = Shapes.Primitive(PrimitiveType.Cube, "Grab Footprint", root.transform,
                new Vector3(housing.center.x, housing.min.y + 0.001f, housing.center.z),
                new Vector3(housing.size.x + 0.02f, 0.002f, housing.size.z + 0.02f), ctx.Theme.hover);
            tool._footprint.SetActive(false);
            var handle = new GameObject("Move Handle");
            handle.transform.SetParent(root.transform, false);
            tool.MoveHandle = handle.AddComponent<BoxCollider>();
            tool.MoveHandle.center = new Vector3(housing.center.x, housing.min.y - HandleHeight / 2f + 0.006f, housing.center.z);
            tool.MoveHandle.size = new Vector3(housing.size.x + 0.03f, HandleHeight, Mathf.Max(housing.size.z + 0.03f, 0.06f));
            var body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            tool._grab = root.AddComponent<XRGrabInteractable>();
            tool._grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            tool._grab.throwOnDetach = false;
            tool._grab.trackRotation = false;
            tool._grab.useDynamicAttach = true;
            // The nearest point of the volume, so a hand anywhere on the tool is at distance zero.
            tool._grab.distanceCalculationMode = XRBaseInteractable.DistanceCalculationMode.ColliderVolume;
            tool._grab.colliders.Add(tool.GrabVolume);
            tool._grab.colliders.Add(tool.MoveHandle);
            // A ray grab carries the tool where it is pointed instead of pulling it into the hand.
            tool._grab.farAttachMode = InteractableFarAttachMode.Far;
            tool._grab.hoverFilters.Add(ControlsFirst.Instance);
            tool._grab.selectFilters.Add(ControlsFirst.Instance);
            tool._grab.hoverEntered.AddListener(_ => tool.ShowFootprint());
            tool._grab.hoverExited.AddListener(_ => tool.ShowFootprint());
            tool._grab.selectEntered.AddListener(args => tool.OnGrabbed(args.interactorObject));
            tool._grab.selectExited.AddListener(args =>
            {
                tool._releaseCanceled = args.isCanceled;
                tool._releaseOwner = args.interactorObject;
                tool._releasePending = true;
                tool.ShowFootprint();
            });
            root.SetActive(true);
            kit.Register(tool);
            return tool;
        }

        // Root-local box around the whole tool: its authored housing and the live tiles, labels and controls
        // drawn on it (the rendered bounds, measured while the tool is built at the origin).
        static Bounds HousingBounds(Transform root, ToolId id, Bounds rendered)
        {
            string key = id == ToolId.WhyLens ? "LensDock" : id.ToString();
            var art = root.Find("Chemistry Art - " + key);
            var size = root.InverseTransformVector(rendered.size);
            var local = new Bounds(root.InverseTransformPoint(rendered.center), new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)));
            bool found = rendered.size.sqrMagnitude > 0f;
            if (art != null)
                foreach (var filter in art.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.sharedMesh == null) continue;
                    var mesh = filter.sharedMesh.bounds;
                    var toRoot = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                    for (int corner = 0; corner < 8; corner++)
                    {
                        var sign = new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1);
                        var point = toRoot.MultiplyPoint3x4(mesh.center + Vector3.Scale(mesh.extents, sign));
                        if (found) local.Encapsulate(point);
                        else { local = new Bounds(point, Vector3.zero); found = true; }
                    }
                }
            return local;
        }

        // Pick-up yields to the tool's own controls (and to molecules) under the hand, and never interrupts a
        // grab already in progress.
        sealed class ControlsFirst : IXRHoverFilter, IXRSelectFilter
        {
            public static readonly ControlsFirst Instance = new ControlsFirst();
            static readonly Collider[] Hits = new Collider[32];
            public bool canProcess => true;
            public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable) => Allows(interactor, interactable);
            public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) => Allows(interactor, interactable);

            static bool Allows(IXRInteractor interactor, IXRInteractable interactable)
            {
                if (interactable is XRGrabInteractable grab && interactor is IXRSelectInteractor selector
                    && grab.interactorsSelecting.Contains(selector)) return true;
                var manager = (interactable as XRBaseInteractable)?.interactionManager;
                var attach = interactor.GetAttachTransform(interactable);
                if (manager == null || attach == null) return true;
                int count = Physics.OverlapSphereNonAlloc(attach.position, ControlClearance, Hits, ~(1 << GrabLayer),
                    QueryTriggerInteraction.Collide);
                for (int i = 0; i < count; i++)
                {
                    if (!manager.TryGetInteractableForCollider(Hits[i], out var other) || ReferenceEquals(other, interactable)) continue;
                    // Another tool's pick-up (e.g. its move handle) is not a control, and asking whether it could be
                    // selected would run this same filter on it again.
                    if (other is Component part && part.GetComponent<ToolBody>() != null) continue;
                    // Only a control this hand could actually use; poke-only boards do not block a pinch.
                    if (interactor is IXRSelectInteractor hand && other is IXRSelectInteractable control
                        && manager.IsSelectPossible(hand, control)) return false;
                }
                return true;
            }
        }

        // Far rays skip the pick-up volumes, so pointing reaches the tiles and buttons inside them, and the
        // near-pinch prefers the volume a hand is in. Called once the XR rig exists.
        public static void ConfigureInteractors()
        {
            int volumes = 1 << GrabLayer;
            foreach (var nearFar in FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                nearFar.nearCasterSortingStrategy = NearFarInteractor.NearCasterSortingStrategy.InteractableBased;
                if (nearFar.farInteractionCaster is CurveInteractionCaster far) far.raycastMask &= ~volumes;
            }
            foreach (var ray in FindObjectsByType<XRRayInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                ray.raycastMask &= ~volumes;
            foreach (var poke in FindObjectsByType<XRPokeInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                poke.physicsLayerMask &= ~volumes;
        }

        void ShowFootprint() => _footprint.SetActive(_grab.isHovered && !_grab.isSelected);

        // The authored housing owns the contact height. Ignore text, molecule fields, controls,
        // and other descendants whose bounds must never change where the whole tool rests.
        static float SupportHeight(Transform root, ToolId id)
        {
            string key = id == ToolId.WhyLens ? "LensDock" : id.ToString();
            var art = root.Find("Chemistry Art - " + key);
            if (art == null) return 0f;
            float lowest = 0f;
            foreach (var filter in art.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) continue;
                var bounds = filter.sharedMesh.bounds;
                var toRoot = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                for (int corner = 0; corner < 8; corner++)
                {
                    var sign = new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1);
                    var point = toRoot.MultiplyPoint3x4(bounds.center + Vector3.Scale(bounds.extents, sign));
                    lowest = Mathf.Min(lowest, point.y);
                }
            }
            return lowest;
        }

        // Objects that live outside the tool's hierarchy but appear and disappear with it.
        public void AddCompanion(GameObject companion) => _companions.Add(companion);

        internal bool OwnsGrab(XRGrabInteractable grab) => grab != null
            && (grab == _grab || _companions.Contains(grab.gameObject));

        internal bool HasOtherSelection(XRGrabInteractable grab)
        {
            if (_grab != grab && _grab.isSelected) return true;
            foreach (var companion in _companions)
            {
                var other = companion != null ? companion.GetComponent<XRGrabInteractable>() : null;
                if (other != null && other != grab && other.isSelected) return true;
            }
            return false;
        }

        // A combined instrument keeps the original part identity for old saves and callers.
        internal void JoinInstrument(ToolBody owner)
        {
            _owner = owner;
            _grab.enabled = false;
            GrabVolume.enabled = false;
            MoveHandle.enabled = false;
            _footprint.SetActive(false);
            enabled = false;
            gameObject.SetActive(true);
        }

        public void Show(Vector3 position, Quaternion rotation)
        {
            _settleTarget = null;
            transform.SetParent(_kit.FloatParent, true);
            transform.SetPositionAndRotation(position, rotation);
            SetVisible(true);
        }

        public void Stow()
        {
            if (!IsOut) return;
            _ctx.Trash?.Cancel(this);
            Stowing?.Invoke();
            _settleTarget = null;
            transform.SetParent(_kit.FloatParent, true);
            SetVisible(false);
        }

        public void SetVisible(bool visible)
        {
            gameObject.SetActive(visible);
            foreach (var c in _companions) c.SetActive(visible);
        }

        void OnGrabbed(IXRSelectInteractor owner)
        {
            var hand = owner.GetAttachTransform(_grab);
            if (hand != null) GripPoint.position = hand.position;
            ShowFootprint();
            _settleTarget = null;
            _releasePending = false;
            _releaseCanceled = false;
            _releaseOwner = null;
            _selectTime = _ctx.Tracking.Now;
            _selectSpaceRevision = _ctx.Gate.SpaceRevision;
            _ctx.Trash?.BeginTool(this, owner);
            LabAudio.Play(SoundCue.Pickup, transform.position);
        }

        void Update()
        {
            // Deferred: XRI restores the original parent on release, after selectExited.
            if (_releasePending && !_grab.isSelected)
            {
                _releasePending = false;
                bool canceled = _releaseCanceled || _ctx.Tracking.LostSince(_selectTime)
                    || _selectSpaceRevision != _ctx.Gate.SpaceRevision;
                if (_ctx.Trash?.ReleaseTool(this, _releaseOwner, canceled) == true) return;
                _releaseOwner = null;
                if (canceled) { Float(); return; }
                transform.rotation = _kit.FacingUser(transform.position);
                _kit.Separate(this);
                _kit.Rest(this);
                LabAudio.Play(SoundCue.PutDown, transform.position);
            }
            if (_settleTarget == null || _grab.isSelected) return;
            transform.position = Vector3.MoveTowards(transform.position, _settleTarget.Value, SettleSpeed * Time.deltaTime);
            if ((transform.position - _settleTarget.Value).sqrMagnitude < 1e-8f) _settleTarget = null;
        }

        // World contact point, including housings whose authored bottom sits below the root origin.
        public Vector3 BasePoint => transform.TransformPoint(Vector3.up * _baseLocalY);

        public void SettleTo(Vector3 worldPosition, Transform surface)
        {
            transform.SetParent(surface, true);
            _settleTarget = worldPosition;
        }

        public void Float() => transform.SetParent(_kit.FloatParent, true);

        void OnEnable()
        {
            _releasePending = false;
            _releaseOwner = null;
        }

        void OnDisable()
        {
            _ctx?.Trash?.Cancel(this);
            _releasePending = false;
            _releaseOwner = null;
            _settleTarget = null;
        }
    }

    // Owns one tool per ToolId and decides where tools appear and whether they rest on the workbench.
    public sealed class Toolkit
    {
        const float SpawnDistance = 0.45f;
        const float SpawnDrop = 0.3f;
        // F15 seated and short-reach use: tools appear higher relative to the head and closer.
        const float SeatedDrop = 0.2f;
        public const float ShortReachScale = 0.75f;

        readonly LabContext _ctx;
        readonly Dictionary<ToolId, ToolBody> _tools = new Dictionary<ToolId, ToolBody>();
        readonly List<ToolBody> _order = new List<ToolBody>();
        readonly HashSet<ToolId> _pausedOut = new HashSet<ToolId>();
        bool _paused;

        public Transform FloatParent => _ctx.LabRoot;
        public Transform Frame { get; }
        public BenchController Bench { get; set; }
        // Left-handed layout: default slots mirror across the frame's center line.
        public bool Mirrored { get; set; }
        public bool Seated { get; set; }
        public bool ShortReach { get; set; }
        public IReadOnlyList<ToolBody> All => _order;
        public static readonly IReadOnlyList<ToolId> InstrumentIds = Array.AsReadOnly(new[]
        {
            ToolId.PeriodicTable, ToolId.Cradle, ToolId.WhyLens,
            ToolId.ThermalChamber, ToolId.ComparisonStand, ToolId.ReactionStation,
        });

        // The instruments this lab actually has (the cradle and sample chamber are optional).
        public IReadOnlyList<ToolId> Instruments
        {
            get
            {
                var present = new List<ToolId>();
                foreach (var id in InstrumentIds) if (Get(id) != null) present.Add(id);
                return present;
            }
        }

        public event Action Changed;

        public Toolkit(LabContext ctx, Transform frame)
        {
            _ctx = ctx;
            Frame = frame;
        }

        public void Register(ToolBody tool)
        {
            _tools[tool.Id] = tool;
            _order.Add(tool);
        }

        public ToolBody Get(ToolId id) => _tools.TryGetValue(id, out var tool) ? tool : null;

        public void Combine(ToolId partId, ToolId ownerId)
        {
            var part = Get(partId);
            part.JoinInstrument(Get(ownerId));
            _order.Remove(part);
        }

        internal ToolId OwnerId(ToolId id) => Get(id)?.Owner.Id ?? id;

        // The guide presents recovery notices even when the other tabletop tools are suspended.
        bool Suspended(ToolId id) => _paused && id != ToolId.Guide;

        public bool IsOut(ToolId id)
        {
            id = OwnerId(id);
            return Suspended(id) ? _pausedOut.Contains(id) : Get(id)?.IsOut == true;
        }

        // Toolkit "Take out" / "Bring here": in front of the user, clear of other tools.
        public void TakeOut(ToolId id)
        {
            id = OwnerId(id);
            var tool = Get(id);
            if (tool == null || _paused) return;
            var position = SpawnPoint(tool);
            tool.Show(position, FacingUser(position));
            Rest(tool);
            Changed?.Invoke();
        }

        // Guide and restores: shows a stored tool at its default slot; a tool already out stays where it is.
        public void Ensure(ToolId id)
        {
            id = OwnerId(id);
            var tool = Get(id);
            if (tool == null || IsOut(id)) return;
            if (Suspended(id))
            {
                _pausedOut.Add(id);
                return;
            }
            ShowAtDefaultSlot(tool);
            Changed?.Invoke();
        }

        // Load Lab: shows a tool where it was saved, relative to the frame; it rests on the bench if over it.
        public void Place(ToolId id, Vector3 framePosition, float frameYaw)
        {
            id = OwnerId(id);
            var tool = Get(id);
            if (tool == null) return;
            var rotation = Frame.rotation * Quaternion.Euler(0, frameYaw, 0);
            if (Suspended(id))
            {
                _pausedOut.Add(id);
                tool.transform.SetPositionAndRotation(Frame.TransformPoint(framePosition), rotation);
                return;
            }
            tool.Show(Frame.TransformPoint(framePosition), rotation);
            Rest(tool);
            Changed?.Invoke();
        }

        // F17 Toolkit "Tidy up": every tool that is out goes back to its default slot around the workspace.
        public void ResetLayout()
        {
            if (_paused) return;
            foreach (var tool in _order)
            {
                if (!tool.IsOut) continue;
                ShowAtDefaultSlot(tool);
            }
            Changed?.Invoke();
        }

        void ShowAtDefaultSlot(ToolBody tool)
        {
            var slot = tool.DefaultSlot;
            if (Mirrored) slot.x = -slot.x;
            var position = Frame.TransformPoint(slot);
            // Angle the wide table inward on either side of the cradle.
            var rotation = tool.Id == ToolId.PeriodicTable ? FacingUser(position) : Frame.rotation;
            tool.Show(position, rotation);
            Rest(tool);
        }

        // Start screen: every tool goes back in the toolkit.
        public void StowAll()
        {
            _pausedOut.Clear();
            foreach (var tool in _order) tool.Stow();
            Changed?.Invoke();
        }

        public void PutAway(ToolId id)
        {
            id = OwnerId(id);
            var tool = Get(id);
            if (tool == null) return;
            if (Suspended(id)) _pausedOut.Remove(id);
            else tool.Stow();
            Changed?.Invoke();
        }

        // Missing passthrough hides every tool except the guide, which explains the pause.
        public void SetPaused(bool paused)
        {
            if (paused == _paused) return;
            _paused = paused;
            foreach (var tool in _order)
            {
                if (tool.Id == ToolId.Guide) continue;
                if (paused)
                {
                    if (tool.IsOut) _pausedOut.Add(tool.Id);
                    tool.SetVisible(false);
                }
                else if (_pausedOut.Contains(tool.Id)) tool.SetVisible(true);
            }
            if (!paused) _pausedOut.Clear();
            Changed?.Invoke();
        }

        // Rests the tool on the workbench when it is over it; otherwise it floats where it is.
        public void Rest(ToolBody tool)
        {
            if (tool.Snaps && Bench != null && Bench.TryRest(tool.BasePoint, out var y))
            {
                var p = tool.transform.position + Vector3.up * (y - tool.BasePoint.y);
                tool.SettleTo(p, Bench.transform);
                return;
            }
            tool.Float();
        }

        // Nudges a just-released tool sideways until its pick-up volume clears every other tool that is out.
        public void Separate(ToolBody tool)
        {
            const float gap = 0.015f;
            Physics.SyncTransforms();
            for (int pass = 0; pass < 6; pass++)
            {
                bool moved = false;
                var mine = tool.GrabVolume.bounds;
                foreach (var other in _order)
                {
                    if (other == tool || other.Owner == tool || !other.IsOut || !other.GrabVolume.enabled) continue;
                    var theirs = other.GrabVolume.bounds;
                    if (!mine.Intersects(theirs)) continue;
                    float pushX = Mathf.Min(mine.max.x - theirs.min.x, theirs.max.x - mine.min.x);
                    float pushZ = Mathf.Min(mine.max.z - theirs.min.z, theirs.max.z - mine.min.z);
                    var away = mine.center - theirs.center;
                    Vector3 delta = pushX <= pushZ
                        ? new Vector3((away.x >= 0f ? 1f : -1f) * (pushX + gap), 0f, 0f)
                        : new Vector3(0f, 0f, (away.z >= 0f ? 1f : -1f) * (pushZ + gap));
                    tool.transform.position += delta;
                    Physics.SyncTransforms();
                    mine = tool.GrabVolume.bounds;
                    moved = true;
                }
                if (!moved) return;
            }
        }

        // The bench is going away: tools resting on it stay where they are, floating.
        public void LiftOffBench()
        {
            if (Bench == null) return;
            foreach (var tool in _order)
                if (tool.transform.parent == Bench.transform) tool.Float();
        }

        // Recenter: moves the frame and floating tools together so the lab stays where the user expects.
        public void Shift(Vector3 delta)
        {
            Frame.position += delta;
            foreach (var tool in _order)
                if (tool.transform.parent == FloatParent) tool.transform.position += delta;
        }

        // F17 room anchor: the frame and every floating tool move rigidly to a new frame pose (models ride on the frame).
        public void Move(Vector3 position, Quaternion rotation)
        {
            var from = Frame;
            var delta = rotation * Quaternion.Inverse(from.rotation);
            foreach (var tool in _order)
                if (tool.transform.parent == FloatParent)
                    tool.transform.SetPositionAndRotation(position + delta * (tool.transform.position - from.position), delta * tool.transform.rotation);
            from.SetPositionAndRotation(position, rotation);
        }

        public Quaternion FacingUser(Vector3 position)
        {
            var head = Head;
            var away = head != null ? Vector3.ProjectOnPlane(position - head.position, Vector3.up) : Vector3.zero;
            if (away.sqrMagnitude < 1e-4f && head != null) away = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            return away.sqrMagnitude < 1e-4f ? Frame.rotation : Quaternion.LookRotation(away.normalized, Vector3.up);
        }

        // In front of the user at working height; slides sideways until it clears tools already out.
        public Vector3 SpawnPoint(ToolBody tool = null)
        {
            var head = Head;
            if (head == null) return Frame.position;
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f) forward = Frame.forward;
            forward.Normalize();
            var right = Vector3.Cross(Vector3.up, forward);
            var center = head.position + forward * (SpawnDistance * (ShortReach ? ShortReachScale : 1f))
                         + Vector3.down * (Seated ? SeatedDrop : SpawnDrop);
            float radius = tool != null ? tool.Radius : 0.05f;
            for (int i = 0; i < 9; i++)
            {
                float step = (i + 1) / 2 * (i % 2 == 1 ? 1f : -1f) * 0.12f;
                var candidate = center + right * step;
                if (Clear(candidate, radius, tool)) return candidate;
            }
            return center;
        }

        bool Clear(Vector3 point, float radius, ToolBody self)
        {
            foreach (var other in _order)
            {
                if (other == self || !other.IsOut || other.Id == ToolId.Guide) continue;
                var d = other.transform.position - point;
                d.y = 0f;
                if (d.magnitude < radius + other.Radius) return false;
            }
            return true;
        }

        static Transform Head => Camera.main != null ? Camera.main.transform : null;
    }

    // F03/F09 toolkit: a card for each tool with Take out / Bring here and Put away. Opened from the hand
    // menu in front of the user; carry it by its title bar.
    public sealed class ToolkitPanel : MonoBehaviour
    {
        const int Columns = 3;
        public const float PanelScale = .8f;
        const float OpenDistance = .55f;
        const float ColumnStep = .18f;
        const float RowStep = .14f;
        const float Width = .61f;
        static readonly Vector2 SlotSize = new Vector2(.082f, .078f);

        Toolkit _kit;
        float _height;
        readonly List<Card> _cards = new List<Card>();
        Card _selected;
        PokeButton _take, _away;
        TextMeshPro _selectedLabel, _description;
        XRGrabInteractable _grab;
        Mesh _boardMesh;
        bool _releasePending;
        bool _focused = true;
        bool _paused;
        bool CanInteract => isActiveAndEnabled && _focused && !_paused;

        sealed class Card
        {
            public ToolBody Tool;
            public XRSimpleInteractable Target;
            public GameObject Highlight, SelectedMark, OutMark;
        }

        public static ToolkitPanel Create(LabContext ctx, Toolkit kit)
        {
            var go = Shapes.Empty("Toolkit Panel", ctx.LabRoot);
            go.SetActive(false);
            var panel = go.AddComponent<ToolkitPanel>();
            panel._kit = kit;

            var instruments = kit.Instruments;
            int rows = Mathf.CeilToInt(instruments.Count / (float)Columns);
            float height = rows * RowStep + .066f;
            panel._height = height;
            var board = Shapes.Primitive(PrimitiveType.Cube, "Board", go.transform, new Vector3(0, -height / 2f + .015f, .008f),
                new Vector3(Width, height, .01f), VillageUI.Paper(ctx.Theme));
            panel._boardMesh = InventorySurface();
            board.GetComponent<MeshFilter>().sharedMesh = panel._boardMesh;
            NoShadows(board);

            // Only the header is grabbable: the paper and miniature meshes never intercept a poke.
            var bar = VillageUI.Primitive(PrimitiveType.Cube, "Title Bar", go.transform, new Vector3(-.098f, .048f, .006f),
                new Vector3(.35f, .038f, .012f), VillageUI.Paper(ctx.Theme), keepCollider: true);
            var title = VillageUI.Label("Title", go.transform, new Vector3(-.098f, .048f, -.001f),
                "<b>Toolbox</b>  <size=70%>grab to move</size>", .1f, .32f);
            Shapes.Fit(title, new Vector2(.32f, .035f));
            var close = VillageUI.Button("Toolkit Close", go.transform, new Vector3(.239f, .048f, -.006f),
                new Vector2(.07f, .034f), "Close", ctx.Theme);
            close.Pressed += panel.Close;
            var tidy = VillageUI.Button("Toolkit Tidy", go.transform, new Vector3(.145f, .048f, -.006f),
                new Vector2(.09f, .034f), "Tidy up", ctx.Theme);
            tidy.Pressed += () => { if (panel.CanInteract) kit.ResetLayout(); };

            for (int i = 0; i < instruments.Count; i++)
            {
                int col = i % Columns, row = i / Columns;
                var center = new Vector3((col - (Columns - 1) * .5f) * ColumnStep, -.066f - row * RowStep, 0);
                panel._cards.Add(panel.BuildCard(ctx, go.transform, center, kit.Get(instruments[i])));
            }

            float trayY = -height - .032f;
            VillageUI.Primitive(PrimitiveType.Cube, "Action Tray", go.transform, new Vector3(0, trayY, .005f),
                new Vector3(.53f, .14f, .01f), VillageUI.Paper(ctx.Theme));
            panel._selectedLabel = VillageUI.Label("Selected Tool", go.transform, new Vector3(0, trayY + .046f, -.002f), "", .10f, .49f);
            Shapes.Fit(panel._selectedLabel, new Vector2(.49f, .031f));
            panel._description = VillageUI.Label("Selected Action", go.transform, new Vector3(0, trayY + .012f, -.002f), "", .09f, .49f);
            Shapes.Fit(panel._description, new Vector2(.49f, .039f));
            panel._take = VillageUI.Button("Toolkit Take", go.transform, new Vector3(-.066f, trayY - .043f, -.006f),
                new Vector2(.118f, .034f), "Take out", ctx.Theme);
            panel._take.Pressed += () =>
            {
                if (!panel.CanInteract || panel._selected == null) return;
                var id = panel._selected.Tool.Id;
                kit.TakeOut(id);
                if (id == ToolId.PeriodicTable && kit.IsOut(id) && ctx.Guide?.Step == GuideStep.OpenTable)
                {
                    panel.Close();
                    ctx.Guide.NotifyTableTaken();
                }
            };
            panel._away = VillageUI.Button("Toolkit Away", go.transform, new Vector3(.066f, trayY - .043f, -.006f),
                new Vector2(.118f, .034f), "Put away", ctx.Theme);
            panel._away.Pressed += () => { if (panel.CanInteract && panel._selected != null) kit.PutAway(panel._selected.Tool.Id); };
            if (panel._cards.Count > 0) panel._selected = panel._cards[0];

            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            panel._grab = go.AddComponent<XRGrabInteractable>();
            panel._grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            panel._grab.throwOnDetach = false;
            panel._grab.trackRotation = false;
            panel._grab.useDynamicAttach = true;
            panel._grab.colliders.Add(bar.GetComponent<Collider>());
            panel._grab.selectExited.AddListener(_ => panel._releasePending = true);
            kit.Changed += panel.Refresh;
            return panel;
        }

        Card BuildCard(LabContext ctx, Transform parent, Vector3 center, ToolBody tool)
        {
            var root = Shapes.Empty("Card " + tool.Id, parent, center).transform;
            var teal = ctx.Theme.Tint(ctx.Theme.enamel, "Toolbox teal", new Color(.035f, .59f, .52f));
            var highlight = Disc("Highlight", root, new Vector3(0, 0, -.007f), .080f, teal);
            var marker = Disc("Out Mark", root, new Vector3(.034f, -.033f, -.012f), .009f, VillageUI.Leaf(ctx.Theme));
            var selected = VillageUI.Primitive(PrimitiveType.Cube, "Selected Mark", root, new Vector3(0, -.040f, -.013f),
                new Vector3(.008f, .008f, .002f), VillageUI.Paper(ctx.Theme));
            selected.transform.localRotation = Quaternion.Euler(0, 0, 45);
            var label = VillageUI.Label("Instrument Name", root, new Vector3(0, -.061f, -.015f),
                tool.Title, .10f, .17f);
            Shapes.Fit(label, new Vector2(.17f, .04f));
            float iconDepth = BuildIcon(root, new Vector3(0, 0, -.012f), tool);
            // The poke attach plane touches the front of each miniature, including shallow tools.
            var select = PokeButton.CreateIcon("Select " + tool.Id, root, new Vector3(0, 0, -.012f - iconDepth), SlotSize, ctx.Theme);
            var card = new Card { Tool = tool, Target = select.GetComponent<XRSimpleInteractable>(),
                Highlight = highlight, SelectedMark = selected, OutMark = marker };
            select.Pressed += () => { if (CanInteract) { _selected = card; Refresh(); } };
            Tooltip.Add(select.gameObject, () => "<b>" + tool.Title + "</b>\n" + tool.Blurb +
                (_kit.IsOut(tool.Id) ? "\n<size=85%>In your lab · select to bring here or put away</size>"
                    : "\n<size=85%>In toolbox · select to take out</size>"))
                .HoverOnly().Dwell(Tooltip.HoverDwell);
            highlight.SetActive(false);
            selected.SetActive(false);
            return card;
        }

        static GameObject Disc(string name, Transform parent, Vector3 position, float diameter, Material material)
        {
            var disc = Shapes.Primitive(PrimitiveType.Cylinder, name, parent, position,
                new Vector3(diameter, .001f, diameter), material);
            disc.transform.localRotation = Quaternion.Euler(90, 0, 0);
            NoShadows(disc);
            return disc;
        }

        static void NoShadows(GameObject go)
        {
            var renderer = go.GetComponent<Renderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // A softly asymmetric paper silhouette with an inset lower edge. Authored in unit
        // coordinates; a planar face prevents distracting radial lighting wedges behind icons.
        static Mesh InventorySurface()
        {
            const int count = 80;
            var vertices = new Vector3[count * 4 + 2];
            var triangles = new List<int>(count * 24);
            for (int ring = 0; ring < 4; ring++)
            for (int i = 0; i < count; i++)
            {
                float angle = i * Mathf.PI * 2f / count;
                float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                float x = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), .78f) * .5f;
                float y = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), .82f) * .5f;
                y += s < 0 ? .115f * Mathf.Exp(-x * x / .032f) * Mathf.Pow(-s, 3) : 0;
                y += .012f * Mathf.Sin(angle * 3);
                float inset = ring == 0 || ring == 3 ? .985f : 1f;
                float z = ring == 0 ? -.5f : ring == 1 ? -.22f : ring == 2 ? .22f : .5f;
                vertices[ring * count + i] = new Vector3(x * inset, y * inset, z);
            }
            int front = count * 4, back = front + 1;
            vertices[front] = new Vector3(0, 0, -.5f);
            vertices[back] = new Vector3(0, 0, .5f);
            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                triangles.Add(front); triangles.Add(next); triangles.Add(i);
                triangles.Add(back); triangles.Add(count * 3 + i); triangles.Add(count * 3 + next);
                for (int ring = 0; ring < 3; ring++)
                {
                    int a = ring * count + i, b = ring * count + next, c = (ring + 1) * count + i, d = (ring + 1) * count + next;
                    triangles.Add(a); triangles.Add(b); triangles.Add(c);
                    triangles.Add(b); triangles.Add(d); triangles.Add(c);
                }
            }
            var mesh = new Mesh { name = "Toolbox organic paper" };
            mesh.vertices = vertices;
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            var normals = mesh.normals;
            for (int i = 0; i < count; i++) { normals[i] = Vector3.back; normals[count * 3 + i] = Vector3.forward; }
            normals[front] = Vector3.back; normals[back] = Vector3.forward;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        // Dedicated cartoon inventory symbols stay readable at hand-menu scale. They are
        // cosmetic assets, never another station, sample or scientific simulation. The
        // guide retains his original authored miniature.
        static float BuildIcon(Transform card, Vector3 at, ToolBody tool)
        {
            var icon = Shapes.Empty("Icon", card, at).transform;
            var model = Shapes.Empty("Model", icon).transform;
            if (tool.Id == ToolId.Guide)
            {
                model.localRotation = Quaternion.Euler(-20f, -25f, 0);
                var character = DrMoleCharacterAssets.Load().CreateIcon(model);
                character.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            }
            else ToolboxIconAssets.Create(tool.Id, model);

            // Fit in icon-local space, including the guide's preserved rotation. Mesh
            // bounds remain valid before the panel's first active rendering frame.
            var bounds = new Bounds();
            bool hasBounds = false;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) continue;
                var meshBounds = filter.sharedMesh.bounds;
                var toIcon = icon.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                for (int corner = 0; corner < 8; corner++)
                {
                    var sign = new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1);
                    var point = toIcon.MultiplyPoint3x4(meshBounds.center + Vector3.Scale(meshBounds.extents, sign));
                    if (!hasBounds) { bounds = new Bounds(point, Vector3.zero); hasBounds = true; }
                    else bounds.Encapsulate(point);
                }
            }
            if (!hasBounds) return 0f;
            float scale = Mathf.Min(.073f / Mathf.Max(bounds.size.x, .001f),
                .066f / Mathf.Max(bounds.size.y, .001f), .075f / Mathf.Max(bounds.size.z, .001f));
            model.localScale = Vector3.one * scale;
            // Keep even the back of the miniature in front of the card, rather than half buried in it.
            model.localPosition = new Vector3(-bounds.center.x, -bounds.center.y, -bounds.max.z) * scale;
            return bounds.size.z * scale;
        }

        public bool IsOpen => gameObject.activeSelf;

        // Follow the actual selection so the tutorial points at Take out only after the card is selected.
        internal Transform ControlForTaking(ToolId id)
        {
            if (!IsOpen) return null;
            id = _kit.OwnerId(id);
            if (_selected?.Tool.Id == id) return _take.transform;
            foreach (var card in _cards)
                if (card.Tool.Id == id) return card.Target.transform;
            return null;
        }

        // Opens in front of the user, centered a little below eye level and above the working height.
        public void Open()
        {
            var cam = Camera.main;
            if (cam != null)
            {
                var forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
                if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
                forward.Normalize();
                // Smaller and a little further out than arm's length, so it does not fill the view; rays reach it.
                transform.localScale = Vector3.one * PanelScale;
                var position = cam.transform.position + forward * (OpenDistance * (_kit.ShortReach ? Toolkit.ShortReachScale : 1f))
                               + Vector3.up * (_height * PanelScale / 2f - .1f);
                transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, Vector3.up));
            }
            gameObject.SetActive(true);
            Refresh();
        }

        public void Close() => gameObject.SetActive(false);

        void Refresh()
        {
            if (!IsOpen) return;
            foreach (var card in _cards) card.OutMark.SetActive(_kit.IsOut(card.Tool.Id));
            if (_selected == null) return;
            bool isOut = _kit.IsOut(_selected.Tool.Id);
            _selectedLabel.text = "<b>" + _selected.Tool.Title + "</b>  <size=80%>" + (isOut ? "In your lab" : "In toolbox") + "</size>";
            _description.text = _selected.Tool.Blurb;
            _take.Text = isOut ? "Bring here" : "Take out";
            _take.transform.localPosition = new Vector3(isOut ? -.066f : 0, _take.transform.localPosition.y, _take.transform.localPosition.z);
            _away.gameObject.SetActive(isOut);
            RefreshHighlights();
        }

        void RefreshHighlights()
        {
            foreach (var card in _cards)
            {
                bool selected = card == _selected;
                card.Highlight.SetActive(selected || (_focused && !_paused && card.Target.isHovered));
                card.SelectedMark.SetActive(selected);
            }
        }

        void Update()
        {
            RefreshHighlights();
            if (!_releasePending || _grab.isSelected) return;
            _releasePending = false;
            transform.rotation = _kit.FacingUser(transform.position);
        }

        void OnApplicationFocus(bool focused) { _focused = focused; RefreshHighlights(); }
        void OnApplicationPause(bool paused) { _paused = paused; RefreshHighlights(); }
        void OnDisable() { _releasePending = false; }

        void OnDestroy()
        {
            if (_kit != null) _kit.Changed -= Refresh;
            if (_boardMesh != null) Destroy(_boardMesh);
        }
    }
}
