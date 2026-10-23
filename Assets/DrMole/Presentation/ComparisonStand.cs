using System.Collections.Generic;
using DrMole.Application;
using DrMole.Domain;
using TMPro;
using UnityEngine;

namespace DrMole.Presentation
{
    // F07: same atoms, different structure. Loads prepared editable ethanol and dimethyl ether models,
    // makes a separate reference-condition sample from each, and shows them side by side (CHEM04).
    public sealed class ComparisonStand : MonoBehaviour
    {
        const string Preset = "room";
        static readonly string[] CompoundIds = { "ethanol", "dimethyl-ether" };
        static readonly string[] SlotNames = { "A", "B" };
        // Where each prepared model appears, relative to the bench: low, so the stand, vials and guide panel stay
        // in view. A sits in front of the recovery tray, left of the stand; B rests on the Matter Maker pad.
        static readonly Vector3[] ModelSpots = { new Vector3(-0.3f, 0.09f, 0.04f), new Vector3(0.13f, 0.09f, 0.03f) };

        LabContext _ctx;
        TextMeshPro _status;
        readonly ReferenceVial[] _vials = new ReferenceVial[2];
        // A workspace atom from each loaded model; its component is the model that slot samples.
        readonly string[] _anchors = new string[2];
        readonly string[] _sampleIds = new string[2];

        public IReadOnlyList<string> SampleIds => _sampleIds;

        public static ComparisonStand Create(LabContext ctx, Transform bench, Vector3 localPos)
        {
            var go = Shapes.Empty("Comparison Stand", bench, localPos);
            var stand = go.AddComponent<ComparisonStand>();
            stand._ctx = ctx;
            Shapes.Primitive(PrimitiveType.Cube, "Base", go.transform, new Vector3(0, 0.005f, 0), new Vector3(0.3f, 0.01f, 0.09f), ctx.Theme.enamel);
            Shapes.Label("Title", go.transform, new Vector3(0, 0.012f, -0.06f), "<b>Same atoms, different structure</b>", 0.09f, 0.3f)
                .transform.localRotation = Quaternion.Euler(60, 0, 0);
            var load = PokeButton.Create("Load Comparison", go.transform, new Vector3(0, 0.03f, -0.085f), new Vector2(0.1f, 0.035f), "Load comparison", ctx.Theme);
            load.Pressed += stand.Load;
            stand._status = Shapes.Label("Status", go.transform, new Vector3(0, 0.075f, -0.06f), "", 0.07f, 0.3f);

            for (int i = 0; i < 2; i++)
            {
                int slot = i;
                float x = i == 0 ? -0.075f : 0.075f;
                stand._vials[i] = ReferenceVial.Create(ctx, go.transform, new Vector3(x, 0.01f, 0.015f), SlotNames[i]);
                var make = PokeButton.Create("Make " + SlotNames[i], go.transform, new Vector3(x, 0.03f, -0.045f), new Vector2(0.065f, 0.03f), "Make " + SlotNames[i], ctx.Theme);
                make.Pressed += () => stand.Make(slot);
            }
            ctx.Samples.SampleChanged += stand.OnSampleChanged;
            return stand;
        }

        void OnDestroy()
        {
            if (_ctx != null) _ctx.Samples.SampleChanged -= OnSampleChanged;
        }

        void Load()
        {
            if (FindModel(0) != null || FindModel(1) != null)
            {
                _status.text = "The comparison models are already on the bench.";
                return;
            }
            var bench = transform.parent;
            // The stand sits left of center unless the layout is mirrored for handedness; spots follow it.
            float side = transform.localPosition.x > 0f ? -1f : 1f;
            for (int i = 0; i < 2; i++)
            {
                var compound = _ctx.Content.Catalog.Find(CompoundIds[i]);
                if (compound == null)
                {
                    _status.text = $"Missing content: {CompoundIds[i]}.";
                    return;
                }
                var result = _ctx.Editor.Apply(new GraphCommand.AddModel(compound.Graph), _ctx.Editor.Current.Revision);
                if (!result.Ok)
                {
                    _status.text = result.Detail;
                    return;
                }
                var spot = new Vector3(ModelSpots[i].x * side, ModelSpots[i].y, ModelSpots[i].z);
                foreach (var pair in LayOut(compound, spot))
                    _ctx.Workspace.SetPose(result.IdMap[pair.Key], bench.TransformPoint(pair.Value));
                _anchors[i] = result.IdMap[compound.Graph.Atoms[0].Id];
            }
            _status.text = "A: ethanol. B: dimethyl ether. Count the atoms, then poke Make A and Make B.";
        }

        void Make(int slot)
        {
            var model = FindModel(slot);
            if (model == null)
            {
                _status.text = "Poke Load comparison first.";
                return;
            }
            var result = _ctx.Samples.Create(model, Preset);
            if (!result.Ok)
            {
                _status.text = $"{SlotNames[slot]}: {result.Detail}";
                return;
            }
            // Each slot holds its own sample; a new one replaces only that slot's previous sample.
            var previous = _sampleIds[slot];
            _sampleIds[slot] = result.Sample.Id;
            if (previous != null) _ctx.Samples.Remove(previous);
            // SampleChanged fired inside Create, before this slot knew its id.
            Refresh();
            _status.text = "";
        }

        // The loaded model for a slot (even if edited since); otherwise any model recognized as the slot's
        // compound, e.g. one built by hand or restored from a discovery.
        ModelSnapshot FindModel(int slot)
        {
            var ws = _ctx.Editor.Current;
            if (_anchors[slot] != null && ws.FindAtom(_anchors[slot]) != null) return ws.ComponentOf(_anchors[slot]);
            foreach (var model in ws.Components())
            {
                var recognition = _ctx.Content.Catalog.Recognize(model);
                if (recognition.Status == RecognitionStatus.Recognized && recognition.Compound.Id == CompoundIds[slot])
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

        // Conformer positions (display scale) with the longest heavy-atom axis along the bench, centered on spot.
        static Dictionary<string, Vector3> LayOut(CompoundDefinition compound, Vector3 spot)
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
        Transform _molecules;
        readonly List<Transform> _views = new List<Transform>();
        readonly List<Vector3> _velocity = new List<Vector3>();
        System.Random _random = new System.Random(11);
        string _compoundId;
        bool _liquid;

        public static ReferenceVial Create(LabContext ctx, Transform parent, Vector3 localPos, string slot)
        {
            var go = Shapes.Empty("Vial " + slot, parent, localPos);
            var vial = go.AddComponent<ReferenceVial>();
            vial._ctx = ctx;
            Shapes.Primitive(PrimitiveType.Cylinder, "Glass", go.transform, new Vector3(0, Height / 2f, 0), new Vector3(Radius * 2f, Height / 2f, Radius * 2f), ctx.Theme.glass);
            vial._fill = Shapes.Primitive(PrimitiveType.Cylinder, "Fill", go.transform, new Vector3(0, 0.015f, 0),
                new Vector3(Radius * 1.8f, 0.015f, Radius * 1.8f), ctx.Theme.liquid).transform;
            vial._molecules = Shapes.Empty("Molecules", go.transform).transform;
            vial._label = Shapes.Label("Label", go.transform, new Vector3(0, Height + 0.05f, 0), "", 0.06f, 0.14f);
            vial.Show(null, null, null);
            return vial;
        }

        public void Show(SampleSnapshot sample, CompoundDefinition compound, BehaviorProfile profile)
        {
            if (sample == null || compound == null)
            {
                _fill.gameObject.SetActive(false);
                _molecules.gameObject.SetActive(false);
                _label.text = "<size=80%>Empty: make a sample.</size>";
                _compoundId = null;
                return;
            }
            if (_compoundId != compound.Id) Rebuild(compound);
            _liquid = sample.BehaviorState.Phase == Phase.Liquid;
            _fill.gameObject.SetActive(_liquid);
            _molecules.gameObject.SetActive(true);

            var c = sample.Conditions;
            var boiling = profile?.FindFact("normal-boiling-point");
            string phase = _liquid ? "Liquid" : "Gas";
            string why = boiling != null ? $"Boils at {boiling.Value - 273.15:0} °C" : "";
            _label.text = $"<b>{compound.DisplayName}</b>\n{Condensed(compound.Id)}\n{sample.Model.Formula()} · {Inventory(sample.Model)}\n" +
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

        static string Inventory(ModelSnapshot model)
        {
            int c = 0, h = 0, o = 0;
            foreach (var a in model.Atoms)
            {
                if (a.Element == Element.C) c++;
                else if (a.Element == Element.H) h++;
                else o++;
            }
            return $"{c} C, {h} H, {o} O";
        }
    }
}
