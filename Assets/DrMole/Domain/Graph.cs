using System;
using System.Collections.Generic;

namespace DrMole.Domain
{
    // F02 buildable set. Other elements are reference-only and never enter a graph.
    // Saves store the numeric value: append new members, never reorder.
    public enum Element { H, C, O, N, F, Si, P, S, Cl, Se, Br, I, B, Ge, As, Te, Li, Na, K, Mg, Al }

    public static class ConnectionRules
    {
        public const int MaxBondOrder = 3;

        // CHEM01: working limits for neutral, single-bonded H/C/O models.
        // CHEM06 adds covalent nonmetals under the same neutral model: bonds needed to complete an octet
        // (group 14: 4, 15: 3, 16: 2, 17: 1) and electron-deficient boron (3) [S21]. Ge/As/Te follow their
        // groups. CHEM07: a bond of order n uses n connections at each end.
        // CHEM08: metals form ionic links only; their limit is the ion charge (Li/Na/K +1, Mg +2, Al +3).
        // Expanded octets (PCl5, SF6) are outside these rule sets. Not a universal valence or stability rule.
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
                default: throw new ArgumentOutOfRangeException(nameof(element));
            }
        }

        public static bool IsMetal(Element element) =>
            element == Element.Li || element == Element.Na || element == Element.K
            || element == Element.Mg || element == Element.Al;

        // CHEM08: elements that take electrons from a metal as anions (hydride, halides, oxide group, nitride).
        public static bool FormsAnion(Element element)
        {
            switch (element)
            {
                case Element.H:
                case Element.F:
                case Element.Cl:
                case Element.Br:
                case Element.I:
                case Element.O:
                case Element.S:
                case Element.Se:
                case Element.Te:
                case Element.N: return true;
                default: return false;
            }
        }

        // A link touching a metal is ionic. Metal-metal links and metals with non-anion elements are not modeled.
        public static bool IsIonicPair(Element a, Element b) => IsMetal(a) != IsMetal(b);

        public static bool CanLink(Element a, Element b)
        {
            if (IsMetal(a) && IsMetal(b)) return false;
            if (IsMetal(a)) return FormsAnion(b);
            if (IsMetal(b)) return FormsAnion(a);
            return true;
        }
    }

    public sealed class Atom
    {
        public string Id { get; }
        public Element Element { get; }

        public Atom(string id, Element element)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Atom id required.", nameof(id));
            Id = id;
            Element = element;
        }
    }

    public sealed class Bond
    {
        public string Id { get; }
        public string AtomA { get; }
        public string AtomB { get; }
        public int Order { get; }

        public Bond(string id, string atomA, string atomB, int order = 1)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Bond id required.", nameof(id));
            Id = id;
            AtomA = atomA;
            AtomB = atomB;
            Order = order;
        }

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

        readonly Dictionary<string, Atom> _atomsById = new Dictionary<string, Atom>();

        public MolecularGraph(IEnumerable<Atom> atoms, IEnumerable<Bond> bonds)
        {
            var atomList = new List<Atom>(atoms ?? Array.Empty<Atom>());
            var bondList = new List<Bond>(bonds ?? Array.Empty<Bond>());
            foreach (var atom in atomList) _atomsById[atom.Id] = atom;
            Atoms = atomList.AsReadOnly();
            Bonds = bondList.AsReadOnly();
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

        public int Degree(string atomId)
        {
            // Indexed loop: called per atom pair every frame while a model is held; foreach over
            // IReadOnlyList would box an enumerator each call.
            int degree = 0;
            for (int i = 0; i < Bonds.Count; i++)
                if (Bonds[i].Touches(atomId)) degree += Bonds[i].Order;
            return degree;
        }

        public bool IsIonic(Bond bond)
        {
            var a = FindAtom(bond.AtomA);
            var b = FindAtom(bond.AtomB);
            return a != null && b != null && ConnectionRules.IsIonicPair(a.Element, b.Element);
        }

        // Ion charge from ionic links: positive on metals, negative on anions; 0 when the atom has none.
        public int IonCharge(string atomId)
        {
            var atom = FindAtom(atomId);
            if (atom == null) return 0;
            int transferred = 0;
            foreach (var bond in Bonds)
                if (bond.Touches(atomId) && IsIonic(bond)) transferred += bond.Order;
            return ConnectionRules.IsMetal(atom.Element) ? transferred : -transferred;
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

        public int FreeConnections(string atomId)
        {
            var atom = FindAtom(atomId);
            return atom == null ? 0 : ConnectionRules.MaxConnections(atom.Element) - Degree(atomId);
        }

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
            return new ModelSnapshot(atoms, bonds);
        }
    }

    // One connected component.
    public sealed class ModelSnapshot : MolecularGraph
    {
        public ModelSnapshot(IEnumerable<Atom> atoms, IEnumerable<Bond> bonds) : base(atoms, bonds) { }

        public bool HasFreeConnections
        {
            get
            {
                foreach (var atom in Atoms)
                    if (FreeConnections(atom.Id) > 0) return true;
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

        public WorkspaceSnapshot(int revision, IEnumerable<Atom> atoms, IEnumerable<Bond> bonds) : base(atoms, bonds)
        {
            Revision = revision;
        }

        public static WorkspaceSnapshot Empty => new WorkspaceSnapshot(0, null, null);
    }
}
