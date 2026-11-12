using System.Collections.Generic;
using DrMole.Application;
using DrMole.Domain;
using TMPro;
using UnityEngine;

namespace DrMole.Presentation
{
    // F07: side-by-side structures. Slots A and B each choose any catalog compound (arrows), Isomers steps through
    // catalog pairs with the same formula (ethanol and dimethyl ether first, CHEM04), and Mirror sets a workspace model
    // with a fixed stereocenter beside its mirror image. Load places the editable models and makes a separate
    // reference-condition sample from each catalog model; the stand states how the two relate.
    public sealed class ComparisonStand : MonoBehaviour
    {
        const string Preset = "room";
        static readonly string[] DefaultIds = { "ethanol", "dimethyl-ether" };
        static readonly string[] SlotNames = { "A", "B" };
        // Where each prepared model appears, relative to the stand: in front of it, A left and B right.
        static readonly Vector3[] ModelSpots = { new Vector3(-0.11f, 0.1f, -0.13f), new Vector3(0.11f, 0.1f, -0.13f) };
        static readonly Vector2 ControlSize = new Vector2(0.036f, 0.022f);

        LabContext _ctx;
        Tooltip _tip;
        string _status = "Choose two compounds and press Load, or open the hand menu (back of your hand toward you) and choose Load comparison.";
        readonly ReferenceVial[] _vials = new ReferenceVial[2];
        // A workspace atom from each loaded model; its component is the model that slot samples.
        readonly string[] _anchors = new string[2];
        readonly string[] _sampleIds = new string[2];
        // The catalog compound chosen for each slot (takes effect on Load).
        readonly string[] _chosen = (string[])DefaultIds.Clone();
        readonly TextMeshPro[] _choiceLabels = new TextMeshPro[2];
        TextMeshPro _relation;
        List<CompoundDefinition> _choices;
        List<(string a, string b)> _isomerPairs;
        int _pair;

        public IReadOnlyList<string> SampleIds => _sampleIds;
        public IReadOnlyList<string> Chosen => _chosen;
        public IReadOnlyList<(string a, string b)> IsomerPairs => _isomerPairs;
        public StructureRelation? Relation { get; private set; }
        public string Status => _status;

        public static ComparisonStand Create(LabContext ctx, Transform parent)
        {
            var go = Shapes.Empty("Comparison Stand", parent);
            var stand = go.AddComponent<ComparisonStand>();
            stand._ctx = ctx;
            var bed = Shapes.Primitive(PrimitiveType.Cube, "Base", go.transform, new Vector3(0, 0.005f, 0), new Vector3(0.3f, 0.01f, 0.09f), ctx.Theme.enamel, keepCollider: true);
            bed.GetComponent<MeshRenderer>().enabled = false;
            ChemistryToolAssets.Create("ComparisonStand", go.transform);
            stand._tip = Tooltip.Add(bed, () => "<b>Compare structures</b>\n" + stand._status);
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -0.075f : 0.075f;
                stand._vials[i] = ReferenceVial.Create(ctx, go.transform, new Vector3(x, 0.01f, 0.015f), SlotNames[i]);
                stand._choiceLabels[i] = Shapes.Fit(Shapes.Label("Choice " + SlotNames[i], go.transform, new Vector3(x, 0.145f, 0.015f), "", 0.065f, 0.14f),
                    new Vector2(0.14f, 0.02f));
            }
            stand._relation = Shapes.Fit(Shapes.Label("Relation", go.transform, new Vector3(0, 0.175f, 0.015f), "", 0.06f, 0.29f), new Vector2(0.29f, 0.02f));
            stand._choices = new List<CompoundDefinition>();
            foreach (var compound in ctx.Content.Catalog.Compounds)
                if (ctx.Content.Profile(compound.BehaviorProfileId) != null) stand._choices.Add(compound);
            stand._isomerPairs = IsomerPairsOf(stand._choices);
            stand.BuildControls(go.transform);
            ctx.Samples.SampleChanged += stand.OnSampleChanged;
            stand.RefreshChoices();
            return stand;
        }

        // Catalog compounds with equal formulas, the CHEM04 pair first.
        static List<(string, string)> IsomerPairsOf(List<CompoundDefinition> compounds)
        {
            var pairs = new List<(string, string)>();
            for (int i = 0; i < compounds.Count; i++)
                for (int j = i + 1; j < compounds.Count; j++)
                {
                    var a = new ModelSnapshot(compounds[i].Graph.Atoms, compounds[i].Graph.Bonds, compounds[i].Graph.Stereo);
                    var b = new ModelSnapshot(compounds[j].Graph.Atoms, compounds[j].Graph.Bonds, compounds[j].Graph.Stereo);
                    if (a.Formula() == b.Formula()) pairs.Add((compounds[i].Id, compounds[j].Id));
                }
            pairs.Sort((p, q) => (p.Item1 == DefaultIds[0] ? 0 : 1).CompareTo(q.Item1 == DefaultIds[0] ? 0 : 1));
            return pairs;
        }

        // A strip of small poke buttons along the stand's front edge (hands poke, controller rays press with trigger).
        void BuildControls(Transform parent)
        {
            string[] labels = { "< A", "A >", "Isomers", "Load", "Mirror", "< B", "B >" };
            string[] names = { "Stand A Previous", "Stand A Next", "Stand Isomers", "Stand Load", "Stand Mirror", "Stand B Previous", "Stand B Next" };
            System.Action[] actions =
            {
                () => Step(0, -1), () => Step(0, 1), NextIsomerPair, Load, LoadMirror, () => Step(1, -1), () => Step(1, 1),
            };
            for (int i = 0; i < labels.Length; i++)
            {
                var button = VillageUI.Button(names[i], parent, new Vector3(-0.129f + i * 0.043f, 0.022f, -0.058f), ControlSize, labels[i], _ctx.Theme);
                var action = actions[i];
                button.Pressed += () => action();
                button.transform.localRotation = Quaternion.Euler(35f, 0f, 0f);
            }
        }

        void OnDestroy()
        {
            if (_ctx != null) _ctx.Samples.SampleChanged -= OnSampleChanged;
        }

        // Arrows: the next or previous catalog compound for one slot (takes effect on Load).
        public void Step(int slot, int direction)
        {
            int index = _choices.FindIndex(c => c.Id == _chosen[slot]);
            index = ((index < 0 ? 0 : index + direction) % _choices.Count + _choices.Count) % _choices.Count;
            _chosen[slot] = _choices[index].Id;
            RefreshChoices();
        }

        public void Choose(string a, string b)
        {
            _chosen[0] = a;
            _chosen[1] = b;
            RefreshChoices();
        }

        // Isomers: the next catalog pair with one formula, loaded at once.
        public void NextIsomerPair()
        {
            if (_isomerPairs.Count == 0) { Say("The catalog has no two compounds with the same formula."); return; }
            var (a, b) = _isomerPairs[_pair++ % _isomerPairs.Count];
            Choose(a, b);
            Load();
        }

        void RefreshChoices()
        {
            for (int i = 0; i < 2; i++)
            {
                var compound = _ctx.Content.Catalog.Find(_chosen[i]);
                _choiceLabels[i].text = $"<size=75%>{SlotNames[i]}:</size> {compound?.DisplayName ?? _chosen[i]}";
            }
        }

        // Places both chosen models (replacing this stand's earlier ones, undoably) and makes a reference sample from
        // each (stand Load, Isomers, and the hand menu's Load comparison).
        public void Load()
        {
            var compounds = new CompoundDefinition[2];
            for (int i = 0; i < 2; i++)
            {
                compounds[i] = _ctx.Content.Catalog.Find(_chosen[i]);
                if (compounds[i] == null)
                {
                    Say($"Missing content: {_chosen[i]}.");
                    return;
                }
            }
            ClearSlots();
            for (int i = 0; i < 2; i++)
            {
                if (!Place(compounds[i].Graph, i, LayOut(compounds[i], ModelSpots[i]), compounds[i].Graph.Atoms[0].Id)) return;
            }
            for (int i = 0; i < 2; i++)
                if (!Make(i)) return;
            Explain($"A: {compounds[0].DisplayName}. B: {compounds[1].DisplayName}.");
        }

        // Mirror: a workspace model with a fixed stereocenter (the one in slot A if it has one) beside its mirror image.
        public void LoadMirror()
        {
            var source = MirrorSource();
            if (source == null)
            {
                Say("Mirror needs a model with a fixed stereocenter. Dock a model with four different groups on one atom and tap that atom.");
                return;
            }
            var mirror = StructureComparison.MirrorImage(source);
            // The copy appears in slot B as a reflection of the model, then relaxes holding its inverted configuration.
            var local = new Dictionary<string, Vector3>();
            var center = Vector3.zero;
            foreach (var atom in source.Atoms)
            {
                local[atom.Id] = transform.InverseTransformPoint(_ctx.Workspace.AtomPosition(atom.Id));
                center += local[atom.Id];
            }
            center /= source.Atoms.Count;
            var positions = new Dictionary<string, Vector3>();
            foreach (var pair in local)
            {
                var offset = pair.Value - center;
                positions[pair.Key] = ModelSpots[1] + new Vector3(-offset.x, offset.y, offset.z);
            }
            ClearSlot(1);
            if (_anchors[0] == null || source.FindAtom(_anchors[0]) == null)
            {
                _anchors[0] = source.Atoms[0].Id;
                Adopt(0, null);
            }
            if (!Place(mirror, 1, positions, source.Atoms[0].Id)) return;
            Explain("A: your model. B: its mirror image.");
        }

        ModelSnapshot MirrorSource()
        {
            var ws = _ctx.Editor.Current;
            if (_anchors[0] != null && ws.FindAtom(_anchors[0]) != null)
            {
                var a = ws.ComponentOf(_anchors[0]);
                if (HasCenter(a)) return a;
            }
            foreach (var model in ws.Components())
                if (HasCenter(model)) return model;
            return null;
        }

        static bool HasCenter(MolecularGraph model)
        {
            foreach (var spec in model.Stereo) if (spec.Kind == StereoKind.Tetrahedral) return true;
            return false;
        }

        bool Place(MolecularGraph graph, int slot, Dictionary<string, Vector3> localPoses, string anchor)
        {
            var result = _ctx.Editor.Apply(new GraphCommand.AddModel(graph), _ctx.Editor.Current.Revision);
            if (!result.Ok)
            {
                Say(result.Detail);
                return false;
            }
            foreach (var pair in localPoses)
                _ctx.Workspace.SetPose(result.IdMap[pair.Key], transform.TransformPoint(pair.Value));
            _anchors[slot] = result.IdMap[anchor];
            return true;
        }

        void ClearSlots()
        {
            ClearSlot(0);
            ClearSlot(1);
        }

        // Removes this slot's earlier model (one undoable edit) and its sample.
        void ClearSlot(int slot)
        {
            var ws = _ctx.Editor.Current;
            if (_anchors[slot] != null && ws.FindAtom(_anchors[slot]) != null)
                _ctx.Editor.Apply(new GraphCommand.RemoveModel(_anchors[slot]), ws.Revision);
            _anchors[slot] = null;
            Adopt(slot, null);
        }

        // States the relation from the two slots' current models, plus each sample's phase.
        void Explain(string intro)
        {
            var a = FindModel(0);
            var b = FindModel(1);
            Relation = a != null && b != null ? StructureComparison.Relate(a, b) : (StructureRelation?)null;
            var text = new System.Text.StringBuilder(intro);
            for (int i = 0; i < 2; i++)
            {
                var model = i == 0 ? a : b;
                var stereo = model != null ? WorkspacePresenter.StereoDescriptors(model) : null;
                if (stereo != null) text.Append($" {SlotNames[i]} is {stereo}.");
            }
            if (Relation != null) text.Append(' ').Append(StructureComparison.Describe(Relation.Value));
            var phases = new List<string>();
            for (int i = 0; i < 2; i++)
            {
                var sample = _ctx.Samples.Find(_sampleIds[i]);
                if (sample != null) phases.Add($"{SlotNames[i]} is a {MatterMaker.PhaseName(sample.BehaviorState.Phase)}");
            }
            if (phases.Count > 0) text.Append(" At 25 °C ").Append(string.Join(", ", phases)).Append('.');
            if (Relation == StructureRelation.MirrorImages) text.Append(" Not in the catalog: no sample is made.");
            _relation.text = Relation != null ? "<b>" + RelationTitle(Relation.Value) + "</b>" : "";
            Say(text.ToString());
        }

        static string RelationTitle(StructureRelation relation)
        {
            switch (relation)
            {
                case StructureRelation.Identical: return "Same compound";
                case StructureRelation.MirrorImages: return "Mirror images";
                case StructureRelation.Stereoisomers: return "Stereoisomers";
                case StructureRelation.StructuralIsomers: return "Structural isomers";
                default: return "Different formulas";
            }
        }

        void Say(string text)
        {
            _status = text;
            _tip.Flash(text);
        }

        bool Make(int slot)
        {
            var model = FindModel(slot);
            if (model == null)
            {
                Say("Choose two compounds and press Load first.");
                return false;
            }
            var result = _ctx.Samples.Create(model, Preset);
            if (!result.Ok)
            {
                Say($"{SlotNames[slot]}: {result.Detail}");
                return false;
            }
            // Each slot holds its own sample; a new one replaces only that slot's previous sample.
            var previous = _sampleIds[slot];
            _sampleIds[slot] = result.Sample.Id;
            if (previous != null) _ctx.Samples.Remove(previous);
            // SampleChanged fired inside Create, before this slot knew its id.
            Refresh();
            return true;
        }

        // The loaded model for a slot (even if edited since); otherwise any model recognized as the slot's chosen
        // compound, e.g. one built by hand or restored from a discovery.
        ModelSnapshot FindModel(int slot)
        {
            var ws = _ctx.Editor.Current;
            if (_anchors[slot] != null && ws.FindAtom(_anchors[slot]) != null) return ws.ComponentOf(_anchors[slot]);
            foreach (var model in ws.Components())
            {
                var recognition = _ctx.Content.Catalog.Recognize(model);
                if (recognition.Status == RecognitionStatus.Recognized && recognition.Compound.Id == _chosen[slot])
                    return model;
            }
            return null;
        }

        // Takes a restored sample (or null to empty the slot) after a discovery is reopened.
        public void Adopt(int slot, string sampleId)
        {
            var previous = _sampleIds[slot];
            _sampleIds[slot] = sampleId;
            if (previous != null && previous != sampleId) _ctx.Samples.Remove(previous);
            var sample = _ctx.Samples.Find(sampleId);
            if (sample != null)
            {
                _chosen[slot] = sample.CompoundId;
                RefreshChoices();
            }
            Refresh();
        }

        void OnSampleChanged(string id)
        {
            for (int i = 0; i < 2; i++)
                if (_sampleIds[i] != null && _ctx.Samples.Find(_sampleIds[i]) == null) _sampleIds[i] = null;
            Refresh();
        }

        void Refresh()
        {
            for (int i = 0; i < 2; i++)
            {
                var sample = _ctx.Samples.Find(_sampleIds[i]);
                var compound = sample != null ? _ctx.Content.Catalog.Find(sample.CompoundId) : null;
                _vials[i].Show(sample, compound, sample != null ? _ctx.Samples.ProfileFor(sample) : null);
            }
        }

        // Conformer positions (display scale) with the longest heavy-atom axis along the stand, centered on spot.
        internal static Dictionary<string, Vector3> LayOut(CompoundDefinition compound, Vector3 spot)
        {
            var raw = new Dictionary<string, Vector3>();
            var center = Vector3.zero;
            foreach (var atom in compound.Graph.Atoms)
            {
                var p = compound.Conformer.Positions[atom.Id];
                var v = new Vector3((float)p.X, (float)p.Y, (float)p.Z) * LabMetrics.MetersPerAngstrom;
                raw[atom.Id] = v;
                center += v;
            }
            center /= raw.Count;

            Vector3 axis = Vector3.right;
            float longest = 0f;
            var atoms = compound.Graph.Atoms;
            for (int i = 0; i < atoms.Count; i++)
                for (int j = i + 1; j < atoms.Count; j++)
                {
                    if (atoms[i].Element == Element.H || atoms[j].Element == Element.H) continue;
                    var d = raw[atoms[j].Id] - raw[atoms[i].Id];
                    if (d.magnitude > longest) { longest = d.magnitude; axis = d.normalized; }
                }
            var rotation = Quaternion.FromToRotation(axis, Vector3.right);

            var laid = new Dictionary<string, Vector3>();
            foreach (var pair in raw) laid[pair.Key] = spot + rotation * (pair.Value - center);
            return laid;
        }
    }

    // One reference-condition sample: liquid fill plus packed molecules, or no fill and spread-out molecules.
    // Phase is also stated in text, so it never relies on color (EXPERIENCE <failure_and_comfort>).
    public sealed class ReferenceVial : MonoBehaviour
    {
        const float Radius = 0.03f;
        const float Height = 0.08f;
        const int Count = 6;

        LabContext _ctx;
        Transform _fill;
        TextMeshPro _label;
        string _details;
        Transform _molecules;
        readonly List<Transform> _views = new List<Transform>();
        readonly List<Vector3> _velocity = new List<Vector3>();
        System.Random _random = new System.Random(11);
        string _compoundId;
        bool _liquid;
        bool _solid;

        public static ReferenceVial Create(LabContext ctx, Transform parent, Vector3 localPos, string slot)
        {
            var go = Shapes.Empty("Vial " + slot, parent, localPos);
            var vial = go.AddComponent<ReferenceVial>();
            vial._ctx = ctx;
            var glass = Shapes.Primitive(PrimitiveType.Cylinder, "Glass", go.transform, new Vector3(0, Height / 2f, 0), new Vector3(Radius * 2f, Height / 2f, Radius * 2f), ctx.Theme.glass, keepCollider: true);
            ChemistryToolAssets.Create("ReferenceVial", go.transform);
            vial._fill = Shapes.Primitive(PrimitiveType.Cylinder, "Fill", go.transform, new Vector3(0, 0.015f, 0),
                new Vector3(Radius * 1.8f, 0.015f, Radius * 1.8f), ctx.Theme.liquid).transform;
            vial._molecules = Shapes.Empty("Molecules", go.transform).transform;
            vial._label = Shapes.Fit(Shapes.Label("Label", go.transform, new Vector3(0, Height + 0.02f, 0), "", 0.07f, 0.14f), new Vector2(0.14f, 0.02f));
            Tooltip.Add(glass, () => vial._details);
            vial.Show(null, null, null);
            return vial;
        }

        public void Show(SampleSnapshot sample, CompoundDefinition compound, BehaviorProfile profile)
        {
            if (sample == null || compound == null)
            {
                _fill.gameObject.SetActive(false);
                _molecules.gameObject.SetActive(false);
                _label.text = "";
                _details = "Empty: choose a compound with the arrows and press Load.";
                _compoundId = null;
                return;
            }
            if (_compoundId != compound.Id) Rebuild(compound);
            _solid = sample.BehaviorState.Phase == Phase.Solid;
            _liquid = sample.BehaviorState.Phase == Phase.Liquid;
            _fill.gameObject.SetActive(_liquid);
            _molecules.gameObject.SetActive(true);

            var c = sample.Conditions;
            var boiling = profile?.FindFact("normal-boiling-point");
            string phase = _solid ? "Solid" : _liquid ? "Liquid" : "Gas";
            string why = boiling != null ? $"Boils at {boiling.Value - 273.15:0} °C" : "";
            _label.text = $"<b>{compound.DisplayName}</b>: {phase}";
            var condensed = Condensed(compound.Id);
            _details = $"<b>{compound.DisplayName}</b>\n{(condensed.Length > 0 ? condensed + "\n" : "")}{sample.Model.Formula()} · {Inventory(sample.Model)}\n" +
                          $"{c.TemperatureC:0} °C, {c.PressurePa / 1000.0:0.000} kPa: <b>{phase}</b>\n" +
                          $"<size=70%>{why}. Made from the model as it was. Source {string.Join(", ", compound.SourceRefs)}.</size>";
        }

        void Rebuild(CompoundDefinition compound)
        {
            _compoundId = compound.Id;
            foreach (var v in _views) Destroy(v.gameObject);
            _views.Clear();
            _velocity.Clear();
            for (int i = 0; i < Count; i++)
            {
                _views.Add(Molecule(compound, _molecules).transform);
                _velocity.Add(Vector3.zero);
                _views[i].localPosition = new Vector3(0, 0.01f + i * 0.005f, 0);
            }
        }

        GameObject Molecule(CompoundDefinition compound, Transform parent)
        {
            var go = Shapes.Empty("Molecule", parent);
            const float scale = 0.004f; // meters per angstrom; representative, not to scale
            foreach (var atom in compound.Graph.Atoms)
            {
                var p = compound.Conformer.Positions[atom.Id];
                float r = atom.Element == Element.H ? 0.0018f : 0.0028f;
                Shapes.Primitive(PrimitiveType.Sphere, atom.Element.ToString(), go.transform,
                    new Vector3((float)p.X, (float)p.Y, (float)p.Z) * scale, Vector3.one * r * 2f, _ctx.Theme.Atom(atom.Element));
            }
            return go;
        }

        void Update()
        {
            if (_compoundId == null || !_molecules.gameObject.activeSelf) return;
            float dt = Time.deltaTime;
            if (_solid)
            {
                // Solid (CHEM09): particles held in a packed, ordered stack, only vibrating in place. Illustrative.
                for (int i = 0; i < _views.Count; i++)
                {
                    int col = i % 3, row = i / 3;
                    var home = new Vector3((col - 1) * 0.008f, 0.008f + row * 0.008f, (row % 2) * 0.004f);
                    _views[i].localPosition = home + new Vector3(Rand(), Rand(), Rand()) * 0.0004f;
                }
                return;
            }
            // Liquid: molecules stay packed in the fill. Gas: far apart, filling the vial. Motion is illustrative.
            float top = _liquid ? 0.026f : Height - 0.008f;
            float speed = _liquid ? 0.006f : 0.03f;
            float maxR = Radius - 0.008f;
            for (int i = 0; i < _views.Count; i++)
            {
                var v = _velocity[i] + new Vector3(Rand(), Rand(), Rand()) * speed * 4f * dt;
                v = Vector3.ClampMagnitude(v, speed);
                var p = _views[i].localPosition + v * dt;
                if (p.y > top) { p.y = top; v.y = -Mathf.Abs(v.y); }
                if (p.y < 0.006f) { p.y = 0.006f; v.y = Mathf.Abs(v.y); }
                var flat = new Vector2(p.x, p.z);
                if (flat.magnitude > maxR)
                {
                    flat = flat.normalized * maxR;
                    p.x = flat.x;
                    p.z = flat.y;
                    v = Vector3.Reflect(v, new Vector3(flat.x, 0, flat.y).normalized);
                }
                _velocity[i] = v;
                _views[i].localPosition = p;
                _views[i].localRotation *= Quaternion.Euler(v * 2000f * dt);
            }
        }

        float Rand() => (float)_random.NextDouble() - 0.5f;

        static string Condensed(string compoundId)
        {
            switch (compoundId)
            {
                case "ethanol": return "CH3-CH2-OH";
                case "dimethyl-ether": return "CH3-O-CH3";
                default: return "";
            }
        }

        // Counts in Hill order (C, H, then alphabetical), e.g. "2 C, 6 H, 1 O".
        static string Inventory(ModelSnapshot model)
        {
            var counts = new SortedDictionary<string, int>(System.StringComparer.Ordinal);
            foreach (var a in model.Atoms)
            {
                var symbol = a.Element.ToString();
                counts.TryGetValue(symbol, out var n);
                counts[symbol] = n + 1;
            }
            var parts = new List<string>();
            foreach (var symbol in new[] { "C", "H" })
                if (counts.TryGetValue(symbol, out var n)) parts.Add($"{n} {symbol}");
            foreach (var pair in counts)
                if (pair.Key != "C" && pair.Key != "H") parts.Add($"{pair.Value} {pair.Key}");
            return string.Join(", ", parts);
        }
    }
}
