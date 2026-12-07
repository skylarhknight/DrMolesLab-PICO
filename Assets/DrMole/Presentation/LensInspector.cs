using System.Collections.Generic;
using System.Text;
using DrMole.Application;
using DrMole.Domain;
using TMPro;
using UnityEngine;

namespace DrMole.Presentation
{
    // F06: model-derived overlays on a live workspace model, seen only through the Why Lens (reveal materials),
    // plus a readable info card on the lens. The overlays have no colliders and never write to the graph.
    public sealed class LensInspector
    {
        const int MaxHints = 6;
        const int MaxCenters = 4;

        readonly LabContext _ctx;
        readonly TextMeshPro _card;
        readonly PokeButton _detailsButton;
        readonly InspectionPages _pages;
        readonly Dictionary<string, List<GameObject>> _overlay = new Dictionary<string, List<GameObject>>();
        readonly Dictionary<string, int> _used = new Dictionary<string, int>();
        readonly List<(AtomView atom, Vector3 position)> _pose = new List<(AtomView, Vector3)>();
        ModelView _target;
        int _revision = -1;
        bool _settled;
        bool _showDetails;
        string _summary = "";
        string _details = "";

        public ModelView Target => _target;
        public string CardText => _card.gameObject.activeSelf ? _card.text : "";
        public string DetailsText => _details;
        public bool ShowingDetails => _showDetails;
        public int LonePairLobes { get; private set; }
        public int PolarityArrows { get; private set; }
        public int HydrogenBondHints { get; private set; }
        // Estimated geometry of the closest qualifying hint, for the card; null when there is none.
        string _bestHint;
        double _bestDistance;

        public LensInspector(LabContext ctx, Transform lens, Vector3 cardLocal)
        {
            _ctx = ctx;
            _card = Shapes.Label("Lens Card", lens, cardLocal, "", .085f, .28f, TextAlignmentOptions.TopLeft);
            _pages = InspectionPages.Attach(_card, "Lens Details", ctx.Theme);
            _card.gameObject.SetActive(false);
            _detailsButton = _pages.ToggleButton;
            _detailsButton.Pressed += () => ShowDetails(!_showDetails);
            _detailsButton.gameObject.SetActive(false);
        }

        public void ShowDetails(bool show)
        {
            bool changed = _showDetails != show;
            _showDetails = show;
            _pages.SetContent(show ? _details : _summary, changed);
            _detailsButton.Text = show ? "Summary" : "Details";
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
                _pose.Clear();
                _summary = _details = "";
                _card.gameObject.SetActive(false);
                _detailsButton.gameObject.SetActive(false);
                return;
            }
            int revision = _ctx.Editor.Current.Revision;
            bool settled = workspace.IsSettled(model);
            if (model == _target && revision == _revision && settled == _settled && PoseUnchanged()) return;
            if (model != _target)
            {
                _showDetails = false;
                _pages.ShowPage(1);
            }
            _target = model;
            _revision = revision;
            _settled = settled;
            Rebuild(model, settled);
            _pose.Clear();
            foreach (var other in _ctx.Workspace.Models)
                foreach (var atom in other.Atoms) _pose.Add((atom, atom.transform.position));
        }

        void Clear()
        {
            foreach (var pool in _overlay.Values)
                foreach (var go in pool) if (go != null) go.SetActive(false);
            _used.Clear();
            LonePairLobes = PolarityArrows = HydrogenBondHints = 0;
        }

        public void Dispose()
        {
            foreach (var pool in _overlay.Values)
                foreach (var go in pool) if (go != null) Object.Destroy(go);
            _overlay.Clear();
            _used.Clear();
        }

        GameObject Overlay(string name, PrimitiveType type, Transform parent, Material material)
        {
            if (!_overlay.TryGetValue(name, out var pool)) _overlay[name] = pool = new List<GameObject>();
            _used.TryGetValue(name, out int index);
            if (index == pool.Count) pool.Add(null);
            var go = pool[index];
            if (go == null) pool[index] = go = Shapes.Primitive(type, name, parent, Vector3.zero, Vector3.one, material);
            else
            {
                go.transform.SetParent(parent, false);
                go.GetComponent<Renderer>().sharedMaterial = material;
                go.SetActive(true);
            }
            _used[name] = index + 1;
            return go;
        }

        void Rebuild(ModelView model, bool settled)
        {
            Clear();
            var ws = _ctx.Editor.Current;
            var component = ws.ComponentOf(model.Atoms[0].AtomId);
            var pose = _ctx.Workspace.PoseOf(model);
            var inspection = ModelInspection.Inspect(component, pose, _ctx.Content.Electronegativity, _ctx.Content.Geometry, settled);
            var recognition = _ctx.Content.Catalog.Recognize(component);

            var systematic = recognition.Status == RecognitionStatus.Recognized ? null
                : Nomenclature.Name(component, e => _ctx.Content.Card(e)?.Name ?? e.ToString());
            string title = recognition.Status == RecognitionStatus.Recognized
                ? recognition.Compound.DisplayName + " · " + component.Formula()
                : component.Atoms.Count == 1 ? component.Atoms[0].Element.ToString()
                : systematic?.Name != null ? systematic.Name + " · " + component.Formula() + "\n<size=70%>Named by rule (C14/C15); no catalog data.</size>"
                : "Unnamed · " + component.Formula() + (systematic?.Suggestion != null ? "\n<size=70%>" + systematic.Suggestion + "</size>" : "");
            var reference = recognition.Status == RecognitionStatus.Recognized && !recognition.Compound.Conformer.IsIllustration
                ? recognition.Compound : null;
            var views = new Dictionary<string, AtomView>();
            foreach (var a in model.Atoms) views[a.AtomId] = a;
            _bestHint = null;
            // Shape-dependent overlays wait for a settled pose, so they never point the wrong way mid-solve.
            if (settled) AddHydrogenBondHints(model, component, inspection, views);
            _details = InspectionCard.Text(title, component, inspection, settled ? pose : null,
                reference?.Conformer.Positions, recognition.AtomMapping,
                recognition.Status == RecognitionStatus.Recognized ? string.Join(", ", recognition.Compound.SourceRefs) : null,
                _bestHint, _ctx.Content.Geometry.HydrogenBondMinAngle,
                ElectronLedger.Build(component, _ctx.Content.Electronegativity, _ctx.Content.Geometry.PolarBondDifference));
            _summary = InspectionCard.Summary(title, component, inspection, _bestHint);
            ShowDetails(_showDetails);
            _card.gameObject.SetActive(true);
            _detailsButton.gameObject.SetActive(true);
            if (!settled) return;

            var lobe = _ctx.Theme.Reveal("lone pair", new Color(0.72f, 0.5f, 1f));
            foreach (var pair in inspection.LonePairDirections)
            {
                if (!views.TryGetValue(pair.Key, out var atom)) continue;
                float r = LabMetrics.AtomRadius(component.FindAtom(pair.Key).Element);
                foreach (var d in pair.Value)
                {
                    var dir = model.transform.TransformDirection(new Vector3((float)d.X, (float)d.Y, (float)d.Z)).normalized;
                    var go = Overlay("Lone Pair", PrimitiveType.Sphere, atom.transform, lobe);
                    go.transform.position = atom.transform.position + dir * (r + 0.012f);
                    go.transform.rotation = Quaternion.FromToRotation(Vector3.up, dir);
                    SetWorldScale(go.transform, new Vector3(0.012f, 0.022f, 0.012f));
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
                var bar = Overlay("Polarity", PrimitiveType.Cylinder, model.transform, arrow);
                Shapes.Span(bar.transform, a, c, 0.002f);
                var head = Overlay("Polarity Head", PrimitiveType.Sphere, model.transform, arrow);
                head.transform.position = c;
                SetWorldScale(head.transform, Vector3.one * 0.008f);
                PolarityArrows++;
            }
        }

        // Dotted hints between a donor H of this model and an acceptor of another model, or the reverse, where the
        // shown geometry meets the hydrogen-bond criteria (ModelInspection.HydrogenBond). Hints only illustrate;
        // they never join, move or hold anything.
        void AddHydrogenBondHints(ModelView model, MolecularGraph component, Inspection inspection, Dictionary<string, AtomView> views)
        {
            var dots = _ctx.Theme.Reveal("hydrogen bond", new Color(0.35f, 0.9f, 1f));
            var ws = _ctx.Editor.Current;
            foreach (var other in _ctx.Workspace.Models)
            {
                if (other == model || other.Atoms.Count == 0 || HydrogenBondHints >= MaxHints) continue;
                var otherGraph = ws.ComponentOf(other.Atoms[0].AtomId);
                var otherInspection = ModelInspection.Inspect(otherGraph, _ctx.Workspace.PoseOf(other), _ctx.Content.Electronegativity,
                    _ctx.Content.Geometry, _ctx.Workspace.IsSettled(other));
                var otherViews = new Dictionary<string, AtomView>();
                foreach (var a in other.Atoms) otherViews[a.AtomId] = a;
                Hints(inspection, views, otherInspection, otherGraph, otherViews, dots);
                Hints(otherInspection, otherViews, inspection, component, views, dots);
            }
        }

        void Hints(Inspection donorSide, Dictionary<string, AtomView> donorViews, Inspection acceptorSide,
            MolecularGraph acceptorGraph, Dictionary<string, AtomView> acceptorViews, Material dots)
        {
            var geometry = _ctx.Content.Geometry;
            foreach (var h in donorSide.HydrogenBondDonors)
                foreach (var acc in acceptorSide.HydrogenBondAcceptors)
                {
                    if (HydrogenBondHints >= MaxHints) return;
                    if (!donorSide.DonorOf.TryGetValue(h, out var d) || !donorViews.TryGetValue(h, out var hv)
                        || !donorViews.TryGetValue(d, out var dv) || !acceptorViews.TryGetValue(acc, out var av)) continue;
                    var element = acceptorGraph.FindAtom(acc).Element;
                    if (!ModelInspection.HydrogenBond(Angstrom(dv), Angstrom(hv), Angstrom(av), element, geometry,
                            out double distance, out double angle)) continue;
                    if (_bestHint == null || distance < _bestDistance)
                    {
                        _bestDistance = distance;
                        _bestHint = $"Hydrogen bond to a neighbor: est. H···{element} {distance:0.0} Å, {angle:0}°";
                    }
                    Vector3 a = hv.transform.position, b = av.transform.position;
                    for (int i = 1; i <= 5; i++)
                    {
                        var dot = Overlay("Hydrogen Bond Hint", PrimitiveType.Sphere, _target.transform, dots);
                        dot.transform.position = Vector3.Lerp(a, b, i / 6f);
                        SetWorldScale(dot.transform, Vector3.one * 0.005f);
                    }
                    HydrogenBondHints++;
                }
        }

        // Atom position in angstroms in the workspace frame shared by all models (display scale).
        static Vec3 Angstrom(AtomView atom)
        {
            var frame = atom.transform.parent != null ? atom.transform.parent.parent : null;
            var p = (frame != null ? frame.InverseTransformPoint(atom.transform.position) : atom.transform.position) / LabMetrics.MetersPerAngstrom;
            return new Vec3(p.x, p.y, p.z);
        }

        // Every relevant atom participates, including the inspected model. Translation, rotation,
        // and conformation changes invalidate the relative-distance explanations.
        bool PoseUnchanged()
        {
            foreach (var entry in _pose)
                if (entry.atom == null || (entry.atom.transform.position - entry.position).sqrMagnitude > .000001f) return false;
            return true;
        }

        static void SetWorldScale(Transform t, Vector3 world)
        {
            var parent = t.parent != null ? t.parent.lossyScale : Vector3.one;
            t.localScale = new Vector3(world.x / parent.x, world.y / parent.y, world.z / parent.z);
        }
    }

    // Both lens views use fixed-size, readable text pages. TMP paginates the translated rich
    // text at the chosen accessibility size, so formulas and source notes stay intact.
    public sealed class InspectionPages : MonoBehaviour
    {
        TextMeshPro _label;
        TextMeshPro _pageLabel;
        PokeButton _previous;
        PokeButton _next;
        string _laidOutText;
        string _language;
        float _fontSize = -1f;
        bool _dirty = true;
        int _displayedPage;
        int _displayedCount;

        public PokeButton ToggleButton { get; private set; }
        public int Page { get; private set; } = 1;
        public int PageCount { get; private set; } = 1;

        // The card turns to face the player (upright), whatever angle the lens or copy is held at.
        void FaceViewer()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var away = transform.position - cam.transform.position;
            if (away.sqrMagnitude < 1e-6f) return;
            var up = Mathf.Abs(Vector3.Dot(away.normalized, Vector3.up)) > .98f ? cam.transform.up : Vector3.up;
            transform.rotation = Quaternion.LookRotation(away, up);
        }

        public static InspectionPages Attach(TextMeshPro label, string toggleName, LabTheme theme)
        {
            var pages = label.gameObject.AddComponent<InspectionPages>();
            pages._label = label;
            label.color = VillageUI.Ink;
            label.alignment = TextAlignmentOptions.TopLeft;
            label.rectTransform.sizeDelta = new Vector2(.28f, .2f);
            label.enableAutoSizing = false;
            label.overflowMode = TextOverflowModes.Page;
            var paper = VillageUI.Primitive(PrimitiveType.Cube, "Inspection Paper", label.transform, new Vector3(0, -.037f, .012f),
                new Vector3(.3f, .3f, .008f), VillageUI.Paper(theme));
            VillageUI.Round(paper, paper.transform.localScale, .055f);
            pages.ToggleButton = VillageUI.Button(toggleName, label.transform, new Vector3(0, -.13f, 0),
                new Vector2(.085f, .03f), "Details", theme);
            pages._previous = VillageUI.Button(toggleName + " Previous Page", label.transform, new Vector3(-.104f, -.13f, 0),
                new Vector2(.072f, .03f), "Back", theme);
            pages._next = VillageUI.Button(toggleName + " Next Page", label.transform, new Vector3(.104f, -.13f, 0),
                new Vector2(.072f, .03f), "Next", theme);
            pages._pageLabel = VillageUI.Label("Inspection Page", label.transform, new Vector3(0, -.167f, 0), "", .06f, .12f);
            Shapes.Fit(pages._pageLabel, new Vector2(.12f, .025f));
            pages._previous.Pressed += () => pages.ShowPage(pages.Page - 1);
            pages._next.Pressed += () => pages.ShowPage(pages.Page + 1);
            pages.UpdateControls();
            return pages;
        }

        public void SetContent(string text, bool resetPage)
        {
            if (_label.text != text)
            {
                _label.text = text;
                _dirty = true;
            }
            if (resetPage) Page = 1;
            Refresh();
        }

        public void ShowPage(int page)
        {
            Refresh();
            Page = Mathf.Clamp(page, 1, PageCount);
            _label.pageToDisplay = Page;
            UpdateControls();
        }

        void OnEnable() => _dirty = true;

        void LateUpdate()
        {
            FaceViewer();
            Refresh();
        }

        void Refresh()
        {
            if (_label == null || !_label.isActiveAndEnabled || _label.font == null) return;
            if (_dirty || _laidOutText != _label.text || _language != LabText.Current || _fontSize != _label.fontSize)
            {
                _label.ForceMeshUpdate();
                PageCount = Mathf.Max(1, _label.textInfo.pageCount);
                Page = Mathf.Clamp(Page, 1, PageCount);
                _laidOutText = _label.text;
                _language = LabText.Current;
                _fontSize = _label.fontSize;
                _dirty = false;
            }
            _label.pageToDisplay = Page;
            UpdateControls();
        }

        void UpdateControls()
        {
            if (_displayedPage == Page && _displayedCount == PageCount) return;
            _displayedPage = Page;
            _displayedCount = PageCount;
            _previous.gameObject.SetActive(Page > 1);
            _next.gameObject.SetActive(Page < PageCount);
            _pageLabel.gameObject.SetActive(PageCount > 1);
            _pageLabel.text = Page + " / " + PageCount;
        }
    }

    // Text for the lens card and inspection copies. Estimates, reference measurements and illustrations are
    // labeled apart (FEATURES F06); unknowns say why instead of showing a number.
    public static class InspectionCard
    {
        public static string Summary(string title, MolecularGraph graph, Inspection inspection, string hydrogenBondHint = null)
        {
            if (graph.HasIonic) return $"<b>{title}</b>\nCharged ions · ionic associations\nThis assembly shows the ion ratio.\nArrangement is illustrative.";
            var text = new StringBuilder("<b>").Append(title).Append("</b>\n");
            text.Append(new ModelSnapshot(graph.Atoms, graph.Bonds).Formula()).Append(" · ").Append(graph.Atoms.Count).Append(graph.Atoms.Count == 1 ? " atom" : " atoms")
                .Append(" · ").Append(graph.Bonds.Count).Append(graph.Bonds.Count == 1 ? " bond" : " bonds").Append('\n');
            int centers = 0;
            foreach (var center in inspection.Centers)
            {
                if (centers++ == 2) break;
                text.Append(graph.FindAtom(center.AtomId).Element).Append(" · ").Append(ShapeName(center.Shape));
                if (center.LonePairs > 0) text.Append(" · ").Append(center.LonePairs).Append(center.LonePairs == 1 ? " lone pair" : " lone pairs");
                text.Append('\n');
            }
            if (inspection.Polarity == MolecularPolarity.Unknown) text.Append("Polarity not estimated. ").Append(inspection.PolarityReason);
            else text.Append(inspection.Polarity == MolecularPolarity.Polar ? "Polar · qualitative estimate" : "Nonpolar · qualitative estimate");
            var attractions = new List<string>();
            if (inspection.Dispersion) attractions.Add("dispersion");
            if (inspection.DipoleDipole) attractions.Add("dipole-dipole");
            if (inspection.HydrogenBondDonors.Count > 0 && inspection.HydrogenBondAcceptors.Count > 0) attractions.Add("hydrogen bonds");
            if (attractions.Count > 0) text.Append("\nAttractions: ").Append(string.Join(", ", attractions));
            if (hydrogenBondHint != null) text.Append('\n').Append(hydrogenBondHint);
            return text.ToString();
        }

        public static string Text(string title, MolecularGraph graph, Inspection inspection,
            IReadOnlyDictionary<string, Vec3> estimate, IReadOnlyDictionary<string, Vec3> reference,
            IReadOnlyDictionary<string, string> toReference, string referenceSources, string hydrogenBondHint = null,
            double hydrogenBondMinAngle = double.NaN, ElectronLedger electrons = null)
        {
            if (graph.HasIonic)
            {
                var ions = new StringBuilder("<b>").Append(title).Append("</b>\n")
                    .Append(string.IsNullOrEmpty(referenceSources) ? "Ionic assembly\n" : "Ionic formula unit\n");
                foreach (var atom in graph.Atoms) ions.Append(SampleStructure.AtomLabel(atom)).Append(' ');
                ions.Append("\nIonic solids contain extended lattices. This view illustrates the ion ratio in your model.")
                    .Append("\nDotted links mark ionic associations. The arrangement is an illustration.");
                if (electrons != null) ions.Append('\n').Append(electrons.Summary());
                if (!string.IsNullOrEmpty(referenceSources)) ions.Append("\nComposition and property sources · ").Append(referenceSources);
                return ions.ToString();
            }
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
            if (hydrogenBondHint != null) sb.Append(hydrogenBondHint).Append('\n');
            if (electrons != null) sb.Append(electrons.Summary()).Append('\n');

            sb.Append("<size=70%>");
            if (estimate != null) sb.Append("est. = this model's estimated shape. ");
            if (reference != null) sb.Append("ref. = measured reference geometry (").Append(referenceSources).Append("). ");
            sb.Append("Polarity is a qualitative estimate from electronegativity and shape; weak polarity can be missed. ")
                .Append("Lobes, bars and dots are illustrations");
            if (electrons != null) sb.Append("; electron counts are Lewis bookkeeping (C02), not a computed density");
            if (!double.IsNaN(hydrogenBondMinAngle))
                sb.Append("; dots join H and an N/O/F acceptor closer than their van der Waals radii (C12) at ")
                    .Append(hydrogenBondMinAngle.ToString("0")).Append("° or more (C13)");
            sb.Append(".</size>");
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
                case ShapeClass.TrigonalBipyramidal: return "trigonal bipyramidal";
                case ShapeClass.Seesaw: return "seesaw";
                case ShapeClass.TShaped: return "T-shaped";
                case ShapeClass.Octahedral: return "octahedral";
                case ShapeClass.SquarePyramidal: return "square pyramidal";
                case ShapeClass.SquarePlanar: return "square planar";
                case ShapeClass.PentagonalBipyramidal: return "pentagonal bipyramidal";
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
