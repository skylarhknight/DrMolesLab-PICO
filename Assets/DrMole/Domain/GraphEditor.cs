using System;
using System.Collections.Generic;

namespace DrMole.Domain
{
    public abstract class GraphCommand
    {
        public sealed class AddAtom : GraphCommand
        {
            public Element Element { get; }
            public AddAtom(Element element) { Element = element; }
        }

        public sealed class RemoveAtom : GraphCommand
        {
            public string AtomId { get; }
            public RemoveAtom(string atomId) { AtomId = atomId; }
        }

        public sealed class AddBond : GraphCommand
        {
            public string AtomA { get; }
            public string AtomB { get; }
            public AddBond(string atomA, string atomB) { AtomA = atomA; AtomB = atomB; }
        }

        public sealed class RemoveBond : GraphCommand
        {
            public string BondId { get; }
            public RemoveBond(string bondId) { BondId = bondId; }
        }

        // CHEM07: makes a covalent bond single, double or triple. Ionic links keep their charge order.
        public sealed class SetBondOrder : GraphCommand
        {
            public string BondId { get; }
            public int Order { get; }
            public SetBondOrder(string bondId, int order) { BondId = bondId; Order = order; }
        }

        // Loads an in-app preset; not an arbitrary-file import.
        public sealed class AddModel : GraphCommand
        {
            public MolecularGraph Model { get; }
            public AddModel(MolecularGraph model) { Model = model; }
        }

        // F11: removes reactant atoms and adds product models in one revision, so one Undo restores the
        // reactants. All-or-nothing: an unknown atom or invalid product leaves the workspace unchanged.
        public sealed class Replace : GraphCommand
        {
            public IReadOnlyList<string> RemoveAtomIds { get; }
            public IReadOnlyList<MolecularGraph> AddModels { get; }
            public Replace(IReadOnlyList<string> removeAtomIds, IReadOnlyList<MolecularGraph> addModels)
            {
                RemoveAtomIds = removeAtomIds ?? Array.Empty<string>();
                AddModels = addModels ?? Array.Empty<MolecularGraph>();
            }
        }

        // Replaces the whole workspace with a validated saved graph in one revision (discovery restore).
        public sealed class Restore : GraphCommand
        {
            public MolecularGraph Workspace { get; }
            public Restore(MolecularGraph workspace) { Workspace = workspace; }
        }

        public sealed class Undo : GraphCommand { }
        public sealed class Reset : GraphCommand { }
    }

    public sealed class EditResult
    {
        public bool Ok => Error == ErrorCode.None;
        public ErrorCode Error { get; }
        public string Detail { get; }
        public WorkspaceSnapshot Workspace { get; }
        // Ids created by this command (new atom, new bond, or remapped preset atoms), in order.
        public IReadOnlyList<string> CreatedIds { get; }
        // AddModel/Restore only: source atom id -> new workspace atom id.
        public IReadOnlyDictionary<string, string> IdMap { get; }
        // Replace only: one source atom id -> new workspace atom id map per added model, in order.
        public IReadOnlyList<IReadOnlyDictionary<string, string>> IdMaps { get; }

        EditResult(ErrorCode error, string detail, WorkspaceSnapshot workspace,
            IReadOnlyList<string> created, IReadOnlyDictionary<string, string> idMap,
            IReadOnlyList<IReadOnlyDictionary<string, string>> idMaps = null)
        {
            Error = error;
            Detail = detail;
            Workspace = workspace;
            CreatedIds = created ?? Array.Empty<string>();
            IdMap = idMap ?? new Dictionary<string, string>();
            IdMaps = idMaps ?? Array.Empty<IReadOnlyDictionary<string, string>>();
        }

        public static EditResult Success(WorkspaceSnapshot workspace, IReadOnlyList<string> created = null,
            IReadOnlyDictionary<string, string> idMap = null,
            IReadOnlyList<IReadOnlyDictionary<string, string>> idMaps = null) =>
            new EditResult(ErrorCode.None, null, workspace, created, idMap, idMaps);

        public static EditResult Fail(ErrorCode error, string detail, WorkspaceSnapshot unchanged) =>
            new EditResult(error, detail, unchanged, null, null);
    }

    // Single-threaded, atomic graph editing (docs/CONTRACTS.md <mutation_rules>).
    // Callers marshal adapter callbacks onto the thread that owns the editor.
    public sealed class GraphEditor
    {
        readonly Stack<WorkspaceSnapshot> _history = new Stack<WorkspaceSnapshot>();
        int _nextAtom = 1;
        int _nextBond = 1;

        public WorkspaceSnapshot Current { get; private set; } = WorkspaceSnapshot.Empty;
        public bool CanUndo => _history.Count > 0;

        // A new or loaded lab starts without the previous lab's undo steps.
        public void ForgetHistory() => _history.Clear();

        public event Action<int> WorkspaceChanged;

        public EditResult Apply(GraphCommand command, int expectedRevision)
        {
            if (command == null) return EditResult.Fail(ErrorCode.InvalidGraph, "No command.", Current);
            if (expectedRevision != Current.Revision)
                return EditResult.Fail(ErrorCode.StaleRevision,
                    $"Expected revision {expectedRevision}, workspace is at {Current.Revision}.", Current);

            var result = Evaluate(command);
            if (!result.Ok) return result;

            if (command is GraphCommand.Undo) _history.Pop();
            else _history.Push(Current);
            Current = result.Workspace;
            WorkspaceChanged?.Invoke(Current.Revision);
            return result;
        }

        // Dry run: same validation as Apply without committing. Used to show only valid previews.
        public ErrorCode Validate(GraphCommand command)
        {
            int atom = _nextAtom, bond = _nextBond;
            var error = Evaluate(command).Error;
            _nextAtom = atom;
            _nextBond = bond;
            return error;
        }

        EditResult Evaluate(GraphCommand command)
        {
            var ws = Current;
            int next = ws.Revision + 1;
            switch (command)
            {
                case GraphCommand.AddAtom add:
                {
                    var atom = new Atom(NewAtomId(), add.Element);
                    var atoms = new List<Atom>(ws.Atoms) { atom };
                    return EditResult.Success(new WorkspaceSnapshot(next, atoms, ws.Bonds), new[] { atom.Id });
                }
                case GraphCommand.RemoveAtom remove:
                {
                    if (ws.FindAtom(remove.AtomId) == null)
                        return EditResult.Fail(ErrorCode.NotFound, $"Atom {remove.AtomId} not found.", ws);
                    var atoms = new List<Atom>();
                    foreach (var a in ws.Atoms) if (a.Id != remove.AtomId) atoms.Add(a);
                    var bonds = new List<Bond>();
                    foreach (var b in ws.Bonds) if (!b.Touches(remove.AtomId)) bonds.Add(b);
                    return EditResult.Success(new WorkspaceSnapshot(next, atoms, bonds));
                }
                case GraphCommand.AddBond addBond:
                {
                    var error = CheckBond(ws, addBond.AtomA, addBond.AtomB, out var detail);
                    if (error != ErrorCode.None) return EditResult.Fail(error, detail, ws);
                    // CHEM08: an ionic link carries every electron both ions can still transfer (Mg + O -> 2).
                    int order = ws.IsIonic(new Bond("probe", addBond.AtomA, addBond.AtomB))
                        ? Math.Min(ws.FreeConnections(addBond.AtomA), ws.FreeConnections(addBond.AtomB))
                        : 1;
                    var bond = new Bond(NewBondId(), addBond.AtomA, addBond.AtomB, order);
                    var bonds = new List<Bond>(ws.Bonds) { bond };
                    return EditResult.Success(new WorkspaceSnapshot(next, ws.Atoms, bonds), new[] { bond.Id });
                }
                case GraphCommand.RemoveBond removeBond:
                {
                    if (ws.FindBond(removeBond.BondId) == null)
                        return EditResult.Fail(ErrorCode.NotFound, $"Bond {removeBond.BondId} not found.", ws);
                    var bonds = new List<Bond>();
                    foreach (var b in ws.Bonds) if (b.Id != removeBond.BondId) bonds.Add(b);
                    return EditResult.Success(new WorkspaceSnapshot(next, ws.Atoms, bonds));
                }
                case GraphCommand.SetBondOrder setOrder:
                {
                    var existing = ws.FindBond(setOrder.BondId);
                    if (existing == null)
                        return EditResult.Fail(ErrorCode.NotFound, $"Bond {setOrder.BondId} not found.", ws);
                    var error = CheckOrder(ws, existing, setOrder.Order, out var detail);
                    if (error != ErrorCode.None) return EditResult.Fail(error, detail, ws);
                    var bonds = new List<Bond>();
                    foreach (var b in ws.Bonds)
                        bonds.Add(b.Id == existing.Id ? new Bond(b.Id, b.AtomA, b.AtomB, setOrder.Order) : b);
                    return EditResult.Success(new WorkspaceSnapshot(next, ws.Atoms, bonds));
                }
                case GraphCommand.AddModel addModel:
                    if (addModel.Model == null || addModel.Model.IsEmpty)
                        return EditResult.Fail(ErrorCode.InvalidGraph, "Preset model is empty.", ws);
                    return EvaluateMerge(ws, ws, addModel.Model, next);
                case GraphCommand.Replace replace:
                    return EvaluateReplace(ws, replace, next);
                case GraphCommand.Restore restore:
                    if (restore.Workspace == null)
                        return EditResult.Fail(ErrorCode.InvalidGraph, "Nothing to restore.", ws);
                    return EvaluateMerge(ws, WorkspaceSnapshot.Empty, restore.Workspace, next);
                case GraphCommand.Undo _:
                {
                    if (_history.Count == 0)
                        return EditResult.Fail(ErrorCode.UnsupportedOperation, "Nothing to undo.", ws);
                    // Restores prior content but the revision still moves forward, so old previews stay stale.
                    var prior = _history.Peek();
                    return EditResult.Success(new WorkspaceSnapshot(next, prior.Atoms, prior.Bonds));
                }
                case GraphCommand.Reset _:
                    return EditResult.Success(new WorkspaceSnapshot(next, null, null));
                default:
                    return EditResult.Fail(ErrorCode.UnsupportedOperation, $"Unknown command {command.GetType().Name}.", ws);
            }
        }

        EditResult EvaluateReplace(WorkspaceSnapshot ws, GraphCommand.Replace replace, int next)
        {
            var remove = new HashSet<string>();
            foreach (var id in replace.RemoveAtomIds)
            {
                if (ws.FindAtom(id) == null)
                    return EditResult.Fail(ErrorCode.NotFound, $"Atom {id} not found.", ws);
                remove.Add(id);
            }
            foreach (var model in replace.AddModels)
            {
                if (model == null || model.IsEmpty)
                    return EditResult.Fail(ErrorCode.InvalidGraph, "Product model is empty.", ws);
                var error = ValidateGraph(model, out var detail);
                if (error != ErrorCode.None) return EditResult.Fail(error, detail, ws);
            }

            var atoms = new List<Atom>();
            foreach (var a in ws.Atoms) if (!remove.Contains(a.Id)) atoms.Add(a);
            var bonds = new List<Bond>();
            foreach (var b in ws.Bonds) if (!remove.Contains(b.AtomA) && !remove.Contains(b.AtomB)) bonds.Add(b);
            var created = new List<string>();
            var maps = new List<IReadOnlyDictionary<string, string>>();
            foreach (var model in replace.AddModels)
            {
                var map = new Dictionary<string, string>();
                foreach (var atom in model.Atoms)
                {
                    var id = NewAtomId();
                    map[atom.Id] = id;
                    atoms.Add(new Atom(id, atom.Element));
                    created.Add(id);
                }
                foreach (var bond in model.Bonds)
                    bonds.Add(new Bond(NewBondId(), map[bond.AtomA], map[bond.AtomB], bond.Order));
                maps.Add(map);
            }
            return EditResult.Success(new WorkspaceSnapshot(next, atoms, bonds), created, null, maps);
        }

        // Validates model and adds it to the base graph with fresh ids; failure leaves ws unchanged.
        EditResult EvaluateMerge(WorkspaceSnapshot ws, MolecularGraph baseGraph, MolecularGraph model, int next)
        {
            var graphError = ValidateGraph(model, out var detail);
            if (graphError != ErrorCode.None) return EditResult.Fail(graphError, detail, ws);

            var map = new Dictionary<string, string>();
            var atoms = new List<Atom>(baseGraph.Atoms);
            var created = new List<string>();
            foreach (var atom in model.Atoms)
            {
                var id = NewAtomId();
                map[atom.Id] = id;
                atoms.Add(new Atom(id, atom.Element));
                created.Add(id);
            }
            var bonds = new List<Bond>(baseGraph.Bonds);
            foreach (var bond in model.Bonds)
                bonds.Add(new Bond(NewBondId(), map[bond.AtomA], map[bond.AtomB], bond.Order));
            return EditResult.Success(new WorkspaceSnapshot(next, atoms, bonds), created, map);
        }

        static ErrorCode CheckBond(MolecularGraph graph, string a, string b, out string detail)
        {
            detail = null;
            if (graph.FindAtom(a) == null || graph.FindAtom(b) == null)
            {
                detail = "Bond endpoint not found.";
                return ErrorCode.NotFound;
            }
            if (a == b)
            {
                detail = "An atom cannot bond to itself.";
                return ErrorCode.InvalidGraph;
            }
            if (graph.FindBondBetween(a, b) != null)
            {
                detail = "These atoms are already connected.";
                return ErrorCode.InvalidGraph;
            }
            if (!ConnectionRules.CanLink(graph.FindAtom(a).Element, graph.FindAtom(b).Element))
            {
                detail = "These elements do not link in this lab's rules.";
                return ErrorCode.InvalidGraph;
            }
            if (graph.FreeConnections(a) < 1 || graph.FreeConnections(b) < 1)
            {
                detail = "No free connection site in this model's rules.";
                return ErrorCode.InvalidGraph;
            }
            return ErrorCode.None;
        }

        static ErrorCode CheckOrder(MolecularGraph graph, Bond bond, int order, out string detail)
        {
            detail = null;
            if (graph.IsIonic(bond))
            {
                detail = "An ionic link's charge is set by its ions.";
                return ErrorCode.UnsupportedOperation;
            }
            if (order < 1 || order > ConnectionRules.MaxBondOrder)
            {
                detail = "Bonds are single, double or triple.";
                return ErrorCode.InvalidGraph;
            }
            int extra = order - bond.Order;
            if (graph.FreeConnections(bond.AtomA) < extra || graph.FreeConnections(bond.AtomB) < extra)
            {
                detail = "No free connection site for another bond here.";
                return ErrorCode.InvalidGraph;
            }
            return ErrorCode.None;
        }

        // The next order a pinch gives this bond: up while both atoms have room, then back to single.
        // Returns 0 when the bond cannot change (ionic, missing, or a single bond with no room to grow).
        public static int NextBondOrder(MolecularGraph graph, string bondId)
        {
            var bond = graph.FindBond(bondId);
            if (bond == null || graph.IsIonic(bond)) return 0;
            for (int order = bond.Order + 1; order <= ConnectionRules.MaxBondOrder; order++)
                if (CheckOrder(graph, bond, order, out _) == ErrorCode.None) return order;
            return bond.Order == 1 ? 0 : 1;
        }

        // Full structural validation for presets and restored graphs.
        public static ErrorCode ValidateGraph(MolecularGraph graph, out string detail)
        {
            detail = null;
            var ids = new HashSet<string>();
            foreach (var atom in graph.Atoms)
            {
                if (!ids.Add(atom.Id))
                {
                    detail = $"Duplicate atom id {atom.Id}.";
                    return ErrorCode.InvalidGraph;
                }
            }
            var pairs = new HashSet<string>();
            var bondIds = new HashSet<string>();
            foreach (var bond in graph.Bonds)
            {
                if (!bondIds.Add(bond.Id))
                {
                    detail = $"Duplicate bond id {bond.Id}.";
                    return ErrorCode.InvalidGraph;
                }
                if (bond.Order < 1 || bond.Order > ConnectionRules.MaxBondOrder)
                {
                    detail = "Bonds are single, double or triple.";
                    return ErrorCode.InvalidGraph;
                }
                if (!ids.Contains(bond.AtomA) || !ids.Contains(bond.AtomB))
                {
                    detail = $"Bond {bond.Id} has a missing endpoint.";
                    return ErrorCode.InvalidGraph;
                }
                if (!ConnectionRules.CanLink(graph.FindAtom(bond.AtomA).Element, graph.FindAtom(bond.AtomB).Element))
                {
                    detail = $"Bond {bond.Id} links elements this lab does not link.";
                    return ErrorCode.InvalidGraph;
                }
                if (bond.AtomA == bond.AtomB)
                {
                    detail = $"Bond {bond.Id} is a self-bond.";
                    return ErrorCode.InvalidGraph;
                }
                var key = string.CompareOrdinal(bond.AtomA, bond.AtomB) < 0
                    ? bond.AtomA + "|" + bond.AtomB
                    : bond.AtomB + "|" + bond.AtomA;
                if (!pairs.Add(key))
                {
                    detail = $"Duplicate bond between {bond.AtomA} and {bond.AtomB}.";
                    return ErrorCode.InvalidGraph;
                }
            }
            foreach (var atom in graph.Atoms)
            {
                if (graph.FreeConnections(atom.Id) < 0)
                {
                    detail = $"Atom {atom.Id} exceeds its connection limit.";
                    return ErrorCode.InvalidGraph;
                }
            }
            return ErrorCode.None;
        }

        string NewAtomId() => "a" + _nextAtom++;
        string NewBondId() => "b" + _nextBond++;
    }
}
