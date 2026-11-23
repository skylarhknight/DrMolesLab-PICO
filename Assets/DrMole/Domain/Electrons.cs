using System;
using System.Collections.Generic;

namespace DrMole.Domain
{
    // F19 electron view: where every electron of a structure sits in the lab's Lewis / valence-bond picture, derived
    // only from atom identity, formal charge and bonds through LocalStates (CHEMISTRY "Electron view"). Counts follow
    // the bookkeeping exactly; nothing here computes an electron density, spin state, partial charge or energy, and
    // nothing reads the catalog.
    //
    //   per atom      total = Z - formal charge;  core = Z - valence-shell electrons;  valence = valence-shell - charge
    //   covalent      order k: one sigma pair + (k - 1) pi pairs; each atom supplies one electron per order [C02, C18]
    //   coordinate    one sigma pair, both electrons from the donor [C06]
    //   ionic link    no electrons: an association does not transfer them (CHEMISTRY "Ionic structures")
    //   nonbonding    valence - electrons the atom supplies to bonds; an unfinished atom keeps one "available"
    //                 electron per open valence unit (its Lewis symbol [S21]), the rest pair up; d/f-block atoms keep
    //                 theirs in one diffuse group because a Lewis pairing would misstate their d/f configuration.
    public enum ElectronGroupKind
    {
        Core,
        LonePair,
        // One electron at an open valence site of an unfinished atom: what the Lewis symbol shows, not a radical claim.
        Available,
        // A single nonbonding electron left over on a finished atom (isolated Na, Al).
        Unpaired,
        // Nonbonding d/f-block electrons, not placed in VSEPR domains.
        Diffuse,
        Sigma,
        Pi,
    }

    public sealed class ElectronGroup
    {
        // Stable identity used to match groups between two ledgers: "core:O1", "lp:O1:0", "s:b2", "p:b2:1".
        public string Key { get; }
        public ElectronGroupKind Kind { get; }
        // Atom-centered groups: AtomA only. Bond groups: the bond's atoms (AtomA is the donor of a coordinate bond).
        public string AtomA { get; }
        public string AtomB { get; }
        public string BondId { get; }
        public int Electrons { get; }
        // Index among the atom's (or bond's) groups of this kind; pi pairs use it to pick their plane.
        public int Index { get; }
        // Coordinate bond: both electrons came from AtomA.
        public bool Dative { get; }
        // The more electronegative end of a polar bond, toward which the shared pair is drawn; null otherwise.
        public string PolarTowards { get; internal set; }

        public ElectronGroup(string key, ElectronGroupKind kind, string atomA, string atomB, string bondId, int electrons,
            int index, bool dative = false)
        {
            Key = key;
            Kind = kind;
            AtomA = atomA;
            AtomB = atomB;
            BondId = bondId;
            Electrons = electrons;
            Index = index;
            Dative = dative;
        }

        public bool IsBond => Kind == ElectronGroupKind.Sigma || Kind == ElectronGroupKind.Pi;

        // Electrons this group takes from an atom under the bookkeeping.
        public int SuppliedBy(string atomId)
        {
            if (!IsBond) return AtomA == atomId ? Electrons : 0;
            if (Dative) return AtomA == atomId ? Electrons : 0;
            return AtomA == atomId || AtomB == atomId ? Electrons / 2 : 0;
        }
    }

    public sealed class AtomElectrons
    {
        public string AtomId { get; internal set; }
        public Element Element { get; internal set; }
        public int Charge { get; internal set; }
        public int AtomicNumber { get; internal set; }
        public int Core { get; internal set; }
        public int Valence { get; internal set; }
        // Electrons this atom supplies to shared pairs (one per covalent order, two per donated coordinate bond).
        public int Bonding { get; internal set; }
        public int LonePairs { get; internal set; }
        public int Available { get; internal set; }
        public int Unpaired { get; internal set; }
        public int Diffuse { get; internal set; }
        // Bookkeeping holds (no negative nonbonding count); false only for legacy or invalid graphs.
        public bool Consistent { get; internal set; } = true;
        // d/f-block: counts are exact, placement is not modeled.
        public bool Approximate { get; internal set; }

        public int Total => Core + Valence;
        public int Nonbonding => Valence - Bonding;
    }

    // One electron moving between groups when a structure changes. Null From: it arrives from outside the atom
    // (a charge edit adds it); null To: it leaves the atom.
    public readonly struct ElectronMove
    {
        public readonly string AtomId, From, To;
        public ElectronMove(string atomId, string from, string to)
        {
            AtomId = atomId;
            From = from;
            To = to;
        }
    }

    public sealed class ElectronLedger
    {
        public const string Model = "Lewis / valence-bond bookkeeping with VSEPR placement (qualitative positions)";

        readonly Dictionary<string, AtomElectrons> _atoms = new Dictionary<string, AtomElectrons>();
        readonly Dictionary<string, ElectronGroup> _byKey = new Dictionary<string, ElectronGroup>();
        public IReadOnlyList<ElectronGroup> Groups { get; }
        public IReadOnlyList<AtomElectrons> Atoms { get; }
        public int Total { get; }
        // Sum over atoms of Z - charge: what Total must equal.
        public int Expected { get; }
        public bool Conserved => Total == Expected;

        ElectronLedger(List<ElectronGroup> groups, List<AtomElectrons> atoms, int expected)
        {
            Groups = groups;
            Atoms = atoms;
            Expected = expected;
            int total = 0;
            foreach (var g in groups)
            {
                total += g.Electrons;
                _byKey[g.Key] = g;
            }
            foreach (var a in atoms) _atoms[a.AtomId] = a;
            Total = total;
        }

        public AtomElectrons Atom(string atomId) => _atoms.TryGetValue(atomId, out var a) ? a : null;
        public ElectronGroup Group(string key) => key != null && _byKey.TryGetValue(key, out var g) ? g : null;

        // One Why Lens line (F19): the same bookkeeping the electron view draws, summed over the graph.
        public string Summary()
        {
            int valence = 0, core = 0, lonePairs = 0, available = 0, unpaired = 0, diffuse = 0, sigma = 0, pi = 0;
            foreach (var a in Atoms)
            {
                if (!a.Consistent) return "Electrons: not counted (an atom has more bonds than valence electrons)";
                valence += a.Valence;
                core += a.Core;
                lonePairs += a.LonePairs;
                available += a.Available;
                unpaired += a.Unpaired;
                diffuse += a.Diffuse;
            }
            foreach (var g in Groups)
                if (g.Kind == ElectronGroupKind.Sigma) sigma++;
                else if (g.Kind == ElectronGroupKind.Pi) pi++;

            var parts = new List<string>();
            if (sigma + pi > 0) parts.Add(Plural(sigma + pi, "shared pair") + (pi > 0 ? " (" + pi + " pi)" : ""));
            if (lonePairs > 0) parts.Add(Plural(lonePairs, "lone pair"));
            if (available > 0) parts.Add(available + " available for bonding");
            if (unpaired > 0) parts.Add(unpaired + " unpaired");
            if (diffuse > 0) parts.Add(diffuse + " in a d/f group");
            var line = "Electrons: " + valence + " valence";
            if (parts.Count > 0) line += " (" + string.Join(", ", parts) + ")";
            if (core > 0) line += ", " + core + " core";
            return line;
        }

        static string Plural(int n, string noun) => n + " " + noun + (n == 1 ? "" : "s");

        // electronegativity (Pauling, negative when unknown) and polarDifference, when given, mark polar shared pairs
        // with the same rule as the Why Lens (GeometryParameters.PolarBondDifference [C10]).
        public static ElectronLedger Build(MolecularGraph graph, Func<Element, double> electronegativity = null,
            double polarDifference = double.NaN)
        {
            var analysis = ChemistryAnalysis.Analyze(graph);
            var groups = new List<ElectronGroup>();
            var atoms = new List<AtomElectrons>();
            int expected = 0;

            foreach (var bond in graph.Bonds)
            {
                if (bond.Kind == BondKind.Ionic) continue;
                bool dative = bond.Kind == BondKind.Coordinate;
                int order = dative ? 1 : Math.Max(1, bond.Order);
                string towards = Polar(graph, bond, electronegativity, polarDifference);
                groups.Add(new ElectronGroup("s:" + bond.Id, ElectronGroupKind.Sigma, bond.AtomA, bond.AtomB, bond.Id, 2, 0, dative)
                    { PolarTowards = towards });
                for (int i = 0; i < order - 1; i++)
                    groups.Add(new ElectronGroup($"p:{bond.Id}:{i}", ElectronGroupKind.Pi, bond.AtomA, bond.AtomB, bond.Id, 2, i)
                        { PolarTowards = towards });
            }

            foreach (var atom in graph.Atoms)
            {
                var e = new AtomElectrons { AtomId = atom.Id, Element = atom.Element, Charge = atom.Charge };
                e.AtomicNumber = ElementData.AtomicNumber(atom.Element);
                int shell = LocalStates.ValenceElectrons(atom.Element);
                e.Core = Math.Max(0, e.AtomicNumber - shell);
                e.Valence = e.AtomicNumber - atom.Charge - e.Core;
                e.Bonding = graph.Degree(atom.Id) + 2 * graph.Donated(atom.Id);
                expected += e.AtomicNumber - atom.Charge;
                atoms.Add(e);

                if (e.Core > 0) groups.Add(new ElectronGroup("core:" + atom.Id, ElectronGroupKind.Core, atom.Id, null, null, e.Core, 0));
                int nonbonding = e.Nonbonding;
                if (nonbonding < 0)
                {
                    e.Consistent = false;
                    continue;
                }
                if (nonbonding == 0) continue;
                if (OpenShellBlock(atom.Element))
                {
                    e.Approximate = true;
                    e.Diffuse = nonbonding;
                    groups.Add(new ElectronGroup("d:" + atom.Id, ElectronGroupKind.Diffuse, atom.Id, null, null, nonbonding, 0));
                    continue;
                }
                var info = analysis.Atom(atom.Id);
                int open = info != null && !info.Complete ? Math.Max(0, info.OpenUnits) : 0;
                e.Available = Math.Min(open, nonbonding);
                int rest = nonbonding - e.Available;
                e.LonePairs = rest / 2;
                e.Unpaired = rest % 2;
                for (int i = 0; i < e.Available; i++)
                    groups.Add(new ElectronGroup($"av:{atom.Id}:{i}", ElectronGroupKind.Available, atom.Id, null, null, 1, i));
                for (int i = 0; i < e.LonePairs; i++)
                    groups.Add(new ElectronGroup($"lp:{atom.Id}:{i}", ElectronGroupKind.LonePair, atom.Id, null, null, 2, i));
                if (e.Unpaired > 0)
                    groups.Add(new ElectronGroup("un:" + atom.Id, ElectronGroupKind.Unpaired, atom.Id, null, null, 1, 0));
            }
            return new ElectronLedger(groups, atoms, expected);
        }

        // d- and f-block metals: nonbonding electrons stay in one diffuse group.
        public static bool OpenShellBlock(Element element) =>
            ElementData.FamilyOf(element) == ElementData.Family.Metal
            && (ElementData.IsDBlock(element) || ElementData.Group(element) == 0);

        static string Polar(MolecularGraph graph, Bond bond, Func<Element, double> electronegativity, double threshold)
        {
            if (electronegativity == null || !(threshold > 0)) return null;
            double a = electronegativity(graph.FindAtom(bond.AtomA).Element);
            double b = electronegativity(graph.FindAtom(bond.AtomB).Element);
            if (!(a >= 0) || !(b >= 0) || Math.Abs(a - b) < threshold) return null;
            return a > b ? bond.AtomA : bond.AtomB;
        }

        // Electron moves that turn `before` into `after`, one entry per electron. Per atom, compares how many
        // electrons it supplies to each group and pairs every loss with a gain in a deterministic order; unmatched
        // electrons arrive from or leave to outside. Atoms present in only one ledger produce no moves (they
        // appear or disappear whole).
        public static List<ElectronMove> Diff(ElectronLedger before, ElectronLedger after)
        {
            var moves = new List<ElectronMove>();
            if (before == null || after == null) return moves;
            foreach (var atom in after.Atoms)
            {
                if (before.Atom(atom.AtomId) == null) continue;
                var was = Supplied(before, atom.AtomId);
                var now = Supplied(after, atom.AtomId);
                var losses = new List<string>();
                var gains = new List<string>();
                foreach (var pair in was)
                {
                    now.TryGetValue(pair.Key, out var n);
                    for (int i = n; i < pair.Value; i++) losses.Add(pair.Key);
                }
                foreach (var pair in now)
                {
                    was.TryGetValue(pair.Key, out var w);
                    for (int i = w; i < pair.Value; i++) gains.Add(pair.Key);
                }
                // Core never moves; bond pairs and open sites trade first so a new bond draws from an available electron.
                losses.Sort((x, y) => Compare(before, x, y));
                gains.Sort((x, y) => Compare(after, x, y));
                int k = Math.Min(losses.Count, gains.Count);
                for (int i = 0; i < k; i++) moves.Add(new ElectronMove(atom.AtomId, losses[i], gains[i]));
                for (int i = k; i < losses.Count; i++) moves.Add(new ElectronMove(atom.AtomId, losses[i], null));
                for (int i = k; i < gains.Count; i++) moves.Add(new ElectronMove(atom.AtomId, null, gains[i]));
            }
            return moves;
        }

        static int Compare(ElectronLedger ledger, string x, string y)
        {
            int c = Rank(ledger.Group(x)).CompareTo(Rank(ledger.Group(y)));
            return c != 0 ? c : string.CompareOrdinal(x, y);
        }

        static int Rank(ElectronGroup g)
        {
            if (g == null) return 9;
            switch (g.Kind)
            {
                case ElectronGroupKind.Sigma:
                case ElectronGroupKind.Pi: return 0;
                case ElectronGroupKind.Available: return 1;
                case ElectronGroupKind.Unpaired: return 2;
                case ElectronGroupKind.LonePair: return 3;
                case ElectronGroupKind.Diffuse: return 4;
                default: return 5;
            }
        }

        static Dictionary<string, int> Supplied(ElectronLedger ledger, string atomId)
        {
            var map = new Dictionary<string, int>();
            foreach (var g in ledger.Groups)
            {
                if (g.Kind == ElectronGroupKind.Core) continue;
                int n = g.SuppliedBy(atomId);
                if (n > 0) map[g.Key] = n;
            }
            return map;
        }
    }

    // Placement of an atom's nonbonding domains: electron domains repel, so extra domains spread over the sphere away
    // from the fixed bond directions (VSEPR [C01]). For up to four domains this reproduces the ideal linear,
    // trigonal and tetrahedral directions; with more it fills the largest gaps (SF4's lone pair goes equatorial).
    public static class ElectronDomains
    {
        const int Iterations = 60;
        const double Step = 0.15;

        // Unit directions for `count` extra domains around a center whose bonds point along `fixedDirections`.
        public static List<Vec3> Spread(IReadOnlyList<Vec3> fixedDirections, int count, Vec3 hint)
        {
            var result = new List<Vec3>(count);
            if (count <= 0) return result;
            var fixedUnits = new List<Vec3>();
            foreach (var d in fixedDirections)
            {
                var u = Unit(d);
                if (Length(u) > 0.5) fixedUnits.Add(u);
            }
            // Deterministic seed: free sites from the shared VSEPR helper where it applies, else a spiral.
            var seeds = new List<Vec3>(fixedUnits);
            int domains = fixedUnits.Count + count;
            var h = Length(hint) > 1e-9 ? Unit(hint) : new Vec3(0, 1, 0);
            for (int i = 0; i < count; i++)
            {
                Vec3 seed;
                if (seeds.Count == 0) seed = h;
                else if (domains <= 4) seed = Unit(GeometryParameters.FreeSite(seeds, domains, h));
                else seed = Spiral(i, count);
                // Coincident with an existing direction: nudge along the spiral so repulsion has a gradient.
                foreach (var s in seeds)
                    if (Dot(s, seed) > 0.999) { seed = Unit(Add(seed, Scale(Spiral(i + 1, count + 2), 0.5))); break; }
                result.Add(seed);
                seeds.Add(seed);
            }
            if (domains <= 1) return result;

            // Relax the free directions under 1/d^2 repulsion from every other domain.
            var forces = new Vec3[count];
            for (int it = 0; it < Iterations; it++)
            {
                for (int i = 0; i < count; i++)
                {
                    var f = new Vec3(0, 0, 0);
                    var p = result[i];
                    foreach (var q in fixedUnits) f = Add(f, Push(p, q));
                    for (int j = 0; j < count; j++) if (j != i) f = Add(f, Push(p, result[j]));
                    // Keep only the tangential part.
                    forces[i] = Sub(f, Scale(p, Dot(f, p)));
                }
                for (int i = 0; i < count; i++)
                {
                    double l = Length(forces[i]);
                    if (l < 1e-12) continue;
                    result[i] = Unit(Add(result[i], Scale(forces[i], Step * Math.Min(1, 1 / l))));
                }
            }
            return result;
        }

        static Vec3 Push(Vec3 p, Vec3 q)
        {
            var d = Sub(p, q);
            double l2 = Dot(d, d);
            if (l2 < 1e-8) return new Vec3(0, 0, 0);
            return Scale(d, 1 / (l2 * Math.Sqrt(l2)));
        }

        static Vec3 Spiral(int i, int n)
        {
            double y = 1 - 2 * (i + 0.5) / Math.Max(1, n);
            double r = Math.Sqrt(Math.Max(0, 1 - y * y));
            double a = i * 2.39996323;
            return new Vec3(Math.Cos(a) * r, y, Math.Sin(a) * r);
        }

        static Vec3 Add(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        static Vec3 Sub(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        static Vec3 Scale(Vec3 a, double s) => new Vec3(a.X * s, a.Y * s, a.Z * s);
        static double Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        static double Length(Vec3 a) => Math.Sqrt(Dot(a, a));
        static Vec3 Unit(Vec3 a)
        {
            double l = Length(a);
            return l < 1e-12 ? new Vec3(0, 0, 0) : Scale(a, 1 / l);
        }
    }
}
