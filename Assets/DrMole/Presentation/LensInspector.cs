using System.Collections.Generic;
using System.Text;
using DrMole.Domain;
using TMPro;
using UnityEngine;

namespace DrMole.Presentation
{
    // F06: model-derived overlays on a live workspace model, seen only through the Why Lens (reveal materials),
    // plus a readable info card on the lens. Nothing here has a collider, so grip and joins are unaffected,
    // and nothing writes to the graph.
    public sealed class LensInspector
    {
        // Donor H to acceptor within this distance (angstroms, display pose) get a dotted hint.
        const float HintRangeAngstrom = 3.0f;
        const int MaxHints = 6;
        const int MaxCenters = 4;

        readonly LabContext _ctx;
        readonly TextMeshPro _card;
        readonly List<GameObject> _overlay = new List<GameObject>();
        ModelView _target;
        int _revision = -1;
        bool _settled;
        Vector3 _otherSignature;

        public ModelView Target => _target;
        public string CardText => _card.gameObject.activeSelf ? _card.text : "";
        public int LonePairLobes { get; private set; }
        public int PolarityArrows { get; private set; }
        public int HydrogenBondHints { get; private set; }

        public LensInspector(LabContext ctx, Transform lens, Vector3 cardLocal)
        {
            _ctx = ctx;
            _card = Shapes.Label("Lens Card", lens, cardLocal, "", 0.07f, 0.2f, TextAlignmentOptions.TopLeft);
            _card.rectTransform.sizeDelta = new Vector2(0.2f, 0.16f);
            _card.gameObject.SetActive(false);
        }

        // Inspect a model (null hides). Rebuilds when the model, its graph revision, its settled state or the
        // neighboring models change; otherwise the overlay follows its atoms.
        public void Show(ModelView model)
        {
            var workspace = _ctx.Workspace;
            if (model == null || workspace == null)
            {
                Clear();
                _target = null;
                _card.gameObject.SetActive(false);
                return;
            }
            int revision = _ctx.Editor.Current.Revision;
            bool settled = workspace.IsSettled(model);
            var others = OthersSignature(model);
            if (model == _target && revision == _revision && settled == _settled && others == _otherSignature) return;
            _target = model;
            _revision = revision;
            _settled = settled;
            _otherSignature = others;
            Rebuild(model, settled);
        }

        void Clear()
        {
            foreach (var go in _overlay) if (go != null) Object.Destroy(go);
            _overlay.Clear();
            LonePairLobes = PolarityArrows = HydrogenBondHints = 0;
        }

        void Rebuild(ModelView model, bool settled)
        {
            Clear();
            var ws = _ctx.Editor.Current;
            var component = ws.ComponentOf(model.Atoms[0].AtomId);
            var pose = _ctx.Workspace.PoseOf(model);
            var inspection = ModelInspection.Inspect(component, pose, _ctx.Content.Electronegativity, _ctx.Content.Geometry, settled);
            var recognition = _ctx.Content.Catalog.Recognize(component);

            string title = recognition.Status == RecognitionStatus.Recognized
                ? recognition.Compound.DisplayName + " · " + component.Formula()
                : component.Atoms.Count == 1 ? component.Atoms[0].Element.ToString() : "Unnamed · " + component.Formula();
            var reference = recognition.Status == RecognitionStatus.Recognized && !recognition.Compound.Conformer.IsIllustration
                ? recognition.Compound : null;
            _card.text = InspectionCard.Text(title, component, inspection, settled ? pose : null,
                reference?.Conformer.Positions, recognition.AtomMapping, reference == null ? null : string.Join(", ", reference.SourceRefs));
            _card.gameObject.SetActive(true);

            // Shape-dependent overlays wait for a settled pose, so they never point the wrong way mid-solve.
            if (!settled) return;
            var views = new Dictionary<string, AtomView>();
            foreach (var a in model.Atoms) views[a.AtomId] = a;

            var lobe = _ctx.Theme.Reveal("lone pair", new Color(0.72f, 0.5f, 1f));
            foreach (var pair in inspection.LonePairDirections)
            {
                if (!views.TryGetValue(pair.Key, out var atom)) continue;
                float r = LabMetrics.AtomRadius(component.FindAtom(pair.Key).Element);
                foreach (var d in pair.Value)
                {
                    var dir = model.transform.TransformDirection(new Vector3((float)d.X, (float)d.Y, (float)d.Z)).normalized;
                    var go = Shapes.Primitive(PrimitiveType.Sphere, "Lone Pair", atom.transform, Vector3.zero, Vector3.one, lobe);
                    go.transform.position = atom.transform.position + dir * (r + 0.012f);
                    go.transform.rotation = Quaternion.FromToRotation(Vector3.up, dir);
                    SetWorldScale(go.transform, new Vector3(0.012f, 0.022f, 0.012f));
                    _overlay.Add(go);
                    LonePairLobes++;
                }
            }

            // Polar bonds: a short bar beside the bond with a bead at the more electronegative (delta-minus) end.
            var arrow = _ctx.Theme.Reveal("polar bond", new Color(1f, 0.62f, 0.2f));
            foreach (var b in inspection.Bonds)
            {
                if (b.Polarity != BondPolarity.Polar) continue;
                var bond = component.FindBond(b.BondId);
                if (!views.TryGetValue(b.NegativeEnd, out var negative) || !views.TryGetValue(bond.Other(b.NegativeEnd), out var positive)) continue;
                Vector3 from = positive.transform.position, to = negative.transform.position;
                var side = Vector3.Cross(to - from, model.transform.up);
                if (side.sqrMagnitude < 1e-8f) side = Vector3.Cross(to - from, model.transform.right);
                side = side.normalized * 0.012f;
                var a = Vector3.Lerp(from, to, 0.3f) + side;
                var c = Vector3.Lerp(from, to, 0.7f) + side;
                var bar = Shapes.Primitive(PrimitiveType.Cylinder, "Polarity", model.transform, Vector3.zero, Vector3.one, arrow);
                Shapes.Span(bar.transform, a, c, 0.002f);
                var head = Shapes.Primitive(PrimitiveType.Sphere, "Polarity Head", bar.transform.parent, Vector3.zero, Vector3.one, arrow);
                head.transform.position = c;
                SetWorldScale(head.transform, Vector3.one * 0.008f);
                _overlay.Add(bar);
                _overlay.Add(head);
                PolarityArrows++;
            }

            AddHydrogenBondHints(model, component, inspection, views);
        }

        // Dotted hints between a donor H of this model and an acceptor of another nearby model, or the reverse.
        // Hints only illustrate eligibility; they never join, move or hold anything.
        void AddHydrogenBondHints(ModelView model, MolecularGraph component, Inspection inspection, Dictionary<string, AtomView> views)
        {
            var dots = _ctx.Theme.Reveal("hydrogen bond", new Color(0.35f, 0.9f, 1f));
            float range = HintRangeAngstrom * LabMetrics.MetersPerAngstrom * model.transform.lossyScale.x;
            var ws = _ctx.Editor.Current;
            foreach (var other in _ctx.Workspace.Models)
            {
                if (other == model || other.Atoms.Count == 0 || HydrogenBondHints >= MaxHints) continue;
                var otherGraph = ws.ComponentOf(other.Atoms[0].AtomId);
                var otherInspection = ModelInspection.Inspect(otherGraph, _ctx.Workspace.PoseOf(other), _ctx.Content.Electronegativity,
                    _ctx.Content.Geometry, _ctx.Workspace.IsSettled(other));
                var otherViews = new Dictionary<string, AtomView>();
                foreach (var a in other.Atoms) otherViews[a.AtomId] = a;
                Hints(inspection.HydrogenBondDonors, views, otherInspection.HydrogenBondAcceptors, otherViews, range, dots);
                Hints(otherInspection.HydrogenBondDonors, otherViews, inspection.HydrogenBondAcceptors, views, range, dots);
            }
        }

        void Hints(List<string> donors, Dictionary<string, AtomView> donorViews, List<string> acceptors,
            Dictionary<string, AtomView> acceptorViews, float range, Material dots)
        {
            foreach (var h in donors)
                foreach (var acc in acceptors)
                {
                    if (HydrogenBondHints >= MaxHints) return;
                    if (!donorViews.TryGetValue(h, out var hv) || !acceptorViews.TryGetValue(acc, out var av)) continue;
                    Vector3 a = hv.transform.position, b = av.transform.position;
                    if (Vector3.Distance(a, b) > range) continue;
                    var root = Shapes.Empty("Hydrogen Bond Hint", _target.transform);
                    for (int i = 1; i <= 5; i++)
                    {
                        var dot = Shapes.Primitive(PrimitiveType.Sphere, "Dot", root.transform, Vector3.zero, Vector3.one, dots);
                        dot.transform.position = Vector3.Lerp(a, b, i / 6f);
                        SetWorldScale(dot.transform, Vector3.one * 0.005f);
                    }
                    _overlay.Add(root);
                    HydrogenBondHints++;
                }
        }

        // Positions of the other models' centroids, so moving a neighbor into range refreshes the hints.
        Vector3 OthersSignature(ModelView model)
        {
            var sum = Vector3.zero;
            int i = 1;
            foreach (var other in _ctx.Workspace.Models)
                if (other != model) sum += other.Centroid() * i++;
            // Quantized so hand tremor does not rebuild every frame.
            return new Vector3(Mathf.Round(sum.x * 50f), Mathf.Round(sum.y * 50f), Mathf.Round(sum.z * 50f));
        }

        static void SetWorldScale(Transform t, Vector3 world)
        {
            var parent = t.parent != null ? t.parent.lossyScale : Vector3.one;
            t.localScale = new Vector3(world.x / parent.x, world.y / parent.y, world.z / parent.z);
        }
    }

    // Text for the lens card and inspection copies. Estimates, reference measurements and illustrations are
    // labeled apart (FEATURES F06); unknowns say why instead of showing a number.
    public static class InspectionCard
    {
        public static string Text(string title, MolecularGraph graph, Inspection inspection,
            IReadOnlyDictionary<string, Vec3> estimate, IReadOnlyDictionary<string, Vec3> reference,
            IReadOnlyDictionary<string, string> toReference, string referenceSources)
        {
            var sb = new StringBuilder();
            sb.Append("<b>").Append(title).Append("</b>\n");
            int shown = 0;
            foreach (var center in inspection.Centers)
            {
                if (shown++ == MaxCenters) { sb.Append("...\n"); break; }
                var element = graph.FindAtom(center.AtomId).Element;
                sb.Append(element).Append(": ").Append(ShapeName(center.Shape));
                if (center.Support == GeometrySupport.Approximate) sb.Append(" (approximate)");
                if (center.LonePairs > 0) sb.Append(", ").Append(center.LonePairs).Append(center.LonePairs == 1 ? " lone pair" : " lone pairs");
                sb.Append('\n');
                foreach (var group in AngleGroups(graph, center))
                {
                    sb.Append("  ").Append(group.label).Append(' ');
                    if (estimate != null) sb.Append("est. ").Append(Average(estimate, group.pairs, center.AtomId, null)).Append('°');
                    else if (reference == null) sb.Append("settling...");
                    if (reference != null)
                    {
                        var r = Average(reference, group.pairs, center.AtomId, toReference);
                        if (r != null) sb.Append(estimate != null ? " · " : "").Append("ref. ").Append(r).Append('°');
                    }
                    sb.Append('\n');
                }
            }

            sb.Append("Polarity: ");
            switch (inspection.Polarity)
            {
                case MolecularPolarity.Polar: sb.Append("polar"); break;
                case MolecularPolarity.Nonpolar: sb.Append("nonpolar"); break;
                default: sb.Append("not estimated (").Append(inspection.PolarityReason.TrimEnd('.')).Append(')'); break;
            }
            sb.Append('\n');

            var attractions = new List<string>();
            if (inspection.Dispersion) attractions.Add("dispersion");
            if (inspection.DipoleDipole) attractions.Add("dipole-dipole");
            bool donor = inspection.HydrogenBondDonors.Count > 0, acceptor = inspection.HydrogenBondAcceptors.Count > 0;
            if (donor && acceptor) attractions.Add("hydrogen bonds (donor H and acceptor)");
            else if (acceptor) attractions.Add("accepts hydrogen bonds");
            else if (donor) attractions.Add("donates hydrogen bonds");
            if (attractions.Count > 0) sb.Append("Attractions: ").Append(string.Join(", ", attractions)).Append('\n');

            sb.Append("<size=70%>");
            if (estimate != null) sb.Append("est. = this model's estimated shape. ");
            if (reference != null) sb.Append("ref. = measured reference geometry (").Append(referenceSources).Append("). ");
            sb.Append("Polarity is a qualitative estimate from electronegativity and shape; weak polarity can be missed. ")
                .Append("Lobes, bars and dots are illustrations.</size>");
            return sb.ToString();
        }

        const int MaxCenters = 4;

        static string ShapeName(ShapeClass shape)
        {
            switch (shape)
            {
                case ShapeClass.Linear: return "linear";
                case ShapeClass.TrigonalPlanar: return "trigonal planar";
                case ShapeClass.Bent: return "bent";
                case ShapeClass.Tetrahedral: return "tetrahedral";
                case ShapeClass.TrigonalPyramidal: return "trigonal pyramidal";
                default: return "shape not modeled";
            }
        }

        // Angles grouped by the neighbor elements, e.g. "H-O-H", in a stable order.
        static List<(string label, List<(string a, string b)> pairs)> AngleGroups(MolecularGraph graph, Inspection.Center center)
        {
            var groups = new SortedDictionary<string, List<(string, string)>>(System.StringComparer.Ordinal);
            var x = graph.FindAtom(center.AtomId).Element.ToString();
            foreach (var (a, b, _) in center.Angles)
            {
                string ea = graph.FindAtom(a).Element.ToString(), eb = graph.FindAtom(b).Element.ToString();
                if (string.CompareOrdinal(ea, eb) > 0) { var t = ea; ea = eb; eb = t; }
                var label = ea + "–" + x + "–" + eb;
                if (!groups.TryGetValue(label, out var list)) groups[label] = list = new List<(string, string)>();
                list.Add((a, b));
            }
            var result = new List<(string, List<(string, string)>)>();
            foreach (var g in groups) result.Add((g.Key, g.Value));
            return result;
        }

        static string Average(IReadOnlyDictionary<string, Vec3> pose, List<(string a, string b)> pairs, string center,
            IReadOnlyDictionary<string, string> map)
        {
            string M(string id) => map == null ? id : map.TryGetValue(id, out var m) ? m : null;
            double sum = 0;
            int n = 0;
            foreach (var (a, b) in pairs)
            {
                var angle = ModelInspection.Angle(pose, M(a) ?? "", M(center) ?? "", M(b) ?? "");
                if (double.IsNaN(angle)) continue;
                sum += angle;
                n++;
            }
            return n == 0 ? null : (sum / n).ToString("0.0");
        }
    }
}
