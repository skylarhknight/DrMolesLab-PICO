using System;
using System.Collections.Generic;

namespace DrMole.Domain
{
    // CHEM11 / docs/CHEMISTRY.md G1: local-state rules and analysis. Graph validity, construction completeness,
    // geometry support and recognition are separate answers. Nothing here predicts stability, reactions,
    // partial charges or measured properties, and nothing here reads the catalog.

    // Whether the shared model can estimate this local shape. Supported meets the qualitative model only;
    // it is never a measured structure.
    public enum GeometrySupport { Supported, Approximate, Unsupported }

    // Ideal VSEPR class from steric domains (covalent neighbors + lone pairs) [C01]. None: fewer than two
    // neighbors (no angle) or no class for this state.
    public enum ShapeClass { None, Linear, TrigonalPlanar, Bent, Tetrahedral, TrigonalPyramidal }

    // One allowed local state. ValenceUnits: covalent bond-order sum when complete; a double bond uses two units
    // but one neighbor direction. IonicSlots: CHEM08 assembly associations the ion may take (optional, not sites).
    public sealed class LocalState
    {
        public Element Element { get; }
        public int Charge { get; }
        public int ValenceUnits { get; }
        public int IonicSlots { get; }
        public string Source { get; }

        public LocalState(Element element, int charge, int valenceUnits, int ionicSlots, string source)
        {
            Element = element;
            Charge = charge;
            ValenceUnits = valenceUnits;
            IonicSlots = ionicSlots;
            Source = source;
        }

        // Electron bookkeeping for the complete state: valence electrons - formal charge - bond-order sum [C02].
        public int NonbondingElectrons => LocalStates.ValenceElectrons(Element) - Charge - ValenceUnits;
    }

    public static class LocalStates
    {
        // Bump when a row changes meaning; saves record it and newer saves are protected from overwrite.
        public const int RuleVersion = 1;

        // Neutral rows equal the legacy CHEM01/06 budgets. Charged rows are explicit examples, not a rule that
        // any charge is allowed. Neutral metals are isolated atoms: they join only as cations.
        static readonly LocalState[] Table =
        {
            new LocalState(Element.H, 0, 1, 0, "CHEM01"),
            new LocalState(Element.H, -1, 0, 1, "CHEM08 hydride"),
            new LocalState(Element.B, 0, 3, 0, "C06 electron deficient"),
            new LocalState(Element.C, 0, 4, 0, "CHEM01"),
            new LocalState(Element.Si, 0, 4, 0, "CHEM06"),
            new LocalState(Element.Ge, 0, 4, 0, "CHEM07"),
            new LocalState(Element.N, 0, 3, 0, "CHEM06"),
            new LocalState(Element.N, 1, 4, 1, "C02 ammonium-type"),
            new LocalState(Element.N, -3, 0, 3, "CHEM08 nitride"),
            new LocalState(Element.P, 0, 3, 0, "CHEM06"),
            new LocalState(Element.As, 0, 3, 0, "CHEM07"),
            new LocalState(Element.O, 0, 2, 0, "CHEM01"),
            new LocalState(Element.O, -1, 1, 1, "C02 hydroxide-type"),
            new LocalState(Element.O, -2, 0, 2, "CHEM08 oxide"),
            new LocalState(Element.S, 0, 2, 0, "CHEM06"),
            new LocalState(Element.S, -2, 0, 2, "CHEM08 sulfide"),
            new LocalState(Element.Se, 0, 2, 0, "CHEM06"),
            new LocalState(Element.Se, -2, 0, 2, "CHEM08 selenide"),
            new LocalState(Element.Te, 0, 2, 0, "CHEM07"),
            new LocalState(Element.Te, -2, 0, 2, "CHEM08 telluride"),
            new LocalState(Element.F, 0, 1, 0, "CHEM06"),
            new LocalState(Element.F, -1, 0, 1, "CHEM08 fluoride"),
            new LocalState(Element.Cl, 0, 1, 0, "CHEM06"),
            new LocalState(Element.Cl, -1, 0, 1, "CHEM08 chloride"),
            new LocalState(Element.Br, 0, 1, 0, "CHEM06"),
            new LocalState(Element.Br, -1, 0, 1, "CHEM08 bromide"),
            new LocalState(Element.I, 0, 1, 0, "CHEM06"),
            new LocalState(Element.I, -1, 0, 1, "CHEM08 iodide"),
            new LocalState(Element.Li, 0, 0, 0, "isolated atom"),
            new LocalState(Element.Li, 1, 0, 1, "CHEM08 cation"),
            new LocalState(Element.Na, 0, 0, 0, "isolated atom"),
            new LocalState(Element.Na, 1, 0, 1, "CHEM08 cation"),
            new LocalState(Element.K, 0, 0, 0, "isolated atom"),
            new LocalState(Element.K, 1, 0, 1, "CHEM08 cation"),
            new LocalState(Element.Mg, 0, 0, 0, "isolated atom"),
            new LocalState(Element.Mg, 2, 0, 2, "CHEM08 cation"),
            new LocalState(Element.Al, 0, 0, 0, "isolated atom"),
            new LocalState(Element.Al, 3, 0, 3, "CHEM08 cation"),
        };

        public static IReadOnlyList<LocalState> All => Table;

        public static LocalState Find(Element element, int charge)
        {
            for (int i = 0; i < Table.Length; i++)
                if (Table[i].Element == element && Table[i].Charge == charge) return Table[i];
            return null;
        }

        // Supported charges in table order (neutral first).
        public static List<int> Charges(Element element)
        {
            var charges = new List<int>();
            foreach (var state in Table)
                if (state.Element == element) charges.Add(state.Charge);
            return charges;
        }

        // The state a periodic-table dispenser starts with: neutral, except metals, which connect only as cations.
        public static int DefaultCharge(Element element) =>
            ConnectionRules.IsMetal(element) ? ConnectionRules.MaxConnections(element) : 0;

        public static int ValenceElectrons(Element element)
        {
            switch (element)
            {
                case Element.H:
                case Element.Li:
                case Element.Na:
                case Element.K: return 1;
                case Element.Mg: return 2;
                case Element.B:
                case Element.Al: return 3;
                case Element.C:
                case Element.Si:
                case Element.Ge: return 4;
                case Element.N:
                case Element.P:
                case Element.As: return 5;
                case Element.O:
                case Element.S:
                case Element.Se:
                case Element.Te: return 6;
                case Element.F:
                case Element.Cl:
                case Element.Br:
                case Element.I: return 7;
                default: throw new ArgumentOutOfRangeException(nameof(element));
            }
        }

        public static int Period(Element element)
        {
            switch (element)
            {
                case Element.H: return 1;
                case Element.Li:
                case Element.B:
                case Element.C:
                case Element.N:
                case Element.O:
                case Element.F: return 2;
                case Element.Na:
                case Element.Mg:
                case Element.Al:
                case Element.Si:
                case Element.P:
                case Element.S:
                case Element.Cl: return 3;
                case Element.K:
                case Element.Ge:
                case Element.As:
                case Element.Se:
                case Element.Br: return 4;
                case Element.Te:
                case Element.I: return 5;
                default: throw new ArgumentOutOfRangeException(nameof(element));
            }
        }

        // "Cl", "Na<sup>+</sup>", "O<sup>2-</sup>" (ASCII minus: static font atlas).
        public static string Label(Element element, int charge)
        {
            if (charge == 0) return element.ToString();
            int size = Math.Abs(charge);
            return $"{element}<sup>{(size > 1 ? size.ToString() : "")}{(charge > 0 ? "+" : "-")}</sup>";
        }
    }

    // Join, charge and validity rules over local states. GraphEditor validation and join previews both call these.
    public static class ChemistryRules
    {
        // A join is covalent when both atoms have an open valence unit; otherwise an ionic association when the
        // atoms carry opposite explicit charges and both can take one. A join never changes a charge.
        public static ErrorCode JoinKind(MolecularGraph graph, string a, string b, out BondKind kind, out string detail)
        {
            kind = BondKind.Covalent;
            detail = null;
            var atomA = graph.FindAtom(a);
            var atomB = graph.FindAtom(b);
            if (atomA == null || atomB == null)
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
            if (graph.FreeConnections(a) > 0 && graph.FreeConnections(b) > 0) return ErrorCode.None;
            if (atomA.Charge * atomB.Charge < 0 && graph.FreeIonicSlots(a) > 0 && graph.FreeIonicSlots(b) > 0)
            {
                kind = BondKind.Ionic;
                return ErrorCode.None;
            }
            bool metal = ConnectionRules.IsMetal(atomA.Element) || ConnectionRules.IsMetal(atomB.Element);
            bool fullA = graph.FreeConnections(a) <= 0, fullB = graph.FreeConnections(b) <= 0;
            detail = metal && (atomA.Charge == 0 || atomB.Charge == 0)
                ? "Ionic links join a cation and an anion; take both as ions."
                : fullA && fullB ? $"{atomA.Element} and {atomB.Element} have no free connection sites: their bonds are all used."
                : fullA ? $"{atomA.Element} has no free connection site: its bonds are all used."
                : fullB ? $"{atomB.Element} has no free connection site: its bonds are all used."
                : "No free connection site in this model's rules.";
            return ErrorCode.InvalidGraph;
        }

        // An explicit charge edit: the new state must exist and hold the atom's current bonds and associations,
        // and every association must still join opposite charges.
        public static ErrorCode CheckCharge(MolecularGraph graph, string atomId, int charge, out string detail)
        {
            detail = null;
            var atom = graph.FindAtom(atomId);
            if (atom == null)
            {
                detail = $"Atom {atomId} not found.";
                return ErrorCode.NotFound;
            }
            var state = LocalStates.Find(atom.Element, charge);
            if (state == null)
            {
                detail = $"{LocalStates.Label(atom.Element, charge)} is not a supported state in this lab.";
                return ErrorCode.UnsupportedStructure;
            }
            if (graph.Degree(atomId) > state.ValenceUnits || graph.Associations(atomId) > state.IonicSlots)
            {
                detail = $"{LocalStates.Label(atom.Element, charge)} cannot keep this atom's current connections.";
                return ErrorCode.InvalidGraph;
            }
            foreach (var bond in graph.Bonds)
                if (bond.Kind == BondKind.Ionic && bond.Touches(atomId) && graph.Charge(bond.Other(atomId)) * charge >= 0)
                {
                    detail = "An ionic link needs opposite charges; separate it first.";
                    return ErrorCode.InvalidGraph;
                }
            return ErrorCode.None;
        }
    }

    public sealed class AtomAnalysis
    {
        public string AtomId { get; internal set; }
        public LocalState State { get; internal set; }
        public int Neighbors { get; internal set; }
        public int OpenUnits { get; internal set; }
        public int OpenIonicSlots { get; internal set; }
        // Covalent construction is finished; open ionic slots are optional and do not make an atom incomplete.
        public bool Complete { get; internal set; }
        // Only for complete supported states with even bookkeeping; -1 otherwise (never guessed for partial sites).
        public int LonePairs { get; internal set; } = -1;
        public ShapeClass Shape { get; internal set; }
        public GeometrySupport Support { get; internal set; }
        public string Reason { get; internal set; }
    }

    // Local-state analysis of a graph (CONTRACTS ChemistryAnalysis). Depends only on identity and LocalStates.
    public sealed class ChemistryAnalysis
    {
        public int RuleVersion => LocalStates.RuleVersion;
        public IReadOnlyList<AtomAnalysis> Atoms { get; }
        public bool Complete { get; }
        public GeometrySupport Support { get; }
        public int NetCharge { get; }
        public IReadOnlyList<string> Reasons { get; }

        ChemistryAnalysis(List<AtomAnalysis> atoms, bool complete, GeometrySupport support, int netCharge, List<string> reasons)
        {
            Atoms = atoms;
            Complete = complete;
            Support = support;
            NetCharge = netCharge;
            Reasons = reasons;
        }

        public AtomAnalysis Atom(string atomId)
        {
            foreach (var a in Atoms)
                if (a.AtomId == atomId) return a;
            return null;
        }

        public static ChemistryAnalysis Analyze(MolecularGraph graph)
        {
            var atoms = new List<AtomAnalysis>();
            var reasons = new List<string>();
            bool complete = true;
            var support = GeometrySupport.Supported;
            foreach (var atom in graph.Atoms)
            {
                var a = AnalyzeAtom(graph, atom);
                atoms.Add(a);
                complete &= a.Complete;
                if (a.Support > support) support = a.Support;
                if (a.Reason != null && !reasons.Contains(a.Reason)) reasons.Add(a.Reason);
            }
            if (graph.HasIonic)
            {
                if (support < GeometrySupport.Approximate) support = GeometrySupport.Approximate;
                reasons.Add("Ionic links show an assembly layout, not a crystal geometry.");
            }
            return new ChemistryAnalysis(atoms, complete, support, graph.NetCharge, reasons);
        }

        static AtomAnalysis AnalyzeAtom(MolecularGraph graph, Atom atom)
        {
            var result = new AtomAnalysis { AtomId = atom.Id, State = LocalStates.Find(atom.Element, atom.Charge) };
            foreach (var bond in graph.Bonds)
                if (bond.Kind == BondKind.Covalent && bond.Touches(atom.Id)) result.Neighbors++;
            string label = LocalStates.Label(atom.Element, atom.Charge);
            if (result.State == null)
            {
                result.Complete = true;
                result.Support = GeometrySupport.Unsupported;
                result.Reason = $"{label} has no supported local state; change its charge or separate it.";
                return result;
            }

            result.OpenUnits = result.State.ValenceUnits - graph.Degree(atom.Id);
            result.OpenIonicSlots = result.State.IonicSlots - graph.Associations(atom.Id);
            result.Complete = result.OpenUnits == 0;
            if (!result.Complete)
            {
                // A partial site is a construction state: no radical, hydrogen, charge or lone pairs are assigned.
                if (result.Neighbors >= 2)
                {
                    result.Support = GeometrySupport.Approximate;
                    result.Reason = "Unfinished sites: shape is provisional until the atom is complete.";
                }
                return result;
            }

            int nonbonding = result.State.NonbondingElectrons;
            if (nonbonding < 0 || nonbonding % 2 != 0)
            {
                // Isolated neutral metals (odd valence electron count) have no Lewis lone-pair description here.
                if (result.Neighbors > 0)
                {
                    result.Support = GeometrySupport.Unsupported;
                    result.Reason = $"{label} has no lone-pair description in this model.";
                }
                return result;
            }
            result.LonePairs = nonbonding / 2;
            if (result.Neighbors < 2) return result;

            result.Shape = Shape(result.Neighbors, result.LonePairs);
            if (result.Shape == ShapeClass.None)
            {
                result.Support = GeometrySupport.Unsupported;
                result.Reason = $"{label} with {result.Neighbors} neighbors has no shape class in this model.";
            }
            else if (LocalStates.Period(atom.Element) >= 3)
            {
                // Heavier centers depart from ideal VSEPR angles (H2S is near 92 degrees, not 109.5) [C07].
                result.Support = GeometrySupport.Approximate;
                result.Reason = "Heavier central atoms: the ideal shape class is only a rough estimate.";
            }
            return result;
        }

        // Steric domains = neighbors + lone pairs [C01]. A multiple bond is one neighbor direction.
        public static ShapeClass Shape(int neighbors, int lonePairs)
        {
            switch (neighbors + lonePairs)
            {
                case 2: return neighbors == 2 ? ShapeClass.Linear : ShapeClass.None;
                case 3: return neighbors == 3 ? ShapeClass.TrigonalPlanar : neighbors == 2 ? ShapeClass.Bent : ShapeClass.None;
                case 4:
                    return neighbors == 4 ? ShapeClass.Tetrahedral
                        : neighbors == 3 ? ShapeClass.TrigonalPyramidal
                        : neighbors == 2 ? ShapeClass.Bent : ShapeClass.None;
                default: return ShapeClass.None;
            }
        }
    }

    // Saves and content before CHEM11 stored ionic links as metal-nonmetal bonds whose order was the charge
    // transferred, with no atom charges. Migrate once on read: each link becomes an association and each ion keeps
    // the charge the old rules derived (metal +sum of its link orders, partner -sum). Covalent bonds are unchanged.
    public static class LegacyIonic
    {
        public static MolecularGraph Migrate(MolecularGraph legacy)
        {
            var charge = new Dictionary<string, int>();
            var bonds = new List<Bond>();
            foreach (var bond in legacy.Bonds)
            {
                var a = legacy.FindAtom(bond.AtomA);
                var b = legacy.FindAtom(bond.AtomB);
                if (a == null || b == null || !ConnectionRules.IsLegacyIonicPair(a.Element, b.Element))
                {
                    bonds.Add(bond);
                    continue;
                }
                var metal = ConnectionRules.IsMetal(a.Element) ? a : b;
                var anion = metal == a ? b : a;
                charge.TryGetValue(metal.Id, out var m);
                charge.TryGetValue(anion.Id, out var n);
                charge[metal.Id] = m + bond.Order;
                charge[anion.Id] = n - bond.Order;
                bonds.Add(Bond.Association(bond.Id, bond.AtomA, bond.AtomB));
            }
            var atoms = new List<Atom>();
            foreach (var atom in legacy.Atoms)
                atoms.Add(charge.TryGetValue(atom.Id, out var q) ? new Atom(atom.Id, atom.Element, q) : atom);
            return new MolecularGraph(atoms, bonds);
        }
    }
}
