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

        // Loads an in-app preset; not an arbitrary-file import.
        public sealed class AddModel : GraphCommand
        {
            public MolecularGraph Model { get; }
            public AddModel(MolecularGraph model) { Model = model; }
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

        EditResult(ErrorCode error, string detail, WorkspaceSnapshot workspace,
            IReadOnlyList<string> created, IReadOnlyDictionary<string, string> idMap)
        {
            Error = error;
            Detail = detail;
            Workspace = workspace;
            CreatedIds = created ?? Array.Empty<string>();
            IdMap = idMap ?? new Dictionary<string, string>();
        }

        public static EditResult Success(WorkspaceSnapshot workspace, IReadOnlyList<string> created = null,
            IReadOnlyDictionary<string, string> idMap = null) =>
            new EditResult(ErrorCode.None, null, workspace, created, idMap);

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
                    var bond = new Bond(NewBondId(), addBond.AtomA, addBond.AtomB);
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
                case GraphCommand.AddModel addModel:
                    if (addModel.Model == null || addModel.Model.IsEmpty)
                        return EditResult.Fail(ErrorCode.InvalidGraph, "Preset model is empty.", ws);
                    return EvaluateMerge(ws, ws, addModel.Model, next);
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
            if (graph.FreeConnections(a) < 1 || graph.FreeConnections(b) < 1)
            {
                detail = "No free connection site in this model's rules.";
                return ErrorCode.InvalidGraph;
            }
            return ErrorCode.None;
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
                if (bond.Order != 1)
                {
                    detail = "Only single bonds are supported.";
                    return ErrorCode.InvalidGraph;
                }
                if (!ids.Contains(bond.AtomA) || !ids.Contains(bond.AtomB))
                {
                    detail = $"Bond {bond.Id} has a missing endpoint.";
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
