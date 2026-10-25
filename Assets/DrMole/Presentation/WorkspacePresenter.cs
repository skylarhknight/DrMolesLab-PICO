using System.Collections.Generic;
using DrMole.Domain;
using DrMole.Interaction;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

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

        public static AtomView Create(string id, Element element, Transform parent, LabTheme theme)
        {
            float r = LabMetrics.AtomRadius(element);
            var go = Shapes.Primitive(PrimitiveType.Sphere, $"Atom {element} {id}", parent, Vector3.zero,
                Vector3.one * r * 2f, theme.Atom(element), keepCollider: true);
            var view = go.AddComponent<AtomView>();
            view.AtomId = id;
            view.Element = element;
            view.Collider = go.GetComponent<SphereCollider>();
            return view;
        }

        void Update()
        {
            if (SettleTarget == null) return;
            transform.localPosition = Vector3.MoveTowards(transform.localPosition, SettleTarget.Value, 0.3f * Time.deltaTime);
            if ((transform.localPosition - SettleTarget.Value).sqrMagnitude < 1e-8f) SettleTarget = null;
        }
    }

    // One connected component; grabbed and moved as a unit. Movement never edits topology.
    public sealed class ModelView : MonoBehaviour
    {
        public XRGrabInteractable Grab { get; private set; }
        public readonly List<AtomView> Atoms = new List<AtomView>();
        public bool Docked { get; set; }
        public double SelectTime { get; set; }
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
        Transform _ghost;
        Transform _detachMark;

        readonly Dictionary<string, AtomView> _atoms = new Dictionary<string, AtomView>();
        readonly List<ModelView> _models = new List<ModelView>();
        readonly List<(Transform view, AtomView a, AtomView b, string bondId)> _bonds =
            new List<(Transform, AtomView, AtomView, string)>();
        // Last known pose per atom, bench-local. Restores positions after undo.
        readonly Dictionary<string, Vector3> _poses = new Dictionary<string, Vector3>();
        // Poses requested for the next sync (new atoms, detached fragments), bench-local.
        readonly Dictionary<string, Vector3> _pending = new Dictionary<string, Vector3>();
        ModelView _dockRequest;
        string _dockAnchor;
        bool _dirty;
        int _defaultSlot;

        PullState _pull;

        sealed class PullState
        {
            public AtomView Atom;
            public ModelView Model;
            public IXRSelectInteractor Interactor;
            public Vector3 RestLocal;
            public double StartTime;
            public string BondId;
        }

        public static WorkspacePresenter Create(LabContext ctx, Transform bench)
        {
            var go = Shapes.Empty("Workspace", bench, Vector3.zero);
            var presenter = go.AddComponent<WorkspacePresenter>();
            presenter._ctx = ctx;
            presenter.BuildCradle(bench);
            presenter._ghost = Shapes.Primitive(PrimitiveType.Cylinder, "Ghost Bond", go.transform, Vector3.zero,
                Vector3.one, ctx.Theme.ghostBond).transform;
            presenter._ghost.gameObject.SetActive(false);
            presenter._detachMark = Shapes.Primitive(PrimitiveType.Cylinder, "Detach Highlight", go.transform, Vector3.zero,
                Vector3.one, ctx.Theme.detachHighlight).transform;
            presenter._detachMark.gameObject.SetActive(false);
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

        void BuildCradle(Transform bench)
        {
            _cradle = Shapes.Empty("Construction Cradle", bench, new Vector3(0, 0.1f, -0.12f)).transform;
            var cradleBase = Shapes.Primitive(PrimitiveType.Cylinder, "Cradle Base", _cradle, new Vector3(0, -0.095f, 0),
                new Vector3(0.12f, 0.005f, 0.12f), _ctx.Theme.trim, keepCollider: true);
            Shapes.Primitive(PrimitiveType.Cylinder, "Cradle Post", _cradle, new Vector3(0, -0.05f, 0),
                new Vector3(0.01f, 0.045f, 0.01f), _ctx.Theme.trim);
            Tooltip.Add(cradleBase, () => HasDocked
                ? "<b>Construction cradle</b>\nPull an atom away to detach it. Palm menu: Undock."
                : "<b>Construction cradle</b>\nLet go of a model here to dock it.").HoverOnly();
        }

        public void SetPose(string atomId, Vector3 worldPos) => _pending[atomId] = transform.parent.InverseTransformPoint(worldPos);

        public IEnumerable<ModelView> Models => _models;

        // Bench-local pose of a workspace atom: its view if shown, else its last known or pending pose.
        public Vector3 BenchPose(string atomId)
        {
            if (_pending.TryGetValue(atomId, out var pending)) return pending;
            if (_atoms.TryGetValue(atomId, out var view) && view != null) return transform.parent.InverseTransformPoint(view.transform.position);
            return _poses.TryGetValue(atomId, out var pose) ? pose : Vector3.zero;
        }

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

        void OnWorkspaceChanged(int revision) => _dirty = true;

        void OnTrackingLost()
        {
            // Freeze held objects at their last pose and cancel uncommitted edits.
            _ctx.Gate.InvalidateSpace();
            if (_pull != null) EndPull(commit: false);
        }

        void OnPreviewChanged(TopologyPreview preview)
        {
            if (preview == null || preview.Kind != PreviewKind.Join) _ghost.gameObject.SetActive(false);
            if (preview == null || preview.Kind != PreviewKind.Detach) _detachMark.gameObject.SetActive(false);
        }

        void Update()
        {
            if (_dockRequest != null)
            {
                var request = _dockRequest;
                _dockRequest = null;
                if (_models.Contains(request) && _dockAnchor == null && !request.IsHeld) Dock(request);
            }
            UpdateJoinPreview();
            UpdatePull();
            ReturnLostModels();
        }

        void LateUpdate()
        {
            if (_dirty)
            {
                _dirty = false;
                Sync();
            }
            foreach (var bond in _bonds)
                Shapes.Span(bond.view, bond.a.transform.position, bond.b.transform.position, 0.007f);
        }

        // ---------- Synchronization ----------

        void Sync()
        {
            var ws = _ctx.Editor.Current;
            var bench = transform.parent;
            foreach (var pair in _atoms) _poses[pair.Key] = bench.InverseTransformPoint(pair.Value.transform.position);
            foreach (var pair in _pending) _poses[pair.Key] = pair.Value;
            _pending.Clear();

            if (_pull != null) EndPull(commit: false);
            foreach (var m in _models)
            {
                foreach (var a in m.Atoms)
                {
                    if (a == null) continue;
                    RemovePullHandle(a);
                    a.transform.SetParent(transform, true);
                }
                Destroy(m.gameObject);
            }
            _models.Clear();
            foreach (var b in _bonds) Destroy(b.view.gameObject);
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
                    existing.transform.position = bench.TransformPoint(_poses[atom.Id]);
                    continue;
                }
                var view = AtomView.Create(atom.Id, atom.Element, transform, _ctx.Theme);
                view.transform.position = _poses.TryGetValue(atom.Id, out var local)
                    ? bench.TransformPoint(local)
                    : bench.TransformPoint(DefaultSlot());
                _atoms[atom.Id] = view;
            }

            if (_dockAnchor != null && ws.FindAtom(_dockAnchor) == null) _dockAnchor = null;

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
                model.Grab.selectEntered.AddListener(args => OnModelGrabbed(model));
                model.Grab.selectExited.AddListener(args => OnModelReleased(model));
                _models.Add(model);

                foreach (var bond in component.Bonds)
                {
                    var cyl = Shapes.Primitive(PrimitiveType.Cylinder, "Bond " + bond.Id, model.transform, Vector3.zero,
                        Vector3.one, _ctx.Theme.bond).transform;
                    _bonds.Add((cyl, _atoms[bond.AtomA], _atoms[bond.AtomB], bond.Id));
                }

                if (docked) AddPullHandles(model);
                Settle(model, component);
            }
        }

        Vector3 DefaultSlot()
        {
            int i = _defaultSlot++ % 6;
            return new Vector3(-0.15f + i * 0.06f, 0.08f, 0.02f);
        }

        // Recognized compounds settle into their sourced conformer, aligned to the current pose.
        void Settle(ModelView model, ModelSnapshot component)
        {
            var recognition = _ctx.Content.Catalog.Recognize(component);
            if (recognition.Status != RecognitionStatus.Recognized) return;
            var compound = recognition.Compound;
            var conformer = compound.Conformer;
            if (conformer.Unit != "angstrom" || component.Atoms.Count < 2) return;

            var catalogToRuntime = new Dictionary<string, string>();
            foreach (var pair in recognition.AtomMapping) catalogToRuntime[pair.Value] = pair.Key;

            var order = new List<string>();
            foreach (var atom in compound.Graph.Atoms) order.Add(atom.Id);
            Vector3 C(string catalogId)
            {
                var p = conformer.Positions[catalogId];
                return new Vector3((float)p.X, (float)p.Y, (float)p.Z) * LabMetrics.MetersPerAngstrom;
            }
            Vector3 W(string catalogId) => model.transform.InverseTransformPoint(_atoms[catalogToRuntime[catalogId]].transform.position);

            // Two-vector alignment: anchor->first neighbor, then roll about it toward the second.
            var anchor = order[0];
            var c1 = C(order[1]) - C(anchor);
            var w1 = W(order[1]) - W(anchor);
            var rotation = Quaternion.FromToRotation(c1, w1.sqrMagnitude > 1e-8f ? w1 : c1);
            if (order.Count > 2)
            {
                var axis = w1.sqrMagnitude > 1e-8f ? w1.normalized : rotation * c1.normalized;
                var c2 = Vector3.ProjectOnPlane(rotation * (C(order[2]) - C(anchor)), axis);
                var w2 = Vector3.ProjectOnPlane(W(order[2]) - W(anchor), axis);
                if (c2.sqrMagnitude > 1e-8f && w2.sqrMagnitude > 1e-8f)
                    rotation = Quaternion.AngleAxis(Vector3.SignedAngle(c2, w2, axis), axis) * rotation;
            }

            var centerC = Vector3.zero;
            var centerW = Vector3.zero;
            foreach (var id in order) { centerC += C(id); centerW += W(id); }
            centerC /= order.Count;
            centerW /= order.Count;
            foreach (var id in order)
                _atoms[catalogToRuntime[id]].SettleTarget = centerW + rotation * (C(id) - centerC);
        }

        // ---------- Join ----------

        ModelView _joinModel;
        AtomView _joinHeldAtom;
        AtomView _joinOtherAtom;

        void UpdateJoinPreview()
        {
            ModelView held = null;
            foreach (var m in _models) if (m.IsHeld) { held = m; break; }

            if (held == null)
            {
                if (_joinModel != null && _ctx.Gate.Active?.Kind == PreviewKind.Join) _ctx.Gate.Cancel();
                _joinModel = null;
                return;
            }

            var ws = _ctx.Editor.Current;
            AtomView bestA = null, bestB = null;
            float best = LabMetrics.JoinRadius;
            foreach (var a in held.Atoms)
            {
                if (ws.FreeConnections(a.AtomId) < 1) continue;
                foreach (var other in _models)
                {
                    if (other == held) continue;
                    foreach (var b in other.Atoms)
                    {
                        if (ws.FreeConnections(b.AtomId) < 1) continue;
                        float d = Vector3.Distance(a.transform.position, b.transform.position);
                        if (d < best) { best = d; bestA = a; bestB = b; }
                    }
                }
            }

            if (bestA == null)
            {
                if (_ctx.Gate.Active?.Kind == PreviewKind.Join) _ctx.Gate.Cancel();
                _joinModel = null;
                return;
            }

            var preview = _ctx.Gate.ProposeJoin(bestA.AtomId, bestB.AtomId);
            if (preview == null) return;
            _joinModel = held;
            _joinHeldAtom = bestA;
            _joinOtherAtom = bestB;
            _ghost.gameObject.SetActive(true);
            Shapes.Span(_ghost, bestA.transform.position, bestB.transform.position, 0.006f);
        }

        void OnModelGrabbed(ModelView model) => model.SelectTime = _ctx.Tracking.Now;

        void OnModelReleased(ModelView model)
        {
            var preview = _ctx.Gate.Active;
            if (_ctx.Tracking.LostSince(model.SelectTime))
            {
                // Release caused by tracking loss: never commit, never throw.
                _ctx.Gate.Cancel();
                _joinModel = null;
                return;
            }

            if (preview != null && preview.Kind == PreviewKind.Join && _joinModel == model)
            {
                var a = _joinHeldAtom;
                var b = _joinOtherAtom;
                var dir = a.transform.position - b.transform.position;
                if (dir.sqrMagnitude < 1e-8f) dir = Vector3.up;
                var target = b.transform.position + dir.normalized * LabMetrics.DefaultBondLength;
                model.transform.position += target - a.transform.position;
                _ctx.Gate.Commit(preview);
                _joinModel = null;
                return;
            }

            // Deferred: changing interactables inside their own select callback is unsafe.
            if (_dockAnchor == null && Vector3.Distance(model.Centroid(), _cradle.position) < 0.07f)
                _dockRequest = model;
        }

        // ---------- Cradle and detach ----------

        void Dock(ModelView model)
        {
            _dockAnchor = model.Atoms[0].AtomId;
            model.transform.position += _cradle.position - model.Centroid();
            model.Docked = true;
            model.Grab.enabled = false;
            AddPullHandles(model);
        }

        public bool HasDocked => _models.Exists(m => m.Docked);

        // Hand menu: Undock.
        public void Undock()
        {
            var model = _models.Find(m => m.Docked);
            _dockAnchor = null;
            if (model == null) return;
            if (_pull != null) EndPull(commit: false);
            foreach (var a in model.Atoms) RemovePullHandle(a);
            model.Docked = false;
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
                handle.selectExited.AddListener(args => { if (_pull != null && _pull.Atom == captured) EndPull(commit: true); });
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
            if (_pull != null) return;
            _pull = new PullState
            {
                Atom = atom,
                Model = model,
                Interactor = interactor,
                RestLocal = atom.transform.localPosition,
                StartTime = _ctx.Tracking.Now,
            };
        }

        void UpdatePull()
        {
            if (_pull == null) return;
            var attach = _pull.Interactor.GetAttachTransform(_pull.Atom.PullHandle);
            var rest = _pull.Model.transform.TransformPoint(_pull.RestLocal);
            var pull = attach.position - rest;
            float distance = pull.magnitude;
            _pull.Atom.transform.position = rest + Vector3.ClampMagnitude(pull, 0.1f);

            var bond = ChooseBond(_pull.Atom, rest, pull);
            if (bond == null) return;
            if (distance > LabMetrics.DetachPullDistance)
            {
                var preview = _ctx.Gate.ProposeDetach(bond.Id);
                if (preview != null)
                {
                    _pull.BondId = bond.Id;
                    _detachMark.gameObject.SetActive(true);
                    var other = _atoms[bond.Other(_pull.Atom.AtomId)];
                    Shapes.Span(_detachMark, _pull.Atom.transform.position, other.transform.position, 0.01f);
                }
            }
            else if (distance < LabMetrics.DetachCancelDistance && _ctx.Gate.Active?.Kind == PreviewKind.Detach)
            {
                _ctx.Gate.Cancel();
                _pull.BondId = null;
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
                var neighbor = _atoms[bond.Other(atom.AtomId)];
                float score = Vector3.Dot((neighbor.transform.position - rest).normalized, pull.normalized);
                if (score < bestScore) { bestScore = score; best = bond; }
            }
            return best;
        }

        void EndPull(bool commit)
        {
            var pull = _pull;
            _pull = null;
            if (pull.Atom != null) pull.Atom.transform.localPosition = pull.RestLocal;
            var preview = _ctx.Gate.Active;
            bool lost = _ctx.Tracking.LostSince(pull.StartTime);
            if (!commit || lost || preview == null || preview.Kind != PreviewKind.Detach || preview.BondId != pull.BondId)
            {
                if (preview != null && preview.Kind == PreviewKind.Detach) _ctx.Gate.Cancel();
                return;
            }

            var ws = _ctx.Editor.Current;
            var bond = ws.FindBond(pull.BondId);
            string keepSide = bond.Other(pull.Atom.AtomId);
            var fragment = FragmentAfterCut(ws, bond, pull.Atom.AtomId);
            var offset = (pull.Atom.transform.position - _cradle.position).normalized * 0.12f;
            var bench = transform.parent;
            foreach (var id in fragment)
                _pending[id] = bench.InverseTransformPoint(_atoms[id].transform.position + offset);
            if (fragment.Contains(_dockAnchor)) _dockAnchor = keepSide;
            _ctx.Gate.Commit(preview);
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
            if (_ctx.Tray == null) return;
            foreach (var m in _models)
            {
                if (m.IsHeld || m.Docked) continue;
                if (_ctx.Tray.IsLost(m.Centroid()))
                    m.transform.position += _ctx.Tray.NextSlot() - m.Centroid();
            }
        }
    }
}
