using System;
using System.Collections.Generic;

namespace DrMole.Domain
{
    public enum StereoKind { Tetrahedral, Alkene }

    // How one graph's specified stereo fits another's under an atom mapping (recognition).
    public enum StereoFit { Match, Open, Conflict }

    // CHEM11 G3: a specified stereochemical configuration, stored with the graph and independent of pose
    // (CONTRACTS ChemicalIdentity.specifiedStereo). Unspecified stereo is simply absent.
    // Tetrahedral: Atoms = { center X, a, b, c } (three of X's four neighbors); Sign = sign of (a-X).((b-X)x(c-X)).
    // Alkene: Atoms = { a, B, C, d } for the double bond B=C; Sign +1 when a and d are on the same side (cis).
    public sealed class StereoSpec
    {
        public StereoKind Kind { get; }
        public IReadOnlyList<string> Atoms { get; }
        public int Sign { get; }

        public StereoSpec(StereoKind kind, IReadOnlyList<string> atoms, int sign)
        {
            if (atoms == null || atoms.Count != 4) throw new ArgumentException("A stereo unit names four atoms.", nameof(atoms));
            if (sign != 1 && sign != -1) throw new ArgumentException("Stereo sign is +1 or -1.", nameof(sign));
            Kind = kind;
            Atoms = new List<string>(atoms).AsReadOnly();
            Sign = sign;
        }

        // One configuration per stereo unit: the center, or the double bond's two ends.
        public string Key => Kind == StereoKind.Tetrahedral ? Atoms[0]
            : string.CompareOrdinal(Atoms[1], Atoms[2]) < 0 ? Atoms[1] + "=" + Atoms[2] : Atoms[2] + "=" + Atoms[1];

        // The atoms the configuration belongs to (marked in the view).
        public bool Marks(string atomId) => Kind == StereoKind.Tetrahedral ? Atoms[0] == atomId : Atoms[1] == atomId || Atoms[2] == atomId;

        public StereoSpec Remap(IReadOnlyDictionary<string, string> map)
        {
            var atoms = new string[4];
            for (int i = 0; i < 4; i++)
                if (!map.TryGetValue(Atoms[i], out atoms[i])) return null;
            return new StereoSpec(Kind, atoms, Sign);
        }

        public StereoSpec Mirrored() => new StereoSpec(Kind, Atoms, -Sign);
    }

    public static class StereoRules
    {
        // Keeps the specs that still describe a stereo unit of this graph (last one wins per unit). A spec whose
        // bonds changed or whose center stopped being stereogenic is dropped, so stereo never outlives its unit.
        public static List<StereoSpec> Retain(MolecularGraph graph, IEnumerable<StereoSpec> specs)
        {
            var byKey = new Dictionary<string, StereoSpec>();
            var order = new List<string>();
            Dictionary<string, int> classes = null;
            foreach (var spec in specs)
            {
                if (spec == null) continue;
                if (classes == null) classes = SymmetryClasses(graph);
                if (!Describes(graph, spec, classes)) continue;
                if (!byKey.ContainsKey(spec.Key)) order.Add(spec.Key);
                byKey[spec.Key] = spec;
            }
            var kept = new List<StereoSpec>();
            foreach (var key in order) kept.Add(byKey[key]);
            return kept;
        }

        public static bool IsValid(MolecularGraph graph, StereoSpec spec) => Describes(graph, spec, SymmetryClasses(graph));

        // The stereo unit an atom belongs to, with deterministic reference atoms (ordinal id order), or null.
        // Sign is +1 as a placeholder; callers set it from an explicit choice.
        public static StereoSpec UnitAt(MolecularGraph graph, string atomId)
        {
            var classes = SymmetryClasses(graph);
            var neighbors = Covalent(graph, atomId);
            neighbors.Sort(string.CompareOrdinal);
            if (neighbors.Count == 4)
            {
                var spec = new StereoSpec(StereoKind.Tetrahedral, new[] { atomId, neighbors[0], neighbors[1], neighbors[2] }, 1);
                return Describes(graph, spec, classes) ? spec : null;
            }
            foreach (var bond in graph.Bonds)
            {
                if (bond.Kind != BondKind.Covalent || bond.Order != 2 || !bond.Touches(atomId)) continue;
                var other = bond.Other(atomId);
                var a = First(Covalent(graph, atomId), other);
                var d = First(Covalent(graph, other), atomId);
                if (a == null || d == null) continue;
                var spec = new StereoSpec(StereoKind.Alkene, new[] { a, atomId, other, d }, 1);
                if (Describes(graph, spec, classes)) return spec;
            }
            return null;
        }

        static string First(List<string> ids, string except)
        {
            ids.Sort(string.CompareOrdinal);
            foreach (var id in ids) if (id != except) return id;
            return null;
        }

        static bool Describes(MolecularGraph graph, StereoSpec spec, Dictionary<string, int> classes)
        {
            foreach (var id in spec.Atoms) if (graph.FindAtom(id) == null) return false;
            if (spec.Kind == StereoKind.Tetrahedral)
            {
                var center = spec.Atoms[0];
                var neighbors = Covalent(graph, center);
                if (neighbors.Count != 4) return false;
                foreach (var n in neighbors)
                    if (graph.FindBondBetween(center, n).Order != 1) return false;
                var refs = new HashSet<string> { spec.Atoms[1], spec.Atoms[2], spec.Atoms[3] };
                if (refs.Count != 3 || !refs.IsSubsetOf(neighbors)) return false;
                return Distinct(neighbors, classes);
            }
            string a = spec.Atoms[0], b = spec.Atoms[1], c = spec.Atoms[2], d = spec.Atoms[3];
            var bond = graph.FindBondBetween(b, c);
            if (bond == null || bond.Kind != BondKind.Covalent || bond.Order != 2) return false;
            var nb = Covalent(graph, b);
            var nc = Covalent(graph, c);
            nb.Remove(c);
            nc.Remove(b);
            if (nb.Count != 2 || nc.Count != 2 || !nb.Contains(a) || !nc.Contains(d)) return false;
            if (!Distinct(nb, classes) || !Distinct(nc, classes)) return false;
            // In a ring of seven or fewer atoms the double bond can only be cis; there is no configuration to choose.
            return RingPath(graph, b, c, 6) < 0;
        }

        static bool Distinct(List<string> ids, Dictionary<string, int> classes)
        {
            var seen = new HashSet<int>();
            foreach (var id in ids) if (!seen.Add(classes[id])) return false;
            return true;
        }

        // Covalent neighbor ids (ionic associations are not stereo substituents).
        static List<string> Covalent(MolecularGraph graph, string atomId)
        {
            var list = new List<string>();
            foreach (var bond in graph.Bonds)
                if (bond.Kind == BondKind.Covalent && bond.Touches(atomId)) list.Add(bond.Other(atomId));
            return list;
        }

        // Length of the shortest path b..c that avoids their direct bond, up to maxLength bonds; -1 when none.
        static int RingPath(MolecularGraph graph, string b, string c, int maxLength)
        {
            var depth = new Dictionary<string, int> { [b] = 0 };
            var queue = new Queue<string>();
            queue.Enqueue(b);
            while (queue.Count > 0)
            {
                var id = queue.Dequeue();
                if (depth[id] >= maxLength) continue;
                foreach (var n in Covalent(graph, id))
                {
                    if (id == b && n == c) continue;
                    if (n == c) return depth[id] + 1;
                    if (depth.ContainsKey(n)) continue;
                    depth[n] = depth[id] + 1;
                    queue.Enqueue(n);
                }
            }
            return -1;
        }

        // How `from`'s specified stereo fits `to`'s under an isomorphism from -> to. Only units `to` specifies
        // count: each must be specified the same way in `from` (Match) or be unspecified there (Open).
        public static StereoFit Compare(MolecularGraph from, MolecularGraph to, IReadOnlyDictionary<string, string> map)
        {
            var mapped = new Dictionary<string, StereoSpec>();
            foreach (var spec in from.Stereo)
            {
                var remapped = spec.Remap(map);
                if (remapped != null) mapped[remapped.Key] = remapped;
            }
            var fit = StereoFit.Match;
            foreach (var target in to.Stereo)
            {
                if (!mapped.TryGetValue(target.Key, out var spec)) fit = StereoFit.Open;
                else if (SignIn(to, spec, target) != target.Sign) return StereoFit.Conflict;
            }
            return fit;
        }

        // The configuration of `spec`, restated with the reference atoms of `target` (same unit of `graph`).
        static int SignIn(MolecularGraph graph, StereoSpec spec, StereoSpec target)
        {
            // Tetrahedral: the sign is alternating in the ordered four neighbors (the unnamed fourth appended).
            if (spec.Kind == StereoKind.Tetrahedral) return spec.Sign * Parity(Quad(graph, spec), Quad(graph, target));
            // Alkene: read from the target's end, then flip once per end whose reference substituent differs.
            string a = spec.Atoms[0], d = spec.Atoms[3];
            if (spec.Atoms[1] != target.Atoms[1]) { a = spec.Atoms[3]; d = spec.Atoms[0]; }
            int sign = spec.Sign;
            if (a != target.Atoms[0]) sign = -sign;
            if (d != target.Atoms[3]) sign = -sign;
            return sign;
        }

        static string[] Quad(MolecularGraph graph, StereoSpec spec)
        {
            var quad = new[] { spec.Atoms[1], spec.Atoms[2], spec.Atoms[3], null };
            foreach (var n in Covalent(graph, spec.Atoms[0]))
                if (Array.IndexOf(quad, n) < 0) quad[3] = n;
            return quad;
        }

        // +1 for an even permutation taking `from` to `to`, -1 for odd.
        static int Parity(string[] from, string[] to)
        {
            int sign = 1;
            for (int i = 0; i < from.Length; i++)
                for (int j = i + 1; j < from.Length; j++)
                    if (Array.IndexOf(to, from[i]) > Array.IndexOf(to, from[j])) sign = -sign;
            return sign;
        }

        // Graph symmetry classes by iterative refinement (Morgan-style) over element, charge and bond kind/order.
        // Two substituents of one center share a class when their branches are equivalent. An approximation of
        // full CIP/canonical ranking: pseudo-asymmetric and some symmetric-ring cases are not distinguished.
        public static Dictionary<string, int> SymmetryClasses(MolecularGraph graph)
        {
            var classes = new Dictionary<string, int>();
            var keys = new Dictionary<string, string>();
            foreach (var atom in graph.Atoms) keys[atom.Id] = (int)atom.Element + "," + atom.Charge;
            int count = Rank(keys, classes);
            for (int iteration = 0; iteration < graph.Atoms.Count; iteration++)
            {
                foreach (var atom in graph.Atoms)
                {
                    var parts = new List<string>();
                    foreach (var bond in graph.Bonds)
                        if (bond.Touches(atom.Id))
                            parts.Add((bond.Kind == BondKind.Ionic ? "i" : bond.Kind == BondKind.Coordinate ? (bond.AtomA == atom.Id ? "d" : "a") : bond.Order.ToString()) + ":" + classes[bond.Other(atom.Id)]);
                    parts.Sort(string.CompareOrdinal);
                    keys[atom.Id] = classes[atom.Id] + "|" + string.Join(",", parts);
                }
                int next = Rank(keys, classes);
                if (next == count) break;
                count = next;
            }
            return classes;
        }

        static int Rank(Dictionary<string, string> keys, Dictionary<string, int> classes)
        {
            var distinct = new List<string>(new HashSet<string>(keys.Values));
            distinct.Sort(string.CompareOrdinal);
            var index = new Dictionary<string, int>();
            for (int i = 0; i < distinct.Count; i++) index[distinct[i]] = i;
            foreach (var pair in keys) classes[pair.Key] = index[pair.Value];
            return distinct.Count;
        }

        // The configuration shown by a pose: +1/-1, or 0 when it is too close to flat to read.
        public static int Measure(StereoSpec unit, IReadOnlyDictionary<string, Vec3> positions)
        {
            Vec3 P(int i) => positions[unit.Atoms[i]];
            if (unit.Kind == StereoKind.Tetrahedral)
            {
                var x = P(0);
                double ux = P(1).X - x.X, uy = P(1).Y - x.Y, uz = P(1).Z - x.Z;
                double vx = P(2).X - x.X, vy = P(2).Y - x.Y, vz = P(2).Z - x.Z;
                double wx = P(3).X - x.X, wy = P(3).Y - x.Y, wz = P(3).Z - x.Z;
                double volume = ux * (vy * wz - vz * wy) + uy * (vz * wx - vx * wz) + uz * (vx * wy - vy * wx);
                double scale = Length(ux, uy, uz) * Length(vx, vy, vz) * Length(wx, wy, wz);
                return scale < 1e-12 || Math.Abs(volume) < 0.1 * scale ? 0 : Math.Sign(volume);
            }
            double ax = P(0).X - P(1).X, ay = P(0).Y - P(1).Y, az = P(0).Z - P(1).Z;
            double dx = P(3).X - P(2).X, dy = P(3).Y - P(2).Y, dz = P(3).Z - P(2).Z;
            double dot = ax * dx + ay * dy + az * dz;
            double norm = Length(ax, ay, az) * Length(dx, dy, dz);
            return norm < 1e-12 || Math.Abs(dot) < 0.2 * norm ? 0 : Math.Sign(dot);
        }

        static double Length(double x, double y, double z) => Math.Sqrt(x * x + y * y + z * z);
    }
}
