using System.Collections.Generic;
using DrMole.Application;
using DrMole.Domain;
using TMPro;
using UnityEngine;

namespace DrMole.Presentation
{
    // F11: authored reactions on the bench. Recognized models resting in the tray are the reactants, whether
    // built by hand or put out with Load reactants. React swaps them for new product models in one graph edit
    // (one Undo), and the ledger shows atoms of each element and total charge on both sides. Presence in the
    // tray is shown with filled/empty markers and counts, never color alone.
    public sealed class ReactionStation : MonoBehaviour
    {
        const float LedgerSeconds = 0.25f;
        const string Footer = "Virtual demonstration. Not instructions for real chemistry.";
        // Tray center (above the pad) and where loaded reactants and products appear, station-local: up to two
        // per row, front row first. The board sits above model height so models never cover its buttons.
        const float SpotY = 0.07f, SpotX = 0.125f, FrontZ = -0.08f, BackZ = 0.03f;

        LabContext _ctx;
        Tooltip _tip;
        TextMeshPro _equation;
        TextMeshPro _ledger;
        TextMeshPro _status;
        IReadOnlyList<Reaction> _reactions;
        int _index;
        string _statusText = "Rest reactants in the tray, or press Load reactants.";
        float _nextLedger;
        readonly HashSet<string> _placedAtoms = new HashSet<string>();
        readonly List<LineRenderer> _inputRings = new List<LineRenderer>();
        bool _completed;
        ToolBody _body;

        public ReactionAnimation Animation { get; private set; }

        public Reaction Selected => _reactions.Count > 0 ? _reactions[_index] : null;
        public bool HasResult => _completed;
        public string LedgerText => _ledger.text;

        public static ReactionStation Create(LabContext ctx, Transform parent)
        {
            var go = Shapes.Empty("Reaction Station", parent);
            var station = go.AddComponent<ReactionStation>();
            station._ctx = ctx;
            station._reactions = ctx.Content.Reactions;

            var tray = VillageUI.Primitive(PrimitiveType.Cube, "Tray", go.transform, new Vector3(0, 0.005f, -0.03f),
                new Vector3(0.46f, 0.01f, 0.22f), VillageUI.Paper(ctx.Theme), keepCollider: true);
            tray.GetComponent<MeshRenderer>().enabled = false;
            var rim = VillageUI.Primitive(PrimitiveType.Cube, "Tray Rim", go.transform, new Vector3(0, 0.002f, -0.03f),
                new Vector3(0.475f, 0.004f, 0.235f), VillageUI.Wood(ctx.Theme));
            rim.GetComponent<MeshRenderer>().enabled = false;
            station._tip = Tooltip.Add(tray, () => "<b>Reaction station</b>\n" + station._statusText).HoverOnly();

            const float boardZ = 0.1f, face = boardZ - 0.006f;
            var board = VillageUI.Primitive(PrimitiveType.Cube, "Board", go.transform, new Vector3(0, 0.26f, boardZ),
                new Vector3(0.42f, 0.22f, 0.01f), VillageUI.Wood(ctx.Theme));
            var post = VillageUI.Primitive(PrimitiveType.Cube, "Post", go.transform, new Vector3(0, 0.075f, boardZ + 0.004f),
                new Vector3(0.02f, 0.15f, 0.01f), VillageUI.Wood(ctx.Theme));
            board.GetComponent<MeshRenderer>().enabled = false;
            post.GetComponent<MeshRenderer>().enabled = false;
            ChemistryToolAssets.Create("ReactionStation", go.transform);

            station._equation = Shapes.Fit(VillageUI.Label("Equation", go.transform, new Vector3(0, 0.345f, face), "", 0.11f, 0.3f), new Vector2(0.3f, 0.024f));
            var footer = Shapes.Fit(VillageUI.Label("Footer", go.transform, new Vector3(0, 0.318f, face), Footer, 0.055f, 0.36f), new Vector2(0.36f, 0.016f));
            footer.fontStyle = FontStyles.Italic;
            station._ledger = VillageUI.Label("Ledger", go.transform, new Vector3(-0.1f, 0.25f, face), "", 0.075f, 0.18f,
                TextAlignmentOptions.TopLeft);
            Shapes.Fit(station._ledger, new Vector2(0.18f, 0.1f));
            station._status = VillageUI.Label("Status", go.transform, new Vector3(0.105f, 0.25f, face), "", 0.07f, 0.18f,
                TextAlignmentOptions.TopLeft);
            Shapes.Fit(station._status, new Vector2(0.18f, 0.1f));

            // Glyphs from the font's static atlas only: dynamic fallback glyphs can drop out of the atlas.
            var size = new Vector2(0.034f, 0.028f);
            var prev = VillageUI.Button("Reaction Prev", go.transform, new Vector3(-0.18f, 0.345f, face - 0.004f), size, "<b>\u2039</b>", ctx.Theme);
            prev.Pressed += () => station.Step(-1);
            var next = VillageUI.Button("Reaction Next", go.transform, new Vector3(0.18f, 0.345f, face - 0.004f), size, "<b>\u203a</b>", ctx.Theme);
            next.Pressed += () => station.Step(1);
            var load = VillageUI.Button("Reaction Load", go.transform, new Vector3(-0.08f, 0.175f, face - 0.004f),
                new Vector2(0.12f, 0.03f), "Load reactants", ctx.Theme);
            load.Pressed += station.LoadReactants;
            var react = VillageUI.Button("Reaction Run", go.transform, new Vector3(0.08f, 0.175f, face - 0.004f),
                new Vector2(0.12f, 0.03f), "React", ctx.Theme);
            react.Pressed += station.React;

            station.Animation = ReactionAnimation.Create(ctx, go.transform);
            ctx.Workspace.ModelReleased += station.OnModelReleased;
            ctx.Editor.WorkspaceChanged += station.OnWorkspaceChanged;
            station.Refresh();
            return station;
        }

        void Update()
        {
            // Models move without a graph edit (grabs), so the tray is re-read on a short timer.
            if (Time.unscaledTime < _nextLedger) return;
            _nextLedger = Time.unscaledTime + LedgerSeconds;
            RefreshLedger();
        }

        void OnDestroy()
        {
            if (_ctx == null) return;
            _ctx.Workspace.ModelReleased -= OnModelReleased;
            _ctx.Editor.WorkspaceChanged -= OnWorkspaceChanged;
        }

        void OnWorkspaceChanged(int revision)
        {
            if (_ctx.Editor.LastCommand is GraphCommand.Undo)
            {
                _completed = false;
                Say("Undo restored the previous models. Inspect the highlighted reactants before running again.");
            }
        }

        void OnModelReleased(ModelView model)
        {
            if (!isActiveAndEnabled || !OnPad(model)) return;
            foreach (var atom in model.Atoms) _placedAtoms.Add(atom.AtomId);
            if (_completed)
            {
                var graph = _ctx.Editor.Current.ComponentOf(model.Atoms[0].AtomId);
                var compound = _ctx.Content.Catalog.Recognize(graph).Compound;
                foreach (var term in Selected.Reactants)
                    if (compound?.Id == term.CompoundId)
                    {
                        _completed = false;
                        Say("Inspect the highlighted reactants. Follow each atom as its bonds change.");
                        break;
                    }
            }
            RefreshLedger();
        }

        bool OnPad(ModelView model)
        {
            if (model.IsHeld || model.Docked || model.Atoms.Count == 0) return false;
            var point = transform.InverseTransformPoint(model.Centroid());
            return Mathf.Abs(point.x) <= 0.22f && point.z >= -0.14f && point.z <= 0.08f
                && point.y >= 0.015f && point.y <= 0.12f;
        }

        public void Select(string reactionId)
        {
            for (int i = 0; i < _reactions.Count; i++)
                if (_reactions[i].Id == reactionId && i != _index)
                {
                    _index = i;
                    _completed = false;
                    Say("Rest reactants in the tray, or press Load reactants.");
                    Refresh();
                }
        }

        void Step(int delta)
        {
            if (_reactions.Count == 0) return;
            _index = (_index + delta + _reactions.Count) % _reactions.Count;
            _completed = false;
            Say("Rest reactants in the tray, or press Load reactants.");
            Refresh();
        }

        // Only models deliberately released onto the pad, or prepared here, can participate.
        List<ModelSnapshot> Candidates()
        {
            var ws = _ctx.Editor.Current;
            var models = new List<ModelSnapshot>();
            if (_body == null) _body = GetComponent<ToolBody>();
            if (_body != null && _body.IsHeld) return models;
            foreach (var view in _ctx.Workspace.Models)
            {
                if (!OnPad(view)) continue;
                bool placed = false;
                foreach (var atom in view.Atoms) if (_placedAtoms.Contains(atom.AtomId)) { placed = true; break; }
                if (!placed) continue;
                var model = view.Atoms.Count > 0 ? ws.ComponentOf(view.Atoms[0].AtomId) : null;
                if (model != null) models.Add(model);
            }
            return models;
        }

        // Puts out only the reactants the tray is still missing, as prepared editable models.
        public void LoadReactants()
        {
            var reaction = Selected;
            if (reaction == null) return;
            _completed = false;
            if (_ctx.Reactions.Match(reaction, Candidates(), out _, out var missing))
            {
                Say("All reactants are in the tray. Press React.");
                return;
            }
            var compounds = new List<CompoundDefinition>();
            foreach (var pair in missing)
            {
                var compound = _ctx.Content.Catalog.Find(pair.Key);
                for (int i = 0; i < pair.Value && compound != null; i++) compounds.Add(compound);
            }
            for (int i = 0; i < compounds.Count; i++)
            {
                var result = _ctx.Editor.Apply(new GraphCommand.AddModel(compounds[i].Graph), _ctx.Editor.Current.Revision);
                if (!result.Ok)
                {
                    Say(result.Detail);
                    return;
                }
                Place(compounds[i], result.IdMap, Spot(i, compounds.Count));
                foreach (var id in result.IdMap.Values) _placedAtoms.Add(id);
            }
            Say("Inspect the highlighted reactants. Follow each atom as its bonds change, then press React.");
            RefreshLedger();
        }

        public void React()
        {
            var reaction = Selected;
            if (reaction == null) return;
            if (_completed)
            {
                Say("The products are ready to inspect. Undo restores the reactants. Load reactants prepares another run.");
                return;
            }
            var candidates = Candidates();
            // Poses of every tray atom before the edit, for the animation; only the matched reactants are removed.
            var before = new Dictionary<string, ReactionAnimation.AtomPose>();
            var beforeBonds = new List<(string, string)>();
            foreach (var model in candidates)
            {
                foreach (var atom in model.Atoms)
                    before[atom.Id] = new ReactionAnimation.AtomPose { Id = atom.Id, Element = atom.Element, Position = _ctx.Workspace.AtomPosition(atom.Id) };
                foreach (var bond in model.Bonds) beforeBonds.Add((bond.AtomA, bond.AtomB));
            }
            var outcome = _ctx.Reactions.Run(reaction, candidates);
            if (!outcome.Ok)
            {
                Say(outcome.Detail + " Rest them in the tray or press Load reactants.");
                LabAudio.Play(SoundCue.Reject, transform.position);
                return;
            }
            var after = new List<ReactionAnimation.AtomPose>();
            var afterBonds = new List<(string, string)>();
            for (int i = 0; i < outcome.Products.Count; i++)
            {
                var placed = Place(outcome.Products[i], outcome.IdMaps[i], Spot(i, outcome.Products.Count));
                foreach (var atom in outcome.Products[i].Graph.Atoms)
                {
                    var id = outcome.IdMaps[i][atom.Id];
                    after.Add(new ReactionAnimation.AtomPose { Id = id, Element = atom.Element, Position = placed[id] });
                }
                foreach (var bond in outcome.Products[i].Graph.Bonds)
                    afterBonds.Add((outcome.IdMaps[i][bond.AtomA], outcome.IdMaps[i][bond.AtomB]));
            }
            var ws = _ctx.Editor.Current;
            var reactants = new List<ReactionAnimation.AtomPose>();
            foreach (var pose in before.Values) if (ws.FindAtom(pose.Id) == null) reactants.Add(pose);
            var removedBonds = beforeBonds.FindAll(b => ws.FindAtom(b.Item1) == null);
            Animation.Play(reactants, removedBonds, after, afterBonds);
            _completed = true;
            Say("<b>New substances.</b> " + reaction.Explanation + " Undo restores the reactants.");
            RefreshLedger();
            LabAudio.Play(SoundCue.React, transform.position);
        }

        // Two per row, front row first; a lone model in a row is centered.
        static Vector3 Spot(int slot, int count)
        {
            int row = slot / 2;
            bool alone = slot == count - 1 && slot % 2 == 0;
            float x = alone ? 0f : slot % 2 == 0 ? -SpotX : SpotX;
            float z = count <= 2 ? (FrontZ + BackZ) / 2f : row == 0 ? FrontZ : BackZ;
            return new Vector3(x, SpotY, z);
        }

        // Returns the world pose given to each new atom id.
        Dictionary<string, Vector3> Place(CompoundDefinition compound, IReadOnlyDictionary<string, string> idMap, Vector3 spot)
        {
            var placed = new Dictionary<string, Vector3>();
            foreach (var pair in ComparisonStand.LayOut(compound, spot))
            {
                var world = transform.TransformPoint(pair.Value);
                _ctx.Workspace.SetPose(idMap[pair.Key], world);
                placed[idMap[pair.Key]] = world;
            }
            return placed;
        }

        // Shown on the board; a flashed tooltip would cover the tray.
        void Say(string text)
        {
            _statusText = text;
            _status.text = text;
        }

        void Refresh()
        {
            var reaction = Selected;
            _equation.text = reaction != null ? "<b>" + ReactionLedger.Equation(reaction, _ctx.Content.Catalog) + "</b>" : "No reactions";
            _status.text = _statusText;
            RefreshLedger();
        }

        void RefreshLedger()
        {
            var reaction = Selected;
            if (reaction == null)
            {
                _ledger.text = "";
                return;
            }
            var catalog = _ctx.Content.Catalog;
            var left = ReactionLedger.Tally(reaction.Reactants, catalog);
            var right = ReactionLedger.Tally(reaction.Products, catalog);
            var arrow = ReactionLedger.Arrow;
            var text = new System.Text.StringBuilder($"<b>Atoms</b>  before {arrow} after\n");
            foreach (var element in ReactionLedger.Union(left, right))
                text.Append($"{element}  {left.Count(element)} {arrow} {right.Count(element)}" +
                            (left.Count(element) == right.Count(element) ? "  same\n" : "\n"));
            text.Append($"Charge  {left.Charge} {arrow} {right.Charge}" + (left.Charge == right.Charge ? "  same\n" : "\n"));
            if (_completed)
            {
                text.Append("<b>Products ready</b>\n");
                foreach (var term in reaction.Products)
                    text.Append(term.Count).Append(" × ").Append(ReactionLedger.Formula(catalog.Find(term.CompoundId))).Append('\n');
                _ledger.text = text.ToString();
                Highlight(new List<ModelSnapshot>());
                return;
            }
            text.Append("<b>Highlighted inputs</b>\n");

            _ctx.Reactions.Match(reaction, Candidates(), out var selected, out var missing);
            Highlight(selected);
            foreach (var term in reaction.Reactants)
            {
                missing.TryGetValue(term.CompoundId, out var lacking);
                int have = term.Count - lacking;
                var compound = catalog.Find(term.CompoundId);
                var formula = compound != null
                    ? ReactionLedger.Formula(compound)
                    : term.CompoundId;
                // Filled dot when present, empty box when missing: shape and words, not color.
                text.Append(have >= term.Count ? "• " : "□ ").Append($"{formula}  {have} of {term.Count}\n");
            }
            _ledger.text = text.ToString();
        }

        void Highlight(List<ModelSnapshot> selected)
        {
            while (_inputRings.Count < selected.Count)
            {
                var ring = Shapes.Empty("Selected reaction input", transform).AddComponent<LineRenderer>();
                ring.sharedMaterial = _ctx.Theme.tether;
                ring.useWorldSpace = true;
                ring.loop = true;
                ring.positionCount = 32;
                ring.widthMultiplier = 0.002f;
                ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _inputRings.Add(ring);
            }
            for (int i = 0; i < _inputRings.Count; i++)
            {
                var ring = _inputRings[i];
                ring.enabled = i < selected.Count;
                if (!ring.enabled) continue;
                var center = Vector3.zero;
                foreach (var atom in selected[i].Atoms) center += _ctx.Workspace.AtomPosition(atom.Id);
                center /= selected[i].Atoms.Count;
                center = transform.InverseTransformPoint(center);
                center.y = 0.014f;
                for (int point = 0; point < 32; point++)
                {
                    float angle = point * Mathf.PI * 2f / 32f;
                    ring.SetPosition(point, transform.TransformPoint(center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * 0.035f));
                }
            }
        }
    }
}
