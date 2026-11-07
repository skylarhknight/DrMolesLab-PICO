using System.Collections.Generic;

namespace DrMole.Domain
{
    // F07 stereodescriptors: R/S for a specified tetrahedral center and E/Z for a specified C=C, from the
    // Cahn-Ingold-Prelog sequence rules (IUPAC 2013 recommendations P-92). Ranking uses rule 1a (higher atomic number
    // first) over the hierarchical digraph explored sphere by sphere, with duplicate atoms for multiple bonds and ring
    // closures. Isotopes (rule 1b onward) do not occur in the lab, so they are not ranked; when two branches are still
    // tied after the whole digraph, no descriptor is given rather than a guessed one.
    public static class Cip
    {
        sealed class Node
        {
            public string AtomId;     // null for a duplicate atom
            public int Z;
            public string Parent;
            public HashSet<string> Path; // real atoms from the root down to this node
        }

        // "R", "S", "E" or "Z" for a specified configuration of this graph; null when CIP rule 1a cannot rank it.
        public static string Descriptor(MolecularGraph graph, StereoSpec spec)
        {
            if (graph == null || spec == null) return null;
            return spec.Kind == StereoKind.Tetrahedral ? Tetrahedral(graph, spec) : Alkene(graph, spec);
        }

        static string Tetrahedral(MolecularGraph graph, StereoSpec spec)
        {
            var center = spec.Atoms[0];
            var neighbors = Covalent(graph, center);
            if (neighbors.Count != 4) return null;
            var ranked = Ranked(graph, center, neighbors);
            if (ranked == null) return null;
            // The stored sign is the orientation of (a, b, c) with the fourth neighbor d omitted. That orientation is
            // alternating in all four neighbors, so the orientation of (p1, p2, p3) is the permutation's parity times it.
            var stored = new List<string> { spec.Atoms[1], spec.Atoms[2], spec.Atoms[3] };
            foreach (var n in neighbors) if (!stored.Contains(n)) { stored.Add(n); break; }
            if (stored.Count != 4) return null;
            var permutation = new int[4];
            for (int i = 0; i < 4; i++) permutation[i] = stored.IndexOf(ranked[i]);
            int orientation = Parity(permutation) * spec.Sign;
            // With the lowest priority pointing away, 1 -> 2 -> 3 clockwise (R) gives a negative signed volume
            // (p1 - X) . ((p2 - X) x (p3 - X)); counterclockwise (S) a positive one.
            return orientation < 0 ? "R" : "S";
        }

        static string Alkene(MolecularGraph graph, StereoSpec spec)
        {
            string a = spec.Atoms[0], b = spec.Atoms[1], c = spec.Atoms[2], d = spec.Atoms[3];
            var high1 = Highest(graph, b, c);
            var high2 = Highest(graph, c, b);
            if (high1 == null || high2 == null) return null;
            int sameSide = spec.Sign * (high1 == a ? 1 : -1) * (high2 == d ? 1 : -1);
            return sameSide > 0 ? "Z" : "E";
        }

        // The higher-priority substituent on one end of a double bond (other than its partner), or null when tied.
        static string Highest(MolecularGraph graph, string end, string partner)
        {
            var substituents = Covalent(graph, end);
            substituents.Remove(partner);
            if (substituents.Count == 0) return null;
            if (substituents.Count == 1) return substituents[0];
            var ranked = Ranked(graph, end, substituents);
            return ranked?[0];
        }

        // The neighbors of center in descending CIP priority, or null when any two are tied.
        public static List<string> Ranked(MolecularGraph graph, string center, List<string> neighbors)
        {
            var list = new List<string>(neighbors);
            bool tied = false;
            list.Sort((x, y) =>
            {
                int c = Compare(graph, center, x, y);
                if (c == 0 && x != y) tied = true;
                return -c;
            });
            return tied ? null : list;
        }

        // Positive when the branch from center through x outranks the branch through y.
        public static int Compare(MolecularGraph graph, string center, string x, string y)
        {
            var levelX = new List<Node> { Root(graph, center, x) };
            var levelY = new List<Node> { Root(graph, center, y) };
            int c = levelX[0].Z.CompareTo(levelY[0].Z);
            if (c != 0) return c;
            int limit = graph.Atoms.Count + 2;
            for (int sphere = 0; sphere < limit; sphere++)
            {
                var setsX = Sets(graph, levelX);
                var setsY = Sets(graph, levelY);
                // Sets are compared in the order of their parents, highest first.
                int count = System.Math.Max(setsX.Count, setsY.Count);
                for (int i = 0; i < count; i++)
                {
                    c = CompareSets(i < setsX.Count ? setsX[i] : null, i < setsY.Count ? setsY[i] : null);
                    if (c != 0) return c;
                }
                levelX = Flatten(setsX);
                levelY = Flatten(setsY);
                if (levelX.Count == 0 && levelY.Count == 0) break;
            }
            return 0;
        }

        static Node Root(MolecularGraph graph, string center, string atom) => new Node
        {
            AtomId = atom, Z = Z(graph, atom), Parent = center, Path = new HashSet<string> { center, atom },
        };

        // Each node's substituents (its digraph children), highest atomic number first.
        static List<List<Node>> Sets(MolecularGraph graph, List<Node> level)
        {
            var sets = new List<List<Node>>(level.Count);
            foreach (var node in level)
            {
                var set = Children(graph, node);
                set.Sort((p, q) => q.Z.CompareTo(p.Z));
                sets.Add(set);
            }
            return sets;
        }

        static List<Node> Flatten(List<List<Node>> sets)
        {
            var next = new List<Node>();
            foreach (var set in sets) next.AddRange(set);
            return next;
        }

        static List<Node> Children(MolecularGraph graph, Node node)
        {
            var children = new List<Node>();
            if (node.AtomId == null) return children; // duplicate atoms carry only phantom (zero) substituents
            foreach (var bond in graph.Bonds)
            {
                if (bond.Kind == BondKind.Ionic || !bond.Touches(node.AtomId)) continue;
                var other = bond.Other(node.AtomId);
                int order = System.Math.Max(1, bond.Order);
                int z = Z(graph, other);
                int duplicates = order - 1;
                if (other == node.Parent) { }
                else if (node.Path.Contains(other)) duplicates = order; // ring closure: duplicate, not a revisit
                else
                {
                    var path = new HashSet<string>(node.Path) { other };
                    children.Add(new Node { AtomId = other, Z = z, Parent = node.AtomId, Path = path });
                }
                for (int i = 0; i < duplicates; i++) children.Add(new Node { AtomId = null, Z = z, Parent = node.AtomId, Path = node.Path });
            }
            return children;
        }

        // Lexicographic over atomic numbers (both sorted high to low); a missing substituent is a phantom atom (0).
        static int CompareSets(List<Node> x, List<Node> y)
        {
            int nx = x?.Count ?? 0, ny = y?.Count ?? 0;
            for (int i = 0; i < System.Math.Max(nx, ny); i++)
            {
                int zx = i < nx ? x[i].Z : 0;
                int zy = i < ny ? y[i].Z : 0;
                if (zx != zy) return zx.CompareTo(zy);
            }
            return 0;
        }

        static int Z(MolecularGraph graph, string atomId) => ElementData.AtomicNumber(graph.FindAtom(atomId).Element);

        static List<string> Covalent(MolecularGraph graph, string atomId)
        {
            var list = new List<string>();
            foreach (var bond in graph.Bonds)
                if (bond.Kind == BondKind.Covalent && bond.Touches(atomId)) list.Add(bond.Other(atomId));
            return list;
        }

        static int Parity(int[] permutation)
        {
            int parity = 1;
            var p = (int[])permutation.Clone();
            for (int i = 0; i < p.Length; i++)
                while (p[i] != i)
                {
                    int j = p[i];
                    (p[i], p[j]) = (p[j], p[i]);
                    parity = -parity;
                }
            return parity;
        }
    }
}
