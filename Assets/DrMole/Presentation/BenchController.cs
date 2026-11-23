using System;
using DrMole.Application;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace DrMole.Presentation
{
    public enum BenchMode { Scanning, OnTable, Digital }

    // F01: the optional workbench. It sits on a detected real table when one is in reach (OnTable); otherwise
    // it is a free-standing digital bench whose height and position follow a grab handle (Digital). Either
    // way it turns to face the user. BenchPlacement chooses the mode. Tools released over a confirmed bench
    // rest on it (TryRest) and ride along when it moves; the lab works without it.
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
        bool _canMove;
        GameObject _top;
        GameObject _trim;
        GameObject _art;
        GameObject _legs;
        bool _useRoomWorktop;
        Transform[] _legParts;
        bool _snapPending;
        SurfacePlane? _table;

        public BenchMode Mode { get; private set; }
        public bool IsOn => gameObject.activeSelf;
        internal bool ShowsDigitalSurface => isActiveAndEnabled && Mode == BenchMode.Digital && _top.activeSelf;

        // Move bench was chosen (hand menu); BenchPlacement decides between rescanning and the handle.
        public event Action MoveRequested;

        // Placed and confirmed, so the hand menu may offer Move bench.
        public bool CanMove => _canMove;

        public void RequestMove()
        {
            if (_canMove) MoveRequested?.Invoke();
        }
        public event Action Confirmed;

        // Placement can be confirmed now (digital bench or move in progress).
        public bool CanConfirm => _confirm.gameObject.activeSelf;

        public void ConfirmPlacement()
        {
            if (CanConfirm) Confirm();
        }

        // The placement panel hosts Confirm next to its other choices so it is never hidden behind the panel.
        public void DockConfirm(Transform parent, Vector3 localPos)
        {
            _confirm.transform.SetParent(parent, false);
            _confirm.transform.localPosition = localPos;
            _confirm.transform.localRotation = Quaternion.identity;
        }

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
            controller._top.GetComponent<MeshRenderer>().enabled = false;
            controller._trim.GetComponent<MeshRenderer>().enabled = false;
            controller._art = ChemistryToolAssets.Create("Workbench", bench.transform);
            controller.BuildLegs();

            controller._handleLocal = new Vector3(Width / 2f + 0.06f, 0.02f, -Depth / 2f + 0.05f);
            controller.BuildHandle();

            controller._confirm = PokeButton.Create("Confirm Bench", bench.transform, new Vector3(Width / 2f - 0.07f, 0.06f, -Depth / 2f + 0.02f),
                new Vector2(0.09f, 0.04f), "Confirm", ctx.Theme);
            controller._confirm.Pressed += controller.Confirm;

            controller.Hide();
            return controller;
        }

        void BuildHandle()
        {
            // The handle is not a child of the bench so moving the bench cannot drag the handle with it.
            var go = Shapes.Primitive(PrimitiveType.Capsule, "Bench Handle", _ctx.LabRoot, Vector3.zero,
                new Vector3(0.04f, 0.05f, 0.04f), _ctx.Theme.trim, keepCollider: true);
            go.GetComponent<MeshRenderer>().enabled = false;
            // The original capsule is two units tall; keep the visible replacement within its grab volume.
            ChemistryToolAssets.Create("Grip", go.transform).transform.localScale = new Vector3(1, 2, 1);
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

        public void CommitTable(SurfacePlane table)
        {
            _table = table;
            Mode = BenchMode.OnTable;
            SetControls(handle: false, confirm: false, move: true);
            _ctx.Guide.NotifyBenchPlaced();
            Confirmed?.Invoke();
        }

        public void UseDigital()
        {
            _table = null;
            Mode = BenchMode.Digital;
            PlaceInFrontOfUser();
            SetDigitalLook(true);
            BeginMove();
        }

        // F17 Load Lab: a digital bench back where it was saved, already confirmed.
        public void RestoreDigital(Vector3 position, Quaternion rotation)
        {
            _table = null;
            Mode = BenchMode.Digital;
            transform.SetPositionAndRotation(position, rotation);
            SetDigitalLook(true);
            SnapHandle();
            Confirm();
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

        internal void UseRoomWorktop(bool useRoomWorktop)
        {
            _useRoomWorktop = useRoomWorktop;
            SetDigitalLook(_top.activeSelf);
        }

        void SetDigitalLook(bool digital)
        {
            // On a real table the physical surface is the bench; drawing a slab would hide it.
            _top.SetActive(digital);
            _trim.SetActive(digital);
            _art.SetActive(digital && !_useRoomWorktop);
            _legs.SetActive(digital && !_useRoomWorktop);
        }

        void SetControls(bool handle, bool confirm, bool move)
        {
            if (handle) SnapHandle();
            _handle.gameObject.SetActive(handle);
            _confirm.gameObject.SetActive(confirm);
            _canMove = move;
        }

        // Workbench off: the bench, its handle and Confirm disappear; nothing else moves.
        public void Hide()
        {
            Mode = BenchMode.Scanning;
            _table = null;
            SetControls(handle: false, confirm: false, move: false);
            gameObject.SetActive(false);
        }

        public void Show() => gameObject.SetActive(true);

        // Where a released tool comes to rest: the detected table's extent, or the digital bench top.
        // Nothing rests while the bench is off, being placed or being moved.
        public bool TryRest(Vector3 basePoint, out float restY)
        {
            restY = 0f;
            if (!IsOn || !_canMove || Mode == BenchMode.Scanning) return false;
            SurfacePlane surface;
            if (Mode == BenchMode.OnTable && _table.HasValue) surface = _table.Value;
            else
            {
                var p = transform.position;
                var right = transform.right;
                surface = new SurfacePlane("bench", p.x, p.y, p.z, right.x, right.z, Width / 2f, Depth / 2f, true, SurfaceKind.Other);
            }
            if (!SurfaceSnap.TryRest(surface, basePoint.x, basePoint.y, basePoint.z, out var top)) return false;
            restY = Mode == BenchMode.OnTable ? top + SurfaceClearance : top;
            return true;
        }

        void Confirm()
        {
            SetControls(handle: false, confirm: false, move: true);
            _ctx.Guide.NotifyBenchPlaced();
            Confirmed?.Invoke();
        }

        public void BeginMove() => SetControls(handle: true, confirm: true, move: false);
    }
}
