using System;
using System.Collections.Generic;

namespace DrMole.Domain
{
    public abstract class GraphCommand
    {
        // Charge selects the atom's local state (Na+ from a dispenser); it must be a supported LocalStates row.
        public sealed class AddAtom : GraphCommand
        {
            public Element Element { get; }
            public int Charge { get; }
            public AddAtom(Element element, int charge = 0) { Element = element; Charge = charge; }
        }

        public sealed class RemoveAtom : GraphCommand
        {
            public string AtomId { get; }
            public RemoveAtom(string atomId) { AtomId = atomId; }
        }

        // Explicit disposal of the complete connected model containing this atom. The caller retains
        // the revision from its confirmed interaction; poses and animation never decide membership.
        public sealed class RemoveModel : GraphCommand
        {
            public string AtomId { get; }
            public RemoveModel(string atomId) { AtomId = atomId; }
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

        // CHEM11: the only edit that changes an atom's explicit charge. Undoable like any other edit.
        public sealed class SetCharge : GraphCommand
        {
            public string AtomId { get; }
            public int Charge { get; }
            public SetCharge(string atomId, int charge) { AtomId = atomId; Charge = charge; }
        }

        // CHEM11 G3: specifies (sign +1/-1) or clears (sign 0) the configuration of one stereo unit. The only edit
        // that creates or changes stereo identity; never inferred from a pose by the editor.
        public sealed class SetStereo : GraphCommand
        {
            public StereoKind Kind { get; }
            public IReadOnlyList<string> Atoms { get; }
            public int Sign { get; }
            public SetStereo(StereoKind kind, IReadOnlyList<string> atoms, int sign) { Kind = kind; Atoms = atoms; Sign = sign; }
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
        // Reapplies the last undone edit. Any other edit clears what can be redone.
        public sealed class Redo : GraphCommand { }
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
        readonly Stack<WorkspaceSnapshot> _future = new Stack<WorkspaceSnapshot>();
        int _nextAtom = 1;
        int _nextBond = 1;

        public WorkspaceSnapshot Current { get; private set; } = WorkspaceSnapshot.Empty;
        public bool CanUndo => _history.Count > 0;
        public bool CanRedo => _future.Count > 0;
        // The command of the latest committed edit (read by WorkspaceChanged listeners such as F09 hints).
        public GraphCommand LastCommand { get; private set; }

        // A new or loaded lab starts without the previous lab's undo or redo steps.
        public void ForgetHistory()
        {
            _history.Clear();
            _future.Clear();
        }

        public event Action<int> WorkspaceChanged;

        public EditResult Apply(GraphCommand command, int expectedRevision)
        {
            if (command == null) return EditResult.Fail(ErrorCode.InvalidGraph, "No command.", Current);
            if (expectedRevision != Current.Revision)
                return EditResult.Fail(ErrorCode.StaleRevision,
                    $"Expected revision {expectedRevision}, workspace is at {Current.Revision}.", Current);

            var result = Evaluate(command);
            if (!result.Ok) return result;

            if (command is GraphCommand.Undo)
            {
                _future.Push(Current);
                _history.Pop();
            }
            else if (command is GraphCommand.Redo)
            {
                _history.Push(Current);
                _future.Pop();
            }
            else
            {
                _history.Push(Current);
                _future.Clear();
            }
            Current = result.Workspace;
            LastCommand = command;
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
                    if (LocalStates.Find(add.Element, add.Charge) == null)
                        return EditResult.Fail(ErrorCode.UnsupportedStructure,
                            $"{LocalStates.Label(add.Element, add.Charge)} is not a supported state in this lab.", ws);
                    var atom = new Atom(NewAtomId(), add.Element, add.Charge);
                    var atoms = new List<Atom>(ws.Atoms) { atom };
                    return EditResult.Success(new WorkspaceSnapshot(next, atoms, ws.Bonds, ws.Stereo), new[] { atom.Id });
                }
                case GraphCommand.RemoveAtom remove:
                {
                    if (ws.FindAtom(remove.AtomId) == null)
                        return EditResult.Fail(ErrorCode.NotFound, $"Atom {remove.AtomId} not found.", ws);
                    var atoms = new List<Atom>();
                    foreach (var a in ws.Atoms) if (a.Id != remove.AtomId) atoms.Add(a);
                    var bonds = new List<Bond>();
                    foreach (var b in ws.Bonds) if (!b.Touches(remove.AtomId)) bonds.Add(b);
                    return EditResult.Success(new WorkspaceSnapshot(next, atoms, bonds, ws.Stereo));
                }
                case GraphCommand.RemoveModel removeModel:
                {
                    var model = ws.ComponentOf(removeModel.AtomId);
                    if (model == null)
                        return EditResult.Fail(ErrorCode.NotFound, $"Atom {removeModel.AtomId} not found.", ws);
                    var ids = new string[model.Atoms.Count];
                    for (int i = 0; i < model.Atoms.Count; i++) ids[i] = model.Atoms[i].Id;
                    // Reuse atomic filtering and stereo retention; Apply records RemoveModel as one edit.
                    return EvaluateReplace(ws, new GraphCommand.Replace(ids, null), next);
                }
                case GraphCommand.AddBond addBond:
                {
                    var error = ChemistryRules.JoinKind(ws, addBond.AtomA, addBond.AtomB, out var kind, out var detail);
                    if (error != ErrorCode.None) return EditResult.Fail(error, detail, ws);
                    // Joining never transfers electrons: an ionic association links ions that are already charged.
                    string donor = kind == BondKind.Coordinate ? ChemistryRules.Donor(ws, addBond.AtomA, addBond.AtomB) : null;
                    var bond = kind == BondKind.Ionic
                        ? Bond.Association(NewBondId(), addBond.AtomA, addBond.AtomB)
                        : donor != null
                            ? Bond.Coordinate(NewBondId(), donor, donor == addBond.AtomA ? addBond.AtomB : addBond.AtomA)
                            : new Bond(NewBondId(), addBond.AtomA, addBond.AtomB);
                    var bonds = new List<Bond>(ws.Bonds) { bond };
                    return EditResult.Success(new WorkspaceSnapshot(next, ws.Atoms, bonds, ws.Stereo), new[] { bond.Id });
                }
                case GraphCommand.RemoveBond removeBond:
                {
                    if (ws.FindBond(removeBond.BondId) == null)
                        return EditResult.Fail(ErrorCode.NotFound, $"Bond {removeBond.BondId} not found.", ws);
                    var bonds = new List<Bond>();
                    foreach (var b in ws.Bonds) if (b.Id != removeBond.BondId) bonds.Add(b);
                    return EditResult.Success(new WorkspaceSnapshot(next, ws.Atoms, bonds, ws.Stereo));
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
                    return EditResult.Success(new WorkspaceSnapshot(next, ws.Atoms, bonds, ws.Stereo));
                }
                case GraphCommand.SetCharge setCharge:
                {
                    var error = ChemistryRules.CheckCharge(ws, setCharge.AtomId, setCharge.Charge, out var detail);
                    if (error != ErrorCode.None) return EditResult.Fail(error, detail, ws);
                    var atoms = new List<Atom>();
                    foreach (var a in ws.Atoms)
                        atoms.Add(a.Id == setCharge.AtomId ? new Atom(a.Id, a.Element, setCharge.Charge) : a);
                    return EditResult.Success(new WorkspaceSnapshot(next, atoms, ws.Bonds, ws.Stereo));
                }
                case GraphCommand.SetStereo setStereo:
                {
                    if (setStereo.Atoms == null || setStereo.Atoms.Count != 4 || setStereo.Sign < -1 || setStereo.Sign > 1)
                        return EditResult.Fail(ErrorCode.InvalidGraph, "A stereo unit names four atoms and a sign.", ws);
                    var unit = new StereoSpec(setStereo.Kind, setStereo.Atoms, setStereo.Sign == 0 ? 1 : setStereo.Sign);
                    if (!StereoRules.IsValid(ws, unit))
                        return EditResult.Fail(ErrorCode.InvalidGraph, "This is not a stereocenter or stereo double bond in the current model.", ws);
                    var stereo = new List<StereoSpec>();
                    foreach (var spec in ws.Stereo) if (spec.Key != unit.Key) stereo.Add(spec);
                    if (setStereo.Sign != 0) stereo.Add(unit);
                    else if (stereo.Count == ws.Stereo.Count)
                        return EditResult.Fail(ErrorCode.UnsupportedOperation, "This stereo unit is already unspecified.", ws);
                    return EditResult.Success(new WorkspaceSnapshot(next, ws.Atoms, ws.Bonds, stereo));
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
                    return EditResult.Success(new WorkspaceSnapshot(next, prior.Atoms, prior.Bonds, prior.Stereo));
                }
                case GraphCommand.Redo _:
                {
                    if (_future.Count == 0)
                        return EditResult.Fail(ErrorCode.UnsupportedOperation, "Nothing to redo.", ws);
                    var undone = _future.Peek();
                    return EditResult.Success(new WorkspaceSnapshot(next, undone.Atoms, undone.Bonds, undone.Stereo));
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
            var stereo = new List<StereoSpec>(ws.Stereo);
            foreach (var model in replace.AddModels)
            {
                var map = new Dictionary<string, string>();
                foreach (var atom in model.Atoms)
                {
                    var id = NewAtomId();
                    map[atom.Id] = id;
                    atoms.Add(new Atom(id, atom.Element, atom.Charge));
                    created.Add(id);
                }
                foreach (var bond in model.Bonds)
                    bonds.Add(new Bond(NewBondId(), map[bond.AtomA], map[bond.AtomB], bond.Order, bond.Kind));
                foreach (var spec in model.Stereo) stereo.Add(spec.Remap(map));
                maps.Add(map);
            }
            return EditResult.Success(new WorkspaceSnapshot(next, atoms, bonds, stereo), created, null, maps);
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
                atoms.Add(new Atom(id, atom.Element, atom.Charge));
                created.Add(id);
            }
            var bonds = new List<Bond>(baseGraph.Bonds);
            foreach (var bond in model.Bonds)
                bonds.Add(new Bond(NewBondId(), map[bond.AtomA], map[bond.AtomB], bond.Order, bond.Kind));
            var stereo = new List<StereoSpec>(baseGraph.Stereo);
            foreach (var spec in model.Stereo) stereo.Add(spec.Remap(map));
            return EditResult.Success(new WorkspaceSnapshot(next, atoms, bonds, stereo), created, map);
        }

        static ErrorCode CheckOrder(MolecularGraph graph, Bond bond, int order, out string detail)
        {
            detail = null;
            if (graph.IsIonic(bond))
            {
                detail = "An ionic link's charge is set by its ions.";
                return ErrorCode.UnsupportedOperation;
            }
            if (bond.Kind == BondKind.Coordinate)
            {
                detail = "A coordinate bond is one shared lone pair.";
                return ErrorCode.UnsupportedOperation;
            }
            if (order < 1 || order > ConnectionRules.MaxBondOrder)
            {
                detail = "Bonds are single, double or triple.";
                return ErrorCode.InvalidGraph;
            }
            int extra = order - bond.Order;
            if (extra > 0 && (!LocalStates.CanHold(graph, bond.AtomA, extra, null) || !LocalStates.CanHold(graph, bond.AtomB, extra, null)))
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
            if (bond == null || bond.Kind != BondKind.Covalent) return 0;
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
                if (bond.Kind == BondKind.Covalent ? bond.Order < 1 || bond.Order > ConnectionRules.MaxBondOrder
                        : bond.Kind == BondKind.Coordinate ? bond.Order != 1
                        : bond.Order != 0)
                {
                    detail = "Bonds are single, double or triple; coordinate bonds single; ionic links have no bond order.";
                    return ErrorCode.InvalidGraph;
                }
                if (!ids.Contains(bond.AtomA) || !ids.Contains(bond.AtomB))
                {
                    detail = $"Bond {bond.Id} has a missing endpoint.";
                    return ErrorCode.InvalidGraph;
                }
                if (bond.Kind == BondKind.Ionic && graph.Charge(bond.AtomA) * graph.Charge(bond.AtomB) >= 0)
                {
                    detail = $"Ionic link {bond.Id} does not join a cation and an anion.";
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
                var state = LocalStates.Find(atom.Element, atom.Charge);
                // Unlisted charged states come only from legacy partial ionic saves (Mg+ with one Cl-); they keep the
                // legacy budget, accept no new joins, and analysis reports them Unsupported.
                bool fits = state != null
                    ? LocalStates.CanHold(graph, atom.Id, 0, null) && graph.Donated(atom.Id) <= 1
                    : atom.Charge != 0 && Math.Abs(atom.Charge) <= ConnectionRules.MaxBondOrder
                      && graph.Degree(atom.Id) + graph.Associations(atom.Id) <= ConnectionRules.MaxConnections(atom.Element);
                if (!fits)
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
