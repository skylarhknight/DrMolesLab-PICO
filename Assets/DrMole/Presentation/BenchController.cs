using System;
using DrMole.Domain;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace DrMole.Presentation
{
    public enum BenchMode { Scanning, OnTable, Digital }

    // F01: the bench sits on a detected real table when one is in reach (OnTable); otherwise it is a
    // free-standing digital bench whose height and position follow a grab handle (Digital). Either way
    // it turns to face the user. BenchPlacement chooses the mode.
    public sealed class BenchController : MonoBehaviour
    {
        public const float Width = 0.9f;
        public const float Depth = 0.5f;
        // The lab sits just above a physical surface so targets never sink into it (EXPERIENCE <layout>).
        const float SurfaceClearance = 0.005f;
        const float LegRadius = 0.015f;
        const float LegInset = 0.04f;

        LabContext _ctx;
        Transform _head;
        XRGrabInteractable _handle;
        Vector3 _handleLocal;
        PokeButton _confirm;
        PokeButton _move;
        GameObject _top;
        GameObject _trim;
        GameObject _legs;
        Transform[] _legParts;
        bool _snapPending;

        // Bench parts that stay put when the layout mirrors for handedness.
        static readonly string[] FixedParts = { "Top", "Front Trim", "Legs", "Guide Panel", "Workspace", "Placement Panel" };

        public bool Mirrored { get; private set; }
        public BenchMode Mode { get; private set; }

        // Move bench was poked; BenchPlacement decides between rescanning and the handle.
        public event Action MoveRequested;
        public event Action Confirmed;

        public static BenchController Create(LabContext ctx, Transform head)
        {
            var root = ctx.LabRoot;
            var bench = Shapes.Empty("Bench", root, Vector3.zero);
            var controller = bench.AddComponent<BenchController>();
            controller._ctx = ctx;
            controller._head = head;

            controller._top = Shapes.Primitive(PrimitiveType.Cube, "Top", bench.transform, new Vector3(0, -0.015f, 0),
                new Vector3(Width, 0.03f, Depth), ctx.Theme.bench);
            controller._trim = Shapes.Primitive(PrimitiveType.Cube, "Front Trim", bench.transform, new Vector3(0, -0.015f, -Depth / 2f),
                new Vector3(Width, 0.035f, 0.01f), ctx.Theme.trim);
            controller.BuildLegs();

            controller._handleLocal = new Vector3(Width / 2f + 0.06f, 0.02f, -Depth / 2f + 0.05f);
            controller.BuildHandle();

            controller._confirm = PokeButton.Create("Confirm Bench", bench.transform, new Vector3(Width / 2f - 0.07f, 0.06f, -Depth / 2f + 0.02f),
                new Vector2(0.09f, 0.04f), "Confirm", ctx.Theme);
            controller._confirm.Pressed += controller.Confirm;
            controller._move = PokeButton.Create("Move Bench", bench.transform, new Vector3(Width / 2f - 0.07f, 0.06f, -Depth / 2f + 0.02f),
                new Vector2(0.09f, 0.04f), "Move bench", ctx.Theme);
            controller._move.Pressed += () => controller.MoveRequested?.Invoke();

            controller.EnterScanning();
            return controller;
        }

        void BuildHandle()
        {
            // The handle is not a child of the bench so moving the bench cannot drag the handle with it.
            var go = Shapes.Primitive(PrimitiveType.Capsule, "Bench Handle", _ctx.LabRoot, Vector3.zero,
                new Vector3(0.04f, 0.05f, 0.04f), _ctx.Theme.trim, keepCollider: true);
            go.SetActive(false);
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            _handle = go.AddComponent<XRGrabInteractable>();
            _handle.movementType = XRBaseInteractable.MovementType.Instantaneous;
            _handle.throwOnDetach = false;
            _handle.trackRotation = false;
            _handle.selectExited.AddListener(_ => _snapPending = true);
            go.SetActive(true);
            Shapes.Label("Handle Label", go.transform, new Vector3(0, 1.4f, 0), "Move", 2.5f, 3f);
        }

        // Legs make the digital bench read as free-standing furniture rather than a real tabletop.
        void BuildLegs()
        {
            _legs = Shapes.Empty("Legs", transform);
            _legParts = new Transform[4];
            for (int i = 0; i < 4; i++)
                _legParts[i] = Shapes.Primitive(PrimitiveType.Cylinder, "Leg", _legs.transform, Vector3.zero, Vector3.one, _ctx.Theme.trim).transform;
        }

        // Preview pose while looking for a table: digital look, no handle or confirm yet.
        public void EnterScanning()
        {
            Mode = BenchMode.Scanning;
            PlaceInFrontOfUser();
            SetDigitalLook(true);
            SetControls(handle: false, confirm: false, move: false);
        }

        // Shows the bench resting on a detected surface (world position of the bench center on the plane).
        public void PreviewOnSurface(Vector3 surfacePoint)
        {
            var position = surfacePoint + Vector3.up * SurfaceClearance;
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(FacingFrom(position), Vector3.up));
            SetDigitalLook(false);
            SnapHandle();
        }

        public void CommitTable()
        {
            Mode = BenchMode.OnTable;
            SetControls(handle: false, confirm: false, move: true);
            _ctx.Guide.NotifyBenchPlaced();
            Confirmed?.Invoke();
        }

        public void UseDigital()
        {
            Mode = BenchMode.Digital;
            PlaceInFrontOfUser();
            SetDigitalLook(true);
            BeginMove();
        }

        public void PlaceInFrontOfUser()
        {
            if (_head == null) return;
            var forward = Vector3.ProjectOnPlane(_head.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            forward.Normalize();
            // Seated-or-standing tabletop height: a little below the chest, within arm's reach.
            transform.position = _head.position + forward * 0.5f + Vector3.down * 0.38f;
            transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
            SnapHandle();
        }

        Vector3 FacingFrom(Vector3 position)
        {
            var forward = _head != null ? Vector3.ProjectOnPlane(position - _head.position, Vector3.up) : Vector3.zero;
            if (forward.sqrMagnitude < 1e-4f) forward = _head != null ? Vector3.ProjectOnPlane(_head.forward, Vector3.up) : Vector3.forward;
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            return forward.normalized;
        }

        void Update()
        {
            if (_snapPending && _handle != null && !_handle.isSelected)
            {
                _snapPending = false;
                SnapHandle();
            }
            if (_handle == null || !_handle.isSelected) return;
            // Bench follows the handle; yaw keeps the front edge toward the user.
            var target = _handle.transform.position;
            var toBench = Vector3.ProjectOnPlane(target - (_head != null ? _head.position : target - transform.forward), Vector3.up);
            if (toBench.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(toBench.normalized, Vector3.up);
            transform.position = target - transform.rotation * _handleLocal;
        }

        void LateUpdate()
        {
            if (!_legs.activeSelf) return;
            // Legs reach the rig floor (XR Origin root, floor-level tracking).
            float floor = _head != null && _head.root != _head ? _head.root.position.y : 0f;
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0 ? -1f : 1f) * (Width / 2f - LegInset);
                float z = (i < 2 ? -1f : 1f) * (Depth / 2f - LegInset);
                var top = transform.TransformPoint(new Vector3(x, -0.03f, z));
                bool visible = top.y - floor > 0.05f;
                _legParts[i].gameObject.SetActive(visible);
                if (visible) Shapes.Span(_legParts[i], top, new Vector3(top.x, floor, top.z), LegRadius);
            }
        }

        void SnapHandle()
        {
            if (_handle == null) return;
            _handle.transform.SetPositionAndRotation(transform.TransformPoint(_handleLocal), transform.rotation);
        }

        void SetDigitalLook(bool digital)
        {
            // On a real table the physical surface is the bench; drawing a slab would hide it.
            _top.SetActive(digital);
            _trim.SetActive(digital);
            _legs.SetActive(digital);
        }

        void SetControls(bool handle, bool confirm, bool move)
        {
            if (handle) SnapHandle();
            _handle.gameObject.SetActive(handle);
            _confirm.gameObject.SetActive(confirm);
            _move.gameObject.SetActive(move);
        }

        // Mirrors station positions across the bench center line for left/right handedness
        // (docs/EXPERIENCE <layout>). Atoms in the workspace keep their poses.
        public void Mirror()
        {
            Mirrored = !Mirrored;
            foreach (Transform child in transform)
            {
                if (System.Array.IndexOf(FixedParts, child.name) >= 0) continue;
                var p = child.localPosition;
                child.localPosition = new Vector3(-p.x, p.y, p.z);
            }
            _handleLocal.x = -_handleLocal.x;
            SnapHandle();
        }

        void Confirm()
        {
            SetControls(handle: false, confirm: false, move: true);
            _ctx.Guide.NotifyBenchPlaced();
            Confirmed?.Invoke();
        }

        public void BeginMove() => SetControls(handle: true, confirm: true, move: false);
    }

    // F02: H/C/O rack. Grab and pull a raised atom to take it; poke the tile face for its card.
    public sealed class AtomCabinet : MonoBehaviour
    {
        public static AtomCabinet Create(LabContext ctx, Transform bench, Vector3 localPos)
        {
            var go = Shapes.Empty("Atom Cabinet", bench, localPos);
            var cabinet = go.AddComponent<AtomCabinet>();
            Shapes.Primitive(PrimitiveType.Cube, "Rack", go.transform, new Vector3(0, 0.01f, 0), new Vector3(0.27f, 0.02f, 0.09f), ctx.Theme.enamel);
            Shapes.Label("Rack Label", go.transform, new Vector3(0, 0.03f, -0.06f), "Atom Cabinet", 0.1f, 0.25f);
            var elements = new[] { Element.H, Element.C, Element.O };
            for (int i = 0; i < elements.Length; i++)
                AtomTile.Create(ctx, go.transform, new Vector3((i - 1) * 0.09f, 0.02f, 0), elements[i]);
            return cabinet;
        }
    }

    public sealed class AtomTile : MonoBehaviour
    {
        LabContext _ctx;
        Element _element;
        Transform _socket;
        XRGrabInteractable _dispenser;
        GameObject _card;
        double _grabTime;
        bool _returnPending;

        public static AtomTile Create(LabContext ctx, Transform parent, Vector3 localPos, Element element)
        {
            var go = Shapes.Empty("Tile " + element, parent, localPos);
            var tile = go.AddComponent<AtomTile>();
            tile._ctx = ctx;
            tile._element = element;
            Shapes.Primitive(PrimitiveType.Cube, "Tile", go.transform, new Vector3(0, 0.005f, 0), new Vector3(0.075f, 0.01f, 0.075f), ctx.Theme.trim);
            tile._socket = Shapes.Empty("Socket", go.transform, new Vector3(0, 0.06f, 0.005f)).transform;

            var info = PokeButton.Create("Info " + element, go.transform, new Vector3(0, 0.022f, -0.045f), new Vector2(0.06f, 0.03f),
                element + "  info", ctx.Theme);
            info.Pressed += tile.ToggleCard;

            tile.BuildCard();
            tile.BuildDispenser();
            return tile;
        }

        void BuildCard()
        {
            var card = _ctx.Content.Card(_element);
            _card = Shapes.Empty("Card", transform, new Vector3(0, 0.17f, 0));
            Shapes.Primitive(PrimitiveType.Cube, "Card Back", _card.transform, new Vector3(0, 0, 0.003f), new Vector3(0.12f, 0.1f, 0.004f), _ctx.Theme.enamel);
            string text = card == null
                ? _element.ToString()
                : $"<b>{card.Element}</b>  {card.Name}\nAtomic number {card.AtomicNumber}\nAtomic mass {card.AtomicMass:0.###}\n" +
                  $"In this lab: {ConnectionRules.MaxConnections(_element)} connection(s)\n<size=70%>Single bonds, neutral models only. Source {card.SourceRef}</size>";
            Shapes.Label("Card Text", _card.transform, Vector3.zero, text, 0.09f, 0.11f);
            _card.SetActive(false);
        }

        void BuildDispenser()
        {
            float r = LabMetrics.AtomRadius(_element);
            var go = Shapes.Primitive(PrimitiveType.Sphere, "Dispenser " + _element, transform, _socket.localPosition,
                Vector3.one * r * 2f, _ctx.Theme.Atom(_element), keepCollider: true);
            go.SetActive(false);
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            _dispenser = go.AddComponent<XRGrabInteractable>();
            _dispenser.movementType = XRBaseInteractable.MovementType.Instantaneous;
            _dispenser.throwOnDetach = false;
            _dispenser.retainTransformParent = true;
            _dispenser.selectEntered.AddListener(_ => _grabTime = _ctx.Tracking.Now);
            _dispenser.selectExited.AddListener(_ => OnReleased());
            go.SetActive(true);
            Shapes.Label("Symbol", go.transform, new Vector3(0, 0, -0.55f), _element.ToString(), 4f, 1f);
        }

        void ToggleCard() => _card.SetActive(!_card.activeSelf);

        void OnReleased()
        {
            var pos = _dispenser.transform.position;
            bool taken = !_ctx.Tracking.LostSince(_grabTime)
                         && Vector3.Distance(pos, _socket.position) > LabMetrics.DispenseDistance;
            if (taken)
            {
                var ws = _ctx.Editor.Current;
                var result = _ctx.Editor.Apply(new GraphCommand.AddAtom(_element), ws.Revision);
                if (result.Ok) _ctx.Workspace.SetPose(result.CreatedIds[0], pos);
            }
            // Socket replenishes; a cancelled take returns the preview without duplicating atoms.
            _returnPending = true;
        }

        void LateUpdate()
        {
            if (!_returnPending || _dispenser.isSelected) return;
            _returnPending = false;
            _dispenser.transform.SetPositionAndRotation(_socket.position, _socket.rotation);
        }
    }
}
