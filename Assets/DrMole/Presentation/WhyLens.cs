using DrMole.Application;
using DrMole.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace DrMole.Presentation
{
    // F06: dockable lens that reveals representative molecules through a stencil mask.
    // Pinching the highlighted molecule creates one enlarged read-only copy, tethered to the lens.
    // Held near any workspace model (named or not) it shows that model's overlays and an info card (LensInspector).
    public sealed class WhyLens : MonoBehaviour
    {
        const float DiscDiameter = 0.12f;
        const float RevealRange = 0.3f;
        const float DockSnapRange = 0.12f;
        const float ReturnRange = 0.1f;
        const float InspectRange = 0.25f;

        LabContext _ctx;
        ThermalChamber _chamber;
        Transform _dock;
        Transform _disc;
        XRGrabInteractable _grab;
        InspectionCopy _copy;
        LineRenderer _tether;
        LineRenderer _targetRing;
        TextMeshPro _targetLabel;
        bool _redockPending;
        bool _releaseCanceled;
        IXRSelectInteractor _releaseOwner;
        double _selectTime;
        int _selectSpaceRevision;
        bool _docked;
        LensInspector _inspector;

        public static WhyLens Create(LabContext ctx, Transform parent, ThermalChamber chamber)
        {
            var dock = Shapes.Empty("Lens Dock", parent).transform;
            var stand = Shapes.Primitive(PrimitiveType.Cube, "Dock Stand", dock, new Vector3(0, 0.005f, 0), new Vector3(0.1f, 0.01f, 0.06f), ctx.Theme.enamel, keepCollider: true);
            stand.GetComponent<MeshRenderer>().enabled = false;
            ChemistryToolAssets.Create("LensDock", dock);
            Tooltip.Add(stand, chamber != null
                ? "<b>Why Lens</b>\nHold the lens near a model or the chamber to see why it is shaped and behaves the way it does."
                : "<b>Why Lens</b>\nHold the lens near a model to see why it is shaped and behaves the way it does.");

            var go = Shapes.Empty("Why Lens", ctx.LabRoot);
            go.SetActive(false);
            var lens = go.AddComponent<WhyLens>();
            lens._ctx = ctx;
            lens._chamber = chamber;
            lens._dock = dock;

            // Lens faces the user along local -Z; the handle hangs below.
            var rim = Shapes.Primitive(PrimitiveType.Cylinder, "Rim", go.transform, Vector3.zero,
                new Vector3(DiscDiameter + 0.012f, 0.004f, DiscDiameter + 0.012f), ctx.Theme.trim);
            rim.transform.localRotation = Quaternion.Euler(-90f, 0, 0);
            lens._disc = Shapes.Primitive(PrimitiveType.Cylinder, "Mask", go.transform, Vector3.zero,
                new Vector3(DiscDiameter, 0.005f, DiscDiameter), ctx.Theme.lensMask).transform;
            lens._disc.localRotation = Quaternion.Euler(-90f, 0, 0);
            var handle = Shapes.Primitive(PrimitiveType.Capsule, "Handle", go.transform, new Vector3(0, -0.1f, 0),
                new Vector3(0.025f, 0.04f, 0.025f), ctx.Theme.trim, keepCollider: true);
            rim.GetComponent<MeshRenderer>().enabled = false;
            handle.GetComponent<MeshRenderer>().enabled = false;
            ChemistryToolAssets.Create("WhyLens", go.transform);
            var grabCollider = go.AddComponent<SphereCollider>();
            grabCollider.radius = DiscDiameter / 2f;

            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            lens._grab = go.AddComponent<XRGrabInteractable>();
            lens._grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            lens._grab.throwOnDetach = false;
            lens._grab.useDynamicAttach = true;
            lens._grab.colliders.Add(handle.GetComponent<Collider>());
            lens._grab.colliders.Add(grabCollider);
            lens._grab.selectEntered.AddListener(args =>
            {
                lens._docked = false;
                lens._redockPending = false;
                lens._selectTime = ctx.Tracking.Now;
                lens._selectSpaceRevision = ctx.Gate.SpaceRevision;
                ctx.Trash?.BeginTool(ctx.Toolkit?.Get(ToolId.WhyLens), lens._grab, handle.transform, args.interactorObject);
            });
            lens._grab.selectExited.AddListener(args =>
            {
                lens._releaseCanceled = args.isCanceled;
                lens._releaseOwner = args.interactorObject;
                lens._redockPending = true;
                ctx.Trash?.DeferToolRelease(lens._grab);
            });

            lens._tether = go.AddComponent<LineRenderer>();
            lens._tether.sharedMaterial = ctx.Theme.tether;
            lens._tether.startWidth = lens._tether.endWidth = 0.003f;
            lens._tether.positionCount = 2;
            lens._tether.enabled = false;

            lens._inspector = new LensInspector(ctx, go.transform, new Vector3(DiscDiameter / 2f + .22f, .02f, 0));
            lens._targetLabel = Shapes.Label("Inspection Target", go.transform, new Vector3(0, .105f, 0), "", .065f, .24f);
            Shapes.Fit(lens._targetLabel, new Vector2(.24f, .055f));
            lens._targetRing = Shapes.Empty("Inspection Target Ring", go.transform).AddComponent<LineRenderer>();
            lens._targetRing.sharedMaterial = ctx.Theme.tether;
            lens._targetRing.startWidth = lens._targetRing.endWidth = .0025f;
            lens._targetRing.loop = true;
            lens._targetRing.positionCount = 32;
            lens._targetRing.enabled = false;

            go.SetActive(true);
            lens.Redock(force: true);

            if (chamber != null) chamber.Field.RepresentativeHandle.selectEntered.AddListener(_ => lens.Pluck());
            return lens;
        }

        public Transform Dock => _dock;
        public LensInspector Inspector => _inspector;
        public bool InspectingSample { get; private set; }

        // Putting the lens away: any inspection copy goes back and the lens returns to its dock.
        public void Stow() => Redock(force: true);

        void Update()
        {
            if (_redockPending && !_grab.isSelected)
            {
                _redockPending = false;
                bool canceled = _releaseCanceled || _ctx.Tracking.LostSince(_selectTime)
                    || _selectSpaceRevision != _ctx.Gate.SpaceRevision;
                if (_ctx.Trash?.ReleaseTool(_ctx.Toolkit?.Get(ToolId.WhyLens), _grab, _releaseOwner, canceled) == true) return;
                _releaseOwner = null;
                if (!canceled) Redock(force: false);
            }
            // A docked lens follows its dock when the dock is carried or rests on a moving bench.
            if (_docked && !_grab.isSelected) SnapToDock();

            // The nearer eligible subject owns inspection. The ring and label identify that choice.
            var model = !_docked && _copy == null ? _ctx.Workspace?.ModelNear(_disc.position, InspectRange) : null;
            float chamberDistance = _chamber != null ? Vector3.Distance(_disc.position, _chamber.Center) : float.MaxValue;
            InspectingSample = _chamber != null && _copy == null && _chamber.isActiveAndEnabled && _chamber.Sample != null
                && chamberDistance < RevealRange && (model == null || chamberDistance < Vector3.Distance(_disc.position, model.Centroid()));
            if (_chamber != null)
            {
                var handle = _chamber.Field.RepresentativeHandle;
                if (handle != null) handle.enabled = InspectingSample;
                _chamber.Field.Revealing = InspectingSample;
            }
            _inspector.Show(InspectingSample ? null : model);
            UpdateTargetMarker(model);
            if (_grab.isSelected && _inspector.Target != null) _ctx.Guide?.NotifyModelInspected();

            if (_copy != null)
            {
                _tether.enabled = true;
                _tether.SetPosition(0, _disc.position);
                _tether.SetPosition(1, _copy.transform.position);
                if (_copy.ReadyToReturn && Vector3.Distance(_copy.transform.position, _disc.position) < ReturnRange) ReturnCopy();
            }
            else
            {
                _tether.enabled = false;
            }
        }

        void UpdateTargetMarker(ModelView model)
        {
            bool selected = InspectingSample || model != null;
            _targetRing.enabled = selected;
            _targetLabel.gameObject.SetActive(selected);
            if (!selected) return;
            Vector3 center;
            float radius;
            if (InspectingSample)
            {
                center = _chamber.Center;
                radius = ThermalChamber.Radius + .015f;
                var compound = _ctx.Content.Catalog.Find(_chamber.Sample.CompoundId);
                _targetLabel.text = (compound?.DisplayName ?? _chamber.Sample.CompoundId) + " sample\n" + LabInput.Pick("Pinch the highlighted particle", "Grip the highlighted particle");
            }
            else
            {
                center = model.Centroid();
                radius = .04f;
                foreach (var atom in model.Atoms) radius = Mathf.Max(radius, Vector3.Distance(center, atom.transform.position) + .025f);
                _targetLabel.text = "Inspecting model";
            }
            for (int i = 0; i < _targetRing.positionCount; i++)
            {
                float angle = i * Mathf.PI * 2f / _targetRing.positionCount;
                _targetRing.SetPosition(i, center + (transform.right * Mathf.Cos(angle) + transform.up * Mathf.Sin(angle)) * radius);
            }
        }

        void Redock(bool force)
        {
            if (force || Vector3.Distance(transform.position, DockPosePoint) < DockSnapRange)
            {
                _docked = true;
                SnapToDock();
                if (_copy != null) ReturnCopy();
            }
        }

        // The handle extends 14 cm below the disc: a 15 cm rest height leaves 1 cm above the bench.
        Vector3 DockPosePoint => _dock.position + _dock.up * 0.15f;
        void SnapToDock() => transform.SetPositionAndRotation(DockPosePoint, _dock.rotation);

        void Pluck()
        {
            if (_copy != null || !InspectingSample || _chamber == null) return;
            var compound = _ctx.Content.Catalog.Find(_chamber.Sample?.CompoundId ?? "");
            if (compound == null) return;
            var spawn = _disc.position + _disc.up * -0.05f + Vector3.up * 0.12f;
            _copy = InspectionCopy.Create(_ctx, compound, spawn, transform.rotation);
            _ctx.Guide.NotifyLensInspected();
            _ctx.Experiments?.NotifyLensInspected();
        }

        void ReturnCopy()
        {
            if (_copy == null) return;
            Destroy(_copy.gameObject);
            _copy = null;
        }

        void OnEnable()
        {
            _redockPending = false;
            _releaseOwner = null;
        }

        void OnDisable()
        {
            _ctx?.Trash?.Cancel(_grab);
            _redockPending = false;
            _releaseOwner = null;
            _inspector?.Show(null);
            if (_chamber != null)
            {
                _chamber.Field.Revealing = false;
                _chamber.Field.RepresentativeHandle.enabled = false;
            }
            InspectingSample = false;
        }

        void OnDestroy() => _inspector?.Dispose();
    }

    // Enlarged, read-only inspection copy. Not in the workspace: it can never change inventory.
    public sealed class InspectionCopy : MonoBehaviour
    {
        XRGrabInteractable _grab;
        float _spawnTime;

        // Avoid returning the instant it spawns beside the lens.
        public bool ReadyToReturn => Time.time - _spawnTime > 1f && !_grab.isSelected;

        public static InspectionCopy Create(LabContext ctx, CompoundDefinition compound, Vector3 position, Quaternion rotation)
        {
            var go = new GameObject("Inspection Copy");
            go.SetActive(false);
            go.transform.SetParent(ctx.LabRoot, true);
            go.transform.SetPositionAndRotation(position, rotation);
            var copy = go.AddComponent<InspectionCopy>();
            copy._spawnTime = Time.time;

            const float scale = 0.09f; // meters per angstrom; enlarged, illustrative
            var center = Vector3.zero;
            foreach (var p in compound.Conformer.Positions.Values) center += new Vector3((float)p.X, (float)p.Y, (float)p.Z);
            center /= compound.Conformer.Positions.Count;
            Vector3 Local(string id)
            {
                var p = compound.Conformer.Positions[id];
                return (new Vector3((float)p.X, (float)p.Y, (float)p.Z) - center) * scale;
            }

            foreach (var atom in compound.Graph.Atoms)
            {
                float r = LabMetrics.AtomRadius(atom.Element) * 0.8f;
                Shapes.Primitive(PrimitiveType.Sphere, atom.Element.ToString(), go.transform, Local(atom.Id), Vector3.one * r * 2f, ctx.Theme.Atom(atom.Element));
                Shapes.Label("Label " + atom.Id, go.transform, Local(atom.Id) + new Vector3(0, 0, -0.03f), SampleStructure.AtomLabel(atom), 0.14f, 0.05f);
            }
            foreach (var bond in compound.Graph.Bonds)
                SampleStructure.DrawBond(go.transform, bond, Local(bond.AtomA), Local(bond.AtomB), ctx.Theme.Connection, .006f);
            var bubble = Shapes.Primitive(PrimitiveType.Sphere, "Bubble", go.transform, Vector3.zero, Vector3.one * 0.2f, ctx.Theme.glass, keepCollider: true);
            var inspection = ModelInspection.Inspect(compound.Graph, compound.Conformer.Positions, ctx.Content.Electronegativity, ctx.Content.Geometry, true);
            string summary = InspectionCard.Summary(compound.DisplayName, compound.Graph, inspection);
            string details = Describe(ctx, compound);
            float modelBottom = -.1f;
            foreach (var atom in compound.Graph.Atoms)
                modelBottom = Mathf.Min(modelBottom, Local(atom.Id).y - LabMetrics.AtomRadius(atom.Element) * .8f);
            var info = Shapes.Label("Info", go.transform, new Vector3(0, modelBottom - .12f, 0), summary, .085f, .28f);
            var pages = InspectionPages.Attach(info, "Inspection Copy Details", ctx.Theme);
            var detailsButton = pages.ToggleButton;
            bool showingDetails = false;
            detailsButton.Pressed += () =>
            {
                showingDetails = !showingDetails;
                pages.SetContent(showingDetails ? details : summary, resetPage: true);
                detailsButton.Text = showingDetails ? "Summary" : "Details";
            };

            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            copy._grab = go.AddComponent<XRGrabInteractable>();
            copy._grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            copy._grab.throwOnDetach = false;
            copy._grab.useDynamicAttach = true;
            copy._grab.colliders.Add(bubble.GetComponent<Collider>());
            go.SetActive(true);
            return copy;
        }

        static string Describe(LabContext ctx, CompoundDefinition compound)
        {
            var conformer = compound.Conformer.Positions;
            var inspection = ModelInspection.Inspect(compound.Graph, conformer, ctx.Content.Electronegativity, ctx.Content.Geometry, true);
            var card = InspectionCard.Text(compound.DisplayName + " (read-only copy)", compound.Graph, inspection, null,
                compound.Conformer.IsIllustration ? null : conformer, null, string.Join(", ", compound.SourceRefs), electrons:
                ElectronLedger.Build(compound.Graph, ctx.Content.Electronegativity, ctx.Content.Geometry.PolarBondDifference));
            return card + (compound.Conformer.IsIllustration
                ? "\n<size=70%>One formula unit, enlarged. Bring back to the lens to return.</size>"
                : "\n<size=70%>One representative molecule, enlarged. Bring back to the lens to return.</size>");
        }
    }
}
