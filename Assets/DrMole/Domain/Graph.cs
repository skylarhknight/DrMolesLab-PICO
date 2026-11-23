using System;
using System.Collections.Generic;

namespace DrMole.Domain
{
    // F02 buildable set: every element of the periodic table. Saves store the numeric value: append new members,
    // never reorder. The CHEM01-08 set comes first, then the rest of the table in atomic-number order.
    public enum Element
    {
        H, C, O, N, F, Si, P, S, Cl, Se, Br, I, B, Ge, As, Te, Li, Na, K, Mg, Al,
        He, Be, Ne, Ar, Ca, Sc, Ti, V, Cr, Mn, Fe, Co, Ni, Cu, Zn, Ga, Kr, Rb, Sr, Y, Zr, Nb, Mo, Tc, Ru, Rh, Pd, Ag,
        Cd, In, Sn, Sb, Xe, Cs, Ba, La, Ce, Pr, Nd, Pm, Sm, Eu, Gd, Tb, Dy, Ho, Er, Tm, Yb, Lu, Hf, Ta, W, Re, Os,
        Ir, Pt, Au, Hg, Tl, Pb, Bi, Po, At, Rn, Fr, Ra, Ac, Th, Pa, U, Np, Pu, Am, Cm, Bk, Cf, Es, Fm, Md, No, Lr,
        Rf, Db, Sg, Bh, Hs, Mt, Ds, Rg, Cn, Nh, Fl, Mc, Lv, Ts, Og
    }

    // Covalent bond, or a CHEM08 ionic assembly association between explicitly charged ions. An association
    // has no covalent order (Order 0) and never enters covalent valence or geometry. Coordinate: a bond whose two
    // electrons both come from the donor (AtomA) to a Lewis acid (AtomB) [C06, C14]; order 1, outside both atoms'
    // covalent valence.
    public enum BondKind { Covalent, Ionic, Coordinate }

    public static class ConnectionRules
    {
        public const int MaxBondOrder = 3;

        // Legacy CHEM01/06/07/08 budgets, kept for rule text and legacy save migration. Validation uses
        // LocalStates: a neutral nonmetal's covalent capacity equals this value; a metal's is its cation charge.
        // CHEM01: working limits for neutral, single-bonded H/C/O models.
        // CHEM06 adds covalent nonmetals under the same neutral model: bonds needed to complete an octet
        // (group 14: 4, 15: 3, 16: 2, 17: 1) and electron-deficient boron (3) [S21]. Ge/As/Te follow their
        // groups. CHEM07: a bond of order n uses n connections at each end.
        // CHEM08: metals form ionic links only; their limit is the ion charge (Li/Na/K +1, Mg +2, Al +3).
        // Expanded octets (PCl5, SF6) are outside these rule sets. Not a universal valence or stability rule.
        // Whole-table elements (ElementData, S18): noble gases form no bonds; other metals join as cations, their limit
        // the default cation charge; other nonmetals and metalloids follow the octet rule by group.
        public static int MaxConnections(Element element)
        {
            switch (element)
            {
                case Element.H: return 1;
                case Element.C: return 4;
                case Element.O: return 2;
                case Element.Si:
                case Element.Ge: return 4;
                case Element.N:
                case Element.P:
                case Element.As:
                case Element.B: return 3;
                case Element.S:
                case Element.Se:
                case Element.Te: return 2;
                case Element.F:
                case Element.Cl:
                case Element.Br:
                case Element.I: return 1;
                case Element.Li:
                case Element.Na:
                case Element.K: return 1;
                case Element.Mg: return 2;
                case Element.Al: return 3;
            }
            switch (ElementData.FamilyOf(element))
            {
                case ElementData.Family.Metal:
                    var cations = ElementData.Cations(element);
                    return cations.Count > 0 ? cations[0] : 0;
                case ElementData.Family.NobleGas: return 0;
                default: return ElementData.OctetConnections(element);
            }
        }

        public static bool IsMetal(Element element) => ElementData.FamilyOf(element) == ElementData.Family.Metal;

        // Legacy (schema <= 3 saves): a link touching a metal was ionic, its order the charge transferred.
        public static bool IsLegacyIonicPair(Element a, Element b) => IsMetal(a) != IsMetal(b);
    }

    public sealed class Atom
    {
        public string Id { get; }
        public Element Element { get; }
        // Explicit formal/ionic charge (CHEM11). Kept through joins, cuts and order edits; only SetCharge changes it.
        public int Charge { get; }

        public Atom(string id, Element element, int charge = 0)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Atom id required.", nameof(id));
            Id = id;
            Element = element;
            Charge = charge;
        }
    }

    public sealed class Bond
    {
        public string Id { get; }
        public string AtomA { get; }
        public string AtomB { get; }
        // Covalent: 1-3. Ionic association: 0.
        public int Order { get; }
        public BondKind Kind { get; }

        public Bond(string id, string atomA, string atomB, int order = 1, BondKind kind = BondKind.Covalent)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Bond id required.", nameof(id));
            Id = id;
            AtomA = atomA;
            AtomB = atomB;
            Order = order;
            Kind = kind;
        }

        public static Bond Association(string id, string atomA, string atomB) => new Bond(id, atomA, atomB, 0, BondKind.Ionic);
        public static Bond Coordinate(string id, string donor, string acceptor) => new Bond(id, donor, acceptor, 1, BondKind.Coordinate);

        public bool Touches(string atomId) => AtomA == atomId || AtomB == atomId;
        public string Other(string atomId) => AtomA == atomId ? AtomB : AtomA;

        public bool Connects(string a, string b) =>
            (AtomA == a && AtomB == b) || (AtomA == b && AtomB == a);
    }

    // Immutable atom/bond set. Base for workspace snapshots and connected-model snapshots.
    public class MolecularGraph
    {
        public IReadOnlyList<Atom> Atoms { get; }
        public IReadOnlyList<Bond> Bonds { get; }
        // Specified stereo (CHEM11 G3). Only specs that still describe a stereo unit of this graph are kept, so an
        // edit that breaks a unit drops its configuration and Undo restores it with the prior snapshot.
        public IReadOnlyList<StereoSpec> Stereo { get; }

        readonly Dictionary<string, Atom> _atomsById = new Dictionary<string, Atom>();

        public MolecularGraph(IEnumerable<Atom> atoms, IEnumerable<Bond> bonds, IEnumerable<StereoSpec> stereo = null)
        {
            var atomList = new List<Atom>(atoms ?? Array.Empty<Atom>());
            var bondList = new List<Bond>(bonds ?? Array.Empty<Bond>());
            foreach (var atom in atomList) _atomsById[atom.Id] = atom;
            Atoms = atomList.AsReadOnly();
            Bonds = bondList.AsReadOnly();
            Stereo = stereo == null ? (IReadOnlyList<StereoSpec>)Array.Empty<StereoSpec>() : StereoRules.Retain(this, stereo).AsReadOnly();
        }

        public StereoSpec FindStereo(string key)
        {
            foreach (var spec in Stereo)
                if (spec.Key == key) return spec;
            return null;
        }

        public bool IsEmpty => Atoms.Count == 0;

        public Atom FindAtom(string id) =>
            id != null && _atomsById.TryGetValue(id, out var atom) ? atom : null;

        public Bond FindBond(string id)
        {
            foreach (var bond in Bonds)
                if (bond.Id == id) return bond;
            return null;
        }

        public Bond FindBondBetween(string a, string b)
        {
            foreach (var bond in Bonds)
                if (bond.Connects(a, b)) return bond;
            return null;
        }

        // Covalent valence units in use: the sum of covalent bond orders. Ionic associations do not count.
        public int Degree(string atomId)
        {
            // Indexed loop: called per atom pair every frame while a model is held; foreach over
            // IReadOnlyList would box an enumerator each call.
            int degree = 0;
            for (int i = 0; i < Bonds.Count; i++)
                if (Bonds[i].Kind == BondKind.Covalent && Bonds[i].Touches(atomId)) degree += Bonds[i].Order;
            return degree;
        }

        public int Associations(string atomId)
        {
            int count = 0;
            for (int i = 0; i < Bonds.Count; i++)
                if (Bonds[i].Kind == BondKind.Ionic && Bonds[i].Touches(atomId)) count++;
            return count;
        }

        public bool IsIonic(Bond bond) => bond.Kind == BondKind.Ionic;

        // Coordinate bonds the atom gives (as donor) or takes (as Lewis acid).
        public int Donated(string atomId)
        {
            int count = 0;
            for (int i = 0; i < Bonds.Count; i++)
                if (Bonds[i].Kind == BondKind.Coordinate && Bonds[i].AtomA == atomId) count++;
            return count;
        }

        public int Accepted(string atomId)
        {
            int count = 0;
            for (int i = 0; i < Bonds.Count; i++)
                if (Bonds[i].Kind == BondKind.Coordinate && Bonds[i].AtomB == atomId) count++;
            return count;
        }

        // The same graph with one atom's charge replaced (charge edit checks).
        public MolecularGraph WithCharge(string atomId, int charge)
        {
            var atoms = new List<Atom>();
            foreach (var atom in Atoms) atoms.Add(atom.Id == atomId ? new Atom(atom.Id, atom.Element, charge) : atom);
            return new MolecularGraph(atoms, Bonds, Stereo);
        }

        public int Charge(string atomId) => FindAtom(atomId)?.Charge ?? 0;

        // Sum of explicit atomic charges; independent of how the graph is split into components.
        public int NetCharge
        {
            get
            {
                int sum = 0;
                foreach (var atom in Atoms) sum += atom.Charge;
                return sum;
            }
        }

        public bool HasMetal
        {
            get
            {
                foreach (var atom in Atoms)
                    if (ConnectionRules.IsMetal(atom.Element)) return true;
                return false;
            }
        }

        public bool HasIonic
        {
            get
            {
                foreach (var bond in Bonds)
                    if (bond.Kind == BondKind.Ionic) return true;
                return false;
            }
        }

        // Open covalent valence units in the atom's current local state (LocalStates.Resolve); 0 when unsupported.
        public int FreeConnections(string atomId)
        {
            var state = LocalStates.Resolve(this, atomId);
            return state == null ? 0 : Math.Max(0, state.ValenceUnits - Degree(atomId));
        }

        // Ionic associations the atom's local state can still take.
        public int FreeIonicSlots(string atomId)
        {
            var state = LocalStates.Resolve(this, atomId);
            return state == null ? 0 : state.IonicSlots - Associations(atomId);
        }

        // Coordinate bonds the atom can still accept as a Lewis acid.
        public int FreeCoordination(string atomId)
        {
            var state = LocalStates.Resolve(this, atomId);
            return state == null ? 0 : state.CoordinationSlots - Accepted(atomId);
        }

        // An unfinished site: open valence, or optional ionic or coordination capacity.
        public bool HasOpenSite(string atomId) => FreeConnections(atomId) > 0 || FreeIonicSlots(atomId) > 0 || FreeCoordination(atomId) > 0;

        // Some join could still use this atom (open site, an expanded octet, or a lone pair to share); the editor
        // decides which (ChemistryRules.JoinKind).
        public bool CanJoinMore(string atomId) =>
            HasOpenSite(atomId) || LocalStates.CanHold(this, atomId, 1, null) || ChemistryRules.CanDonate(this, atomId);

        public IEnumerable<string> Neighbors(string atomId)
        {
            foreach (var bond in Bonds)
                if (bond.Touches(atomId)) yield return bond.Other(atomId);
        }

        // Connected components in a stable order (first atom's insertion order).
        public IReadOnlyList<ModelSnapshot> Components()
        {
            var result = new List<ModelSnapshot>();
            var seen = new HashSet<string>();
            foreach (var atom in Atoms)
            {
                if (seen.Contains(atom.Id)) continue;
                result.Add(CollectComponent(atom.Id, seen));
            }
            return result;
        }

        public ModelSnapshot ComponentOf(string atomId)
        {
            return FindAtom(atomId) == null ? null : CollectComponent(atomId, new HashSet<string>());
        }

        ModelSnapshot CollectComponent(string start, HashSet<string> seen)
        {
            var ids = new HashSet<string>();
            var stack = new Stack<string>();
            stack.Push(start);
            while (stack.Count > 0)
            {
                var id = stack.Pop();
                if (!ids.Add(id)) continue;
                seen.Add(id);
                foreach (var n in Neighbors(id))
                    if (!ids.Contains(n)) stack.Push(n);
            }

            var atoms = new List<Atom>();
            foreach (var atom in Atoms)
                if (ids.Contains(atom.Id)) atoms.Add(atom);
            var bonds = new List<Bond>();
            foreach (var bond in Bonds)
                if (ids.Contains(bond.AtomA)) bonds.Add(bond);
            return new ModelSnapshot(atoms, bonds, Stereo.Count == 0 ? null : Stereo);
        }
    }

    // One connected component.
    public sealed class ModelSnapshot : MolecularGraph
    {
        public ModelSnapshot(IEnumerable<Atom> atoms, IEnumerable<Bond> bonds, IEnumerable<StereoSpec> stereo = null)
            : base(atoms, bonds, stereo) { }

        public bool HasFreeConnections
        {
            get
            {
                foreach (var atom in Atoms)
                    if (HasOpenSite(atom.Id)) return true;
                return false;
            }
        }

        public string Formula()
        {
            // Hill order: C, H, then alphabetical; without C, everything alphabetical.
            var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (var atom in Atoms)
            {
                var symbol = atom.Element.ToString();
                counts.TryGetValue(symbol, out var n);
                counts[symbol] = n + 1;
            }
            string Part(string symbol) =>
                !counts.TryGetValue(symbol, out var n) ? "" : n == 1 ? symbol : symbol + n;

            var formula = new System.Text.StringBuilder();
            bool hill = counts.ContainsKey("C");
            if (hill) formula.Append(Part("C")).Append(Part("H"));
            foreach (var symbol in counts.Keys)
                if (!hill || (symbol != "C" && symbol != "H")) formula.Append(Part(symbol));
            return formula.ToString();
        }
    }

    public sealed class WorkspaceSnapshot : MolecularGraph
    {
        public int Revision { get; }

        public WorkspaceSnapshot(int revision, IEnumerable<Atom> atoms, IEnumerable<Bond> bonds,
            IEnumerable<StereoSpec> stereo = null) : base(atoms, bonds, stereo)
        {
            Revision = revision;
        }

        public static WorkspaceSnapshot Empty => new WorkspaceSnapshot(0, null, null);
    }
}
