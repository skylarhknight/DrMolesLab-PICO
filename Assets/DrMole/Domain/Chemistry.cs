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

    // Ideal VSEPR class from steric domains (covalent neighbors + lone pairs) [C01], or a coordination geometry from
    // the ligand count [C14]. None: fewer than two neighbors (no angle) or no class for this state.
    // Appended members keep earlier values stable.
    public enum ShapeClass
    {
        None, Linear, TrigonalPlanar, Bent, Tetrahedral, TrigonalPyramidal,
        TrigonalBipyramidal, Seesaw, TShaped, Octahedral, SquarePyramidal, SquarePlanar, PentagonalBipyramidal,
    }

    // One allowed local state. ValenceUnits: covalent bond-order sum when complete; a double bond uses two units
    // but one neighbor direction. IonicSlots: CHEM08 assembly associations the ion may take (optional, not sites).
    // Ligands: when set, every covalent neighbor must be one of these elements (expanded octets form with
    // electronegative partners [C06, C17]). CoordinationSlots: coordinate bonds the atom may accept as a Lewis acid
    // [C06, C14]; Donors, when set, limits which donor atoms it accepts (neutral metals: carbonyl carbon only).
    // An element and charge may have several rows (S: 2, 4 or 6); the first is the base state.
    public sealed class LocalState
    {
        public Element Element { get; }
        public int Charge { get; }
        public int ValenceUnits { get; }
        public int IonicSlots { get; }
        public string Source { get; }
        public IReadOnlyList<Element> Ligands { get; }
        public int CoordinationSlots { get; }
        public IReadOnlyList<Element> Donors { get; }

        public LocalState(Element element, int charge, int valenceUnits, int ionicSlots, string source,
            Element[] ligands = null, int coordinationSlots = 0, Element[] donors = null)
        {
            Element = element;
            Charge = charge;
            ValenceUnits = valenceUnits;
            IonicSlots = ionicSlots;
            Source = source;
            Ligands = ligands;
            CoordinationSlots = coordinationSlots;
            Donors = donors;
        }

        public bool AcceptsLigand(Element partner) => Ligands == null || Contains(Ligands, partner);
        public bool AcceptsDonor(Element donor) => CoordinationSlots > 0 && (Donors == null || Contains(Donors, donor));

        static bool Contains(IReadOnlyList<Element> list, Element e)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == e) return true;
            return false;
        }

        // Electron bookkeeping for the complete state: valence electrons - formal charge - bond-order sum [C02].
        public int NonbondingElectrons => LocalStates.ValenceElectrons(Element) - Charge - ValenceUnits;
    }

    public static class LocalStates
    {
        // Bump when a row changes meaning; saves record it and newer saves are protected from overwrite.
        // 2 (2026-11-04): whole table, expanded octets, coordinate bonds; transition-metal ions coordinate instead of
        // forming ionic links.
        public const int RuleVersion = 2;

        // Neutral rows equal the legacy CHEM01/06 budgets. Charged rows are explicit examples, not a rule that
        // any charge is allowed. Neutral metals are isolated atoms: they join only as cations.
        // Ligand and donor sets; declared before Table, whose initializer reads them.
        static readonly Element[] FO = { Element.F, Element.O };
        static readonly Element[] FClO = { Element.F, Element.Cl, Element.O };
        static readonly Element[] OnlyF = { Element.F };
        static readonly Element[] OnlyO = { Element.O };
        static readonly Element[] Carbonyl = { Element.C };

        static readonly LocalState[] Table = WithExpanded(WithWholeTable(new[]
        {
            new LocalState(Element.H, 0, 1, 0, "CHEM01"),
            new LocalState(Element.H, -1, 0, 1, "CHEM08 hydride"),
            new LocalState(Element.B, 0, 3, 0, "C06 electron deficient; accepts a lone pair (BF3 + NH3)", coordinationSlots: 1),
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
        }));

        // Extra rows after each element's base rows: expanded octets for period 3+ centers with electronegative
        // ligands [C06: PCl5, SF6, IF5, XeF4; C17], the noble-gas fluorides and oxides [C16], covalent states of
        // electron-deficient group 2 and 13 atoms (BeH2, AlCl3) that can also accept a lone pair [C06], group 14
        // metals by group [CHEM06], and the formal-charge states of carbon monoxide and cyanide carbon and oxonium
        // oxygen [C02]. Period 2 atoms never expand (C06).
        static LocalState[] WithExpanded(LocalState[] rows)
        {
            var all = new List<LocalState>(rows);
            void Add(Element e, int charge, int units, string source, Element[] ligands = null, int coordination = 0) =>
                all.Add(new LocalState(e, charge, units, 0, source, ligands, coordination));
            foreach (var e in new[] { Element.P, Element.As, Element.Sb })
                Add(e, 0, 5, "C06 expanded octet (PCl5); C17 electronegative ligands", FClO);
            foreach (var e in new[] { Element.S, Element.Se, Element.Te, Element.Po })
            {
                Add(e, 0, 4, "C06 expanded octet (SF4, SO2); C17 electronegative ligands", FClO);
                Add(e, 0, 6, "C06 expanded octet (SF6, SO3); C17 electronegative ligands", FO);
            }
            foreach (var e in new[] { Element.Cl, Element.Br, Element.I, Element.At })
            {
                bool iodineLike = e == Element.I || e == Element.At;
                Add(e, 0, 3, "C06/C17 expanded octet (ClF3, ICl3)", iodineLike ? FClO : FO);
                Add(e, 0, 5, "C06 expanded octet (IF5, HClO3); C17", FO);
                Add(e, 0, 7, "C06/C17 expanded octet (IF7, HClO4)", FO);
            }
            Add(Element.Xe, 0, 2, "C16 XeF2", FO);
            Add(Element.Xe, 0, 4, "C16 XeF4; C06", FO);
            Add(Element.Xe, 0, 6, "C16 XeF6, XeO3", FO);
            Add(Element.Xe, 0, 8, "C16 perxenate (XeO6 4-)", OnlyO);
            Add(Element.Kr, 0, 2, "C16 KrF2", OnlyF);
            Add(Element.Rn, 0, 2, "C16 RnF2 (tracer evidence)", OnlyF);
            Add(Element.Be, 0, 2, "C06 electron deficient (BeH2)", null, 2);
            foreach (var e in new[] { Element.Al, Element.Ga, Element.In })
                Add(e, 0, 3, "C06 group 13 electron deficient (like BF3); accepts a lone pair", null, 1);
            foreach (var e in new[] { Element.Sn, Element.Pb })
            {
                Add(e, 0, 2, "CHEM06 group 14, divalent (SnCl2)");
                Add(e, 0, 4, "CHEM06 group 14 octet (SnCl4)");
            }
            Add(Element.C, -1, 3, "C02 formal charge (carbon in CO and CN-)");
            Add(Element.O, 1, 3, "C02 formal charge (oxygen in CO, H3O+)");
            return all.ToArray();
        }

        // F02 whole-table rows for elements without a hand-written row (ElementData, S18): a noble gas is an isolated
        // atom; a metal is an isolated atom or one of its listed cations; another nonmetal or metalloid takes its octet
        // budget by group, and a halogen also its halide.
        static LocalState[] WithWholeTable(LocalState[] handWritten)
        {
            var rows = new List<LocalState>(handWritten);
            var covered = new HashSet<Element>();
            foreach (var row in handWritten) covered.Add(row.Element);
            foreach (Element e in Enum.GetValues(typeof(Element)))
            {
                if (covered.Contains(e)) continue;
                switch (ElementData.FamilyOf(e))
                {
                    case ElementData.Family.NobleGas:
                        rows.Add(new LocalState(e, 0, 0, 0, "noble gas: no bonds in this lab"));
                        break;
                    case ElementData.Family.Metal when ElementData.IsDBlock(e):
                        // Transition-metal ions bond to ligands through coordinate bonds, up to the common maximum
                        // coordination number six [C14]; neutral atoms only take carbonyls (Ni(CO)4, C14).
                        rows.Add(new LocalState(e, 0, 0, 0, "isolated atom; metal carbonyls (C14 Ni(CO)4)", null, 6, Carbonyl));
                        foreach (int charge in ElementData.Cations(e))
                            rows.Add(new LocalState(e, charge, 0, 0, "S18 oxidation state; C14 coordination up to 6", null, 6));
                        break;
                    case ElementData.Family.Metal:
                        rows.Add(new LocalState(e, 0, 0, 0, "isolated atom"));
                        foreach (int charge in ElementData.Cations(e)) rows.Add(new LocalState(e, charge, 0, charge, "S18 oxidation state, cation"));
                        break;
                    default:
                        rows.Add(new LocalState(e, 0, ElementData.OctetConnections(e), 0, "CHEM06 octet rule by group"));
                        if (ElementData.Group(e) == 17) rows.Add(new LocalState(e, -1, 0, 1, "CHEM08 halide"));
                        break;
                }
            }
            return rows.ToArray();
        }

        public static IReadOnlyList<LocalState> All => Table;

        // The base state for an element and charge (its first row).
        public static LocalState Find(Element element, int charge)
        {
            for (int i = 0; i < Table.Length; i++)
                if (Table[i].Element == element && Table[i].Charge == charge) return Table[i];
            return null;
        }

        static readonly Dictionary<(Element, int), List<LocalState>> _variants = new Dictionary<(Element, int), List<LocalState>>();

        // Every row for an element and charge, base first, then the expanded valences in increasing order.
        public static IReadOnlyList<LocalState> Variants(Element element, int charge)
        {
            lock (_variants)
            {
                if (_variants.TryGetValue((element, charge), out var list)) return list;
                list = new List<LocalState>();
                foreach (var state in Table)
                    if (state.Element == element && state.Charge == charge) list.Add(state);
                list.Sort((x, y) => x.ValenceUnits.CompareTo(y.ValenceUnits));
                _variants[(element, charge)] = list;
                return list;
            }
        }

        // The state an atom is in: the smallest valence that holds its covalent bonds with its current partners (and
        // its ionic and coordinate links); the base row when none does (only legacy or invalid graphs).
        public static LocalState Resolve(MolecularGraph graph, string atomId)
        {
            var atom = graph.FindAtom(atomId);
            if (atom == null) return null;
            var variants = Variants(atom.Element, atom.Charge);
            if (variants.Count == 0) return null;
            foreach (var state in variants)
                if (Holds(graph, atomId, state, 0, null)) return state;
            return variants[0];
        }

        // True when some state of the atom holds its links plus `extraUnits` more covalent units, the new partner
        // (when not null) included in the ligand check.
        public static bool CanHold(MolecularGraph graph, string atomId, int extraUnits, Element? newPartner)
        {
            var atom = graph.FindAtom(atomId);
            if (atom == null) return false;
            foreach (var state in Variants(atom.Element, atom.Charge))
                if (Holds(graph, atomId, state, extraUnits, newPartner)) return true;
            return false;
        }

        static bool Holds(MolecularGraph graph, string atomId, LocalState state, int extraUnits, Element? newPartner)
        {
            if (graph.Degree(atomId) + extraUnits > state.ValenceUnits) return false;
            if (graph.Associations(atomId) > state.IonicSlots) return false;
            if (graph.Accepted(atomId) > state.CoordinationSlots) return false;
            if (newPartner.HasValue && !state.AcceptsLigand(newPartner.Value)) return false;
            if (state.Ligands == null) return true;
            foreach (var bond in graph.Bonds)
                if (bond.Kind == BondKind.Covalent && bond.Touches(atomId)
                    && !state.AcceptsLigand(graph.FindAtom(bond.Other(atomId)).Element)) return false;
            return true;
        }

        // Supported charges in table order (neutral first), each listed once.
        public static List<int> Charges(Element element)
        {
            var charges = new List<int>();
            foreach (var state in Table)
                if (state.Element == element && !charges.Contains(state.Charge)) charges.Add(state.Charge);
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
                default: return ElementData.ValenceElectrons(element);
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
                default: return ElementData.Period(element);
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
        // A coordinate bond: one atom gives a lone pair to a Lewis acid that can accept it [C06, C14]. Returns the
        // donor's id, or null when neither direction works.
        public static string Donor(MolecularGraph graph, string a, string b)
        {
            if (CanDonate(graph, a) && CanAccept(graph, b, graph.FindAtom(a).Element)) return a;
            if (CanDonate(graph, b) && CanAccept(graph, a, graph.FindAtom(b).Element)) return b;
            return null;
        }

        // A finished nonmetal atom with a lone pair it is not already sharing; one coordinate bond per donor atom
        // (bridging ligands are outside this lab).
        public static bool CanDonate(MolecularGraph graph, string atomId)
        {
            var atom = graph.FindAtom(atomId);
            if (atom == null || ConnectionRules.IsMetal(atom.Element) || graph.Associations(atomId) > 0) return false;
            if (graph.Donated(atomId) > 0 || graph.Accepted(atomId) > 0 || graph.FreeConnections(atomId) > 0) return false;
            var state = LocalStates.Resolve(graph, atomId);
            int nonbonding = state?.NonbondingElectrons ?? 0;
            return nonbonding >= 2 && nonbonding % 2 == 0;
        }

        public static bool CanAccept(MolecularGraph graph, string atomId, Element donor)
        {
            var atom = graph.FindAtom(atomId);
            if (atom == null) return false;
            var state = LocalStates.Resolve(graph, atomId);
            if (state == null || !state.AcceptsDonor(donor) || graph.Accepted(atomId) >= state.CoordinationSlots) return false;
            // A nonmetal Lewis acid (BF3) accepts only once its own bonds are finished.
            return ConnectionRules.IsMetal(atom.Element) || graph.FreeConnections(atomId) == 0;
        }

        // An expanded state exists but not with this partner (SH4: sulfur expands only with F, Cl or O).
        static string LigandReason(MolecularGraph graph, string atomId, Element partner)
        {
            var atom = graph.FindAtom(atomId);
            if (LocalStates.CanHold(graph, atomId, 1, partner)) return null;
            var allowed = new List<string>();
            foreach (var state in LocalStates.Variants(atom.Element, atom.Charge))
                if (state.Ligands != null && state.ValenceUnits > graph.Degree(atomId))
                    foreach (var e in state.Ligands) if (!allowed.Contains(e.ToString())) allowed.Add(e.ToString());
            if (allowed.Count == 0) return null;
            return $"{atom.Element} takes more than its usual bonds only when all its partners are electronegative ({string.Join(", ", allowed)}).";
        }

        // Why an atom whose state has no connections at all cannot join (a noble gas, or a metal taken as a neutral atom).
        static string Inert(Atom atom)
        {
            bool any = false;
            foreach (var state in LocalStates.Variants(atom.Element, atom.Charge))
                any |= state.ValenceUnits + state.IonicSlots + state.CoordinationSlots > 0;
            if (any) return null;
            if (ElementData.FamilyOf(atom.Element) == ElementData.Family.NobleGas)
                return $"{atom.Element} is a noble gas: it forms no bonds in this lab.";
            return LocalStates.Charges(atom.Element).Count > 1 ? null : $"{atom.Element} has no connecting state in this lab.";
        }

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
            if (LocalStates.CanHold(graph, a, 1, atomB.Element) && LocalStates.CanHold(graph, b, 1, atomA.Element))
                return ErrorCode.None;
            if (atomA.Charge * atomB.Charge < 0 && graph.FreeIonicSlots(a) > 0 && graph.FreeIonicSlots(b) > 0)
            {
                kind = BondKind.Ionic;
                return ErrorCode.None;
            }
            if (Donor(graph, a, b) != null)
            {
                kind = BondKind.Coordinate;
                return ErrorCode.None;
            }
            bool metal = ConnectionRules.IsMetal(atomA.Element) || ConnectionRules.IsMetal(atomB.Element);
            bool fullA = graph.FreeConnections(a) <= 0, fullB = graph.FreeConnections(b) <= 0;
            string inert = Inert(atomA) ?? Inert(atomB);
            string ligand = LigandReason(graph, a, atomB.Element) ?? LigandReason(graph, b, atomA.Element);
            detail = inert != null ? inert
                : ligand != null ? ligand
                : metal && (atomA.Charge == 0 || atomB.Charge == 0)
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
            var states = LocalStates.Variants(atom.Element, charge);
            if (states.Count == 0)
            {
                detail = $"{LocalStates.Label(atom.Element, charge)} is not a supported state in this lab.";
                return ErrorCode.UnsupportedStructure;
            }
            var recharged = graph.WithCharge(atomId, charge);
            if (!LocalStates.CanHold(recharged, atomId, 0, null) || graph.Donated(atomId) > 0)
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
            var result = new AtomAnalysis { AtomId = atom.Id, State = LocalStates.Resolve(graph, atom.Id) };
            foreach (var bond in graph.Bonds)
                if (bond.Kind != BondKind.Ionic && bond.Touches(atom.Id)) result.Neighbors++;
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
            int accepted = graph.Accepted(atom.Id);
            if (ConnectionRules.IsMetal(atom.Element) && result.State.ValenceUnits == 0 && accepted > 0)
            {
                // A coordination center: geometry follows the ligand count, not lone pairs [C14].
                result.Shape = CoordinationShape(accepted, DElectrons(atom.Element, atom.Charge));
                result.Support = GeometrySupport.Approximate;
                result.Reason = "Coordination geometry from the number of ligands; real complexes depend on the ligands.";
                return result;
            }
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
            // A shared lone pair becomes a coordinate bond (one neighbor direction) [C06].
            result.LonePairs = nonbonding / 2 - graph.Donated(atom.Id);
            if (result.Neighbors < 2) return result;

            result.Shape = Shape(result.Neighbors, result.LonePairs);
            if (result.Shape == ShapeClass.None)
            {
                result.Support = GeometrySupport.Unsupported;
                result.Reason = $"{label} with {result.Neighbors} neighbors has no shape class in this model.";
            }
            else if (result.Shape == ShapeClass.PentagonalBipyramidal)
            {
                result.Support = GeometrySupport.Approximate;
                result.Reason = "Seven domains (IF7) lie beyond the VSEPR table; the pentagonal bipyramid is an estimate.";
            }
            else if (LocalStates.Period(atom.Element) >= 3)
            {
                // Heavier centers depart from ideal VSEPR angles (H2S is near 92 degrees, not 109.5) [C07].
                result.Support = GeometrySupport.Approximate;
                result.Reason = "Heavier central atoms: the ideal shape class is only a rough estimate.";
            }
            return result;
        }

        // d electrons of a d-block atom or ion: group number minus charge (neutral Ni in Ni(CO)4 is d10).
        public static int DElectrons(Element element, int charge) =>
            ElementData.IsDBlock(element) ? ElementData.Group(element) - charge : -1;

        // Ligand count to geometry [C14 Table 19.5]: 2 linear, 3 trigonal planar, 4 tetrahedral (square planar for
        // d8), 5 trigonal bipyramidal, 6 octahedral.
        public static ShapeClass CoordinationShape(int ligands, int dElectrons)
        {
            switch (ligands)
            {
                case 1: return ShapeClass.None;
                case 2: return ShapeClass.Linear;
                case 3: return ShapeClass.TrigonalPlanar;
                case 4: return dElectrons == 8 ? ShapeClass.SquarePlanar : ShapeClass.Tetrahedral;
                case 5: return ShapeClass.TrigonalBipyramidal;
                case 6: return ShapeClass.Octahedral;
                default: return ShapeClass.None;
            }
        }

        // Steric domains = neighbors + lone pairs [C01]. A multiple bond is one neighbor direction. With five or six
        // domains, lone pairs take equatorial (five) or opposite (six) positions [C01].
        public static ShapeClass Shape(int neighbors, int lonePairs)
        {
            switch (neighbors + lonePairs)
            {
                case 5:
                    return neighbors == 5 ? ShapeClass.TrigonalBipyramidal
                        : neighbors == 4 ? ShapeClass.Seesaw
                        : neighbors == 3 ? ShapeClass.TShaped
                        : neighbors == 2 ? ShapeClass.Linear : ShapeClass.None;
                case 6:
                    return neighbors == 6 ? ShapeClass.Octahedral
                        : neighbors == 5 ? ShapeClass.SquarePyramidal
                        : neighbors == 4 ? ShapeClass.SquarePlanar : ShapeClass.None;
                case 7: return neighbors == 7 ? ShapeClass.PentagonalBipyramidal : ShapeClass.None;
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
