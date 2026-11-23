using System.Collections.Generic;
using DrMole.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace DrMole.Presentation
{
    // A release target, not a collision-triggered delete. Domain/stow succeeds before its cosmetic effect starts.
    public sealed class BubbleTrash : MonoBehaviour
    {
        const float Diameter = 0.065f;
        const float ReadyRadius = 0.055f;
        const float DeliberateMove = 0.04f;
        LabContext _ctx;
        BubbleVisual _visual;
        ToolBody _tool;
        XRGrabInteractable _toolGrab;
        bool _toolReleasePending;
        ModelView _model;
        IXRSelectInteractor _owner;
        Transform _anchor;
        Vector3 _startPoint;
        double _selectTime;
        int _spaceRevision, _workspaceRevision, _readyFrame;
        bool _ready, _focused = true, _paused;
        float _hideAt = -1f;
        Transform _copy;
        readonly HashSet<IXRHoverInteractor> _hoverers = new HashSet<IXRHoverInteractor>();

        public BubbleVisual Visual => _visual;
        public Vector3 TargetPosition => _visual.transform.position;
        public bool IsReady => _ready;
        public bool IsVisible => _visual != null && _visual.gameObject.activeInHierarchy;
        public bool LastCommitSucceeded { get; private set; }

        public static BubbleTrash Create(LabContext ctx)
        {
            var go = new GameObject("Contextual Trash");
            go.transform.SetParent(ctx.LabRoot, false);
            var trash = go.AddComponent<BubbleTrash>();
            trash._ctx = ctx;
            trash._visual = BubbleAssets.Create("Trash", go.transform);
            trash._visual.transform.localScale = Vector3.one * Diameter;
            var collider = trash._visual.gameObject.AddComponent<SphereCollider>();
            collider.radius = 0.5f;
            collider.isTrigger = true;
            Tooltip.Add(trash._visual.gameObject, () => !trash.HasCandidate || trash._hoverers.Count == 0
                || trash._visual.HoverSeconds <= 2f ? null : trash._tool != null
                    ? "<b>Put tool away</b>\nCarry it here and release."
                    : "<b>Delete molecule</b>\nMove the held atom here and release. Undo restores it.").HoverOnly();
            var hover = trash._visual.GetComponent<XRBaseInteractable>();
            hover.hoverEntered.AddListener(args =>
            {
                if (trash._hoverers.Add(args.interactorObject) && trash._hoverers.Count == 1)
                    trash._visual.SetHovered(true);
            });
            hover.hoverExited.AddListener(args =>
            {
                trash._hoverers.Remove(args.interactorObject);
                if (trash._hoverers.Count == 0) trash._visual.SetHovered(false);
            });
            trash._visual.gameObject.SetActive(false);
            ctx.Tracking.TrackingLost += trash.Cancel;
            return trash;
        }

        public void BeginTool(ToolBody tool, IXRSelectInteractor owner)
            => BeginTool(tool, tool != null ? tool.Grab : null, tool != null ? tool.GripPoint : null, owner);

        // A handheld companion (the Why Lens) still belongs to its reusable ToolBody and toolkit slot.
        public void BeginTool(ToolBody tool, XRGrabInteractable grab, Transform grip, IXRSelectInteractor owner)
        {
            Cancel();
            if (!Available || tool == null || _ctx.Toolkit?.Get(tool.Id) != tool
                || !tool.OwnsGrab(grab) || tool.HasOtherSelection(grab) || !SingleOwner(grab, owner)) return;
            _tool = tool;
            _toolGrab = grab;
            Begin(owner, grip);
        }

        public void BeginModel(ModelView model, IXRSelectInteractor owner)
        {
            Cancel();
            if (!Available || !Owned(model) || model.Docked || model.HeldAtom == null
                || !SingleOwner(model.Grab, owner)) return;
            _model = model;
            Begin(owner, model.HeldAtom.transform);
        }

        bool Available => isActiveAndEnabled && _focused && !_paused;
        bool HasCandidate => _tool != null || _model != null;

        void Begin(IXRSelectInteractor owner, Transform anchor)
        {
            if (anchor == null || Camera.main == null) { Cancel(); return; }
            _owner = owner;
            _anchor = anchor;
            _startPoint = anchor.position;
            _selectTime = _ctx.Tracking.Now;
            _spaceRevision = _ctx.Gate.SpaceRevision;
            _workspaceRevision = _ctx.Editor.Current.Revision;
            var head = Camera.main.transform;
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            var right = Vector3.Cross(Vector3.up, forward);
            float reach = _ctx.Toolkit?.ShortReach == true ? Toolkit.ShortReachScale : 1f;
            float side = _ctx.Toolkit?.Mirrored == true ? -1f : 1f;
            var point = head.position + forward * (0.42f * reach) + right * (0.16f * reach * side)
                - Vector3.up * (_ctx.Toolkit?.Seated == true ? 0.18f : 0.24f);
            // Stay fixed in the room for this grab: approaching the target must not make it retreat.
            _visual.transform.SetPositionAndRotation(point, Quaternion.LookRotation(forward, Vector3.up));
            _visual.gameObject.SetActive(true);
            _visual.PreviewIdle();
        }

        static bool SingleOwner(XRGrabInteractable grab, IXRSelectInteractor owner) => grab != null
            && grab.isActiveAndEnabled && grab.interactorsSelecting.Count == 1 && grab.interactorsSelecting[0] == owner;

        bool Owned(ModelView model)
        {
            if (model == null || _ctx.Workspace == null || !model.gameObject.activeInHierarchy) return false;
            foreach (var candidate in _ctx.Workspace.Models) if (candidate == model) return true;
            return false;
        }

        bool ValidGesture()
        {
            if (!Available || _anchor == null || _owner == null || !HasCandidate
                || _spaceRevision != _ctx.Gate.SpaceRevision || _ctx.Tracking.LostSince(_selectTime)) return false;
            if (_model != null) return Owned(_model) && !_model.Docked
                && _workspaceRevision == _ctx.Editor.Current.Revision;
            return _tool.IsOut && _toolGrab != null && _toolGrab.isActiveAndEnabled
                && _tool.OwnsGrab(_toolGrab) && !_tool.HasOtherSelection(_toolGrab) && _ctx.Toolkit?.Get(_tool.Id) == _tool;
        }

        bool InZone() => _anchor != null && Vector3.Distance(_anchor.position, TargetPosition) <= ReadyRadius
            && Vector3.Distance(_anchor.position, _startPoint) >= DeliberateMove;

        void RefreshReady()
        {
            if (!HasCandidate) return;
            if (!ValidGesture()) { Cancel(); return; }
            // Tool release waits until XRI has restored its parent. Preserve the displayed ready state
            // across that one frame; ReleaseTool still rechecks owner, position, loss and revisions.
            if (_tool != null && (_toolReleasePending || (_toolGrab == _tool.Grab && _tool.ReleasePending))) return;
            var grab = _tool != null ? _toolGrab : _model.Grab;
            if (!SingleOwner(grab, _owner)) { Cancel(); return; }
            bool ready = InZone();
            if (ready == _ready) return;
            _ready = ready;
            if (ready) _readyFrame = Time.frameCount;
            _visual.SetTrashReady(ready);
        }

        // Called by workspace join feedback too, so script execution order cannot show join and trash together.
        public bool IsReadyFor(ModelView model)
        {
            if (_model != model) return false;
            RefreshReady();
            return _ready;
        }

        void LateUpdate()
        {
            RefreshReady();
            if (_copy != null && _visual.IsPopped)
            {
                ClearCopy();
                _visual.gameObject.SetActive(false);
            }
            if (_hideAt >= 0f && Time.unscaledTime >= _hideAt)
            {
                _hideAt = -1f;
                _visual.gameObject.SetActive(false);
            }
        }

        bool CanCommit(IXRSelectInteractor owner, bool canceled) => !canceled && ValidGesture()
            && owner == _owner && _ready && _readyFrame < Time.frameCount && InZone();

        // True means this release was claimed by trash, so it must not also rest/join/dock.
        public bool ReleaseTool(ToolBody tool, IXRSelectInteractor owner, bool canceled)
            => ReleaseTool(tool, tool != null ? tool.Grab : null, owner, canceled);

        public void DeferToolRelease(XRGrabInteractable grab)
        {
            if (_tool != null && _toolGrab == grab) _toolReleasePending = true;
        }

        public bool ReleaseTool(ToolBody tool, XRGrabInteractable grab, IXRSelectInteractor owner, bool canceled)
        {
            if (_tool != tool || _toolGrab != grab) return false;
            if (!CanCommit(owner, canceled) || grab.interactorsSelecting.Count != 0)
            { EndWithoutCommit(); return false; }
            var copy = Snapshot(grab.transform);
            ClearCandidate();
            _ctx.Toolkit.PutAway(tool.Id);
            // Stow is synchronous and retains reusable tool/companion ownership.
            if (tool.IsOut) { Destroy(copy.gameObject); EndWithoutCommit(); return true; }
            StartEffect(copy);
            return true;
        }

        public bool ReleaseModel(ModelView model, IXRSelectInteractor owner, bool canceled)
        {
            if (_model != model) return false;
            if (!CanCommit(owner, canceled) || model.Grab.interactorsSelecting.Count != 0)
            { EndWithoutCommit(); return false; }
            string atomId = model.HeldAtom.AtomId;
            int revision = _workspaceRevision;
            var copy = Snapshot(model.transform);
            ClearCandidate();
            var result = _ctx.Editor.Apply(new GraphCommand.RemoveModel(atomId), revision);
            if (!result.Ok) { Destroy(copy.gameObject); EndWithoutCommit(); return true; }
            StartEffect(copy);
            _ctx.Guide?.NotifyModelTrashed();
            return true;
        }

        void StartEffect(Transform copy)
        {
            _copy = copy;
            LastCommitSucceeded = true;
            _visual.PlayDisposal(copy);
        }

        void EndWithoutCommit()
        {
            ClearCandidate();
            _visual.SetTrashReady(false);
            _hideAt = Time.unscaledTime + 0.35f;
        }

        void ClearCandidate()
        {
            _tool = null;
            _toolGrab = null;
            _toolReleasePending = false;
            _model = null;
            _owner = null;
            _anchor = null;
            _ready = false;
        }

        public void Cancel(Object source)
        {
            if ((_tool != null && (source == _tool || source == _toolGrab)) || (_model != null && source == _model)) Cancel();
        }

        public void Cancel()
        {
            ClearCandidate();
            ClearCopy();
            _hoverers.Clear();
            _hideAt = -1f;
            LastCommitSucceeded = false;
            if (_visual == null) return;
            _visual.PreviewIdle();
            _visual.gameObject.SetActive(false);
        }

        void ClearCopy()
        {
            if (_copy != null) Destroy(_copy.gameObject);
            _copy = null;
        }

        // Copy only immutable render data. No cloned colliders, grabs, scripts, or ownership survives deletion.
        Transform Snapshot(Transform source)
        {
            var root = new GameObject("Disposal Copy").transform;
            root.SetParent(transform, false);
            root.SetPositionAndRotation(source.position, source.rotation);
            var properties = new MaterialPropertyBlock();
            foreach (var filter in source.GetComponentsInChildren<MeshFilter>())
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                if (filter.sharedMesh == null || renderer == null || !renderer.enabled
                    || filter.GetComponent<TMP_Text>() != null) continue;
                var part = new GameObject(filter.name);
                part.transform.SetPositionAndRotation(filter.transform.position, filter.transform.rotation);
                part.transform.localScale = filter.transform.lossyScale;
                part.transform.SetParent(root, true);
                part.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var copy = part.AddComponent<MeshRenderer>();
                copy.sharedMaterials = renderer.sharedMaterials;
                renderer.GetPropertyBlock(properties);
                copy.SetPropertyBlock(properties);
            }
            return root;
        }

        void OnApplicationFocus(bool focused) { _focused = focused; if (!focused) Cancel(); }
        void OnApplicationPause(bool paused) { _paused = paused; if (paused) Cancel(); }
        void OnDisable() => Cancel();
        void OnDestroy()
        {
            if (_ctx != null) _ctx.Tracking.TrackingLost -= Cancel;
            ClearCopy();
        }
    }
}
