using System;
using System.Collections.Generic;

namespace DrMole.Domain
{
    // F02 active set only. Broader elements are reference-only and never enter a graph.
    public enum Element { H, C, O }

    public static class ConnectionRules
    {
        // CHEM01: working limits for neutral, single-bonded H/C/O models only.
        // Not a universal valence or stability rule.
        public static int MaxConnections(Element element)
        {
            switch (element)
            {
                case Element.H: return 1;
                case Element.C: return 4;
                case Element.O: return 2;
                default: throw new ArgumentOutOfRangeException(nameof(element));
            }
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
            // Hill order: C, H, then alphabetical; without C, alphabetical.
            int c = 0, h = 0, o = 0;
            foreach (var atom in Atoms)
            {
                if (atom.Element == Element.C) c++;
                else if (atom.Element == Element.H) h++;
                else o++;
            }
            string Part(string symbol, int count) => count == 0 ? "" : count == 1 ? symbol : symbol + count;
            return c > 0 ? Part("C", c) + Part("H", h) + Part("O", o) : Part("H", h) + Part("O", o);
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
