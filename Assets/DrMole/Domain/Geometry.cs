using System;
using System.Collections.Generic;

namespace DrMole.Domain
{
    public enum GeometryStatus { Converged, Budget, Empty }

    public sealed class GeometryResult
    {
        public GeometryStatus Status { get; internal set; }
        public int Iterations { get; internal set; }
        // Dimensionless illustrative score (not an energy); 0 when every target is met.
        public double Score { get; internal set; }
        public GeometrySupport Support { get; internal set; }
        public IReadOnlyList<string> Reasons { get; internal set; }
    }

    // Environment-keyed geometry parameters (CHEMISTRY "Angles and lengths"), loaded from content by ContentLoader.
    // Keyed by element and bond order, never by compound. Radii are sourced; the association/overlap spacing is
    // documented implementation tuning. Lengths in angstrom.
    public sealed class GeometryParameters
    {
        public int Version { get; }
        // CHEM08 assembly spacing between associated ions, in the same illustration units as the shipped layouts.
        public double AssociationLength { get; }
        // Non-neighbor atoms closer than this multiple of their single-bond radii are pushed apart.
        public double OverlapFactor { get; }
        // F06: a covalent bond is treated as polar when the atoms' electronegativity difference reaches this [C10].
        public double PolarBondDifference { get; }
        // F06 hydrogen-bond hints: smallest donor-H...acceptor angle, degrees [C13].
        public double HydrogenBondMinAngle { get; }

        // Van der Waals radii (angstrom) for the hydrogen-bond partners H, N, O, F [C12].
        static readonly Element[] HydrogenBondElements = { Element.H, Element.N, Element.O, Element.F };
        readonly Dictionary<Element, double> _vanDerWaals;

        // Single/double/triple covalent radii; 0 = no listed value for that order.
        readonly Dictionary<Element, (double single, double dbl, double triple)> _radii;

        public GeometryParameters(int version, IDictionary<Element, (double single, double dbl, double triple)> radii,
            double associationLength, double overlapFactor, double polarBondDifference,
            IDictionary<Element, double> vanDerWaals, double hydrogenBondMinAngle)
        {
            if (version < 1) throw new ArgumentException("Geometry parameter version must be positive.");
            if (!(associationLength > 0) || !(overlapFactor > 0))
                throw new ArgumentException("Association length and overlap factor must be positive.");
            if (!(polarBondDifference > 0)) throw new ArgumentException("Polar bond difference must be positive.");
            if (!(hydrogenBondMinAngle > 0 && hydrogenBondMinAngle < 180))
                throw new ArgumentException("Hydrogen-bond angle must lie between 0 and 180 degrees.");
            _vanDerWaals = new Dictionary<Element, double>(vanDerWaals);
            foreach (var e in HydrogenBondElements)
                if (!_vanDerWaals.TryGetValue(e, out var w) || !(w > 0)) throw new ArgumentException($"No van der Waals radius for {e}.");
            _radii = new Dictionary<Element, (double, double, double)>(radii);
            // A missing parameter must not disable a valid edit, so every buildable element needs a single-bond radius.
            foreach (Element e in Enum.GetValues(typeof(Element)))
            {
                if (!_radii.TryGetValue(e, out var r)) throw new ArgumentException($"No covalent radius for {e}.");
                if (!(r.single > 0) || r.dbl < 0 || r.triple < 0) throw new ArgumentException($"Invalid covalent radius for {e}.");
            }
            Version = version;
            AssociationLength = associationLength;
            OverlapFactor = overlapFactor;
            PolarBondDifference = polarBondDifference;
            HydrogenBondMinAngle = hydrogenBondMinAngle;
        }

        // NaN for elements without a listed radius.
        public double VanDerWaalsRadius(Element element) => _vanDerWaals.TryGetValue(element, out var r) ? r : double.NaN;

        // Fallback precedence: the order's own radius, else the next lower listed order.
        public double Radius(Element element, int order)
        {
            var r = _radii[element];
            return order >= 3 && r.triple > 0 ? r.triple : order >= 2 && r.dbl > 0 ? r.dbl : r.single;
        }

        public double BondLength(Element a, Element b, int order) => Radius(a, order) + Radius(b, order);

        public double OverlapDistance(Element a, Element b) => OverlapFactor * (Radius(a, 1) + Radius(b, 1));

        // Ideal angle between neighbor directions for a number of steric domains [C01]; NaN when not modeled.
        public static double IdealAngle(int domains)
        {
            switch (domains)
            {
                case 2: return Math.PI;
                case 3: return 2 * Math.PI / 3;
                case 4: return Math.Acos(-1.0 / 3.0);
                default: return double.NaN;
            }
        }

        // Steric domains around a center: neighbors + open covalent units (each provisionally one future
        // neighbor) + lone pairs of the completed state, less lone pairs already shared as coordinate bonds (the
        // donated pair is counted as its neighbor). 0 when the state has no lone-pair description.
        public static int Domains(LocalState state, int neighbors, int openUnits, int donated = 0)
        {
            if (state == null) return 0;
            int nonbonding = state.NonbondingElectrons;
            if (nonbonding < 0 || nonbonding % 2 != 0) return 0;
            return neighbors + openUnits + nonbonding / 2 - donated;
        }

        // Bond directions of an ideal shape with five or more domains, or square planar [C01, C14]: trigonal
        // bipyramid lone pairs equatorial, octahedral lone pairs opposite. Null for shapes with one ideal angle.
        public static Vec3[] Slots(ShapeClass shape)
        {
            var up = new Vec3(0, 0, 1);
            var down = new Vec3(0, 0, -1);
            Vec3 Eq(int i, int n) => new Vec3(Math.Cos(2 * Math.PI * i / n), Math.Sin(2 * Math.PI * i / n), 0);
            switch (shape)
            {
                case ShapeClass.TrigonalBipyramidal: return new[] { up, down, Eq(0, 3), Eq(1, 3), Eq(2, 3) };
                case ShapeClass.Seesaw: return new[] { up, down, Eq(0, 3), Eq(1, 3) };
                case ShapeClass.TShaped: return new[] { up, down, Eq(0, 3) };
                case ShapeClass.Octahedral: return new[] { up, down, Eq(0, 4), Eq(1, 4), Eq(2, 4), Eq(3, 4) };
                case ShapeClass.SquarePyramidal: return new[] { up, Eq(0, 4), Eq(1, 4), Eq(2, 4), Eq(3, 4) };
                case ShapeClass.SquarePlanar: return new[] { Eq(0, 4), Eq(1, 4), Eq(2, 4), Eq(3, 4) };
                case ShapeClass.PentagonalBipyramidal: return new[] { up, down, Eq(0, 5), Eq(1, 5), Eq(2, 5), Eq(3, 5), Eq(4, 5) };
                default: return null;
            }
        }

        // Unit direction for a new neighbor of a center, from its existing (covalent) neighbor directions and its
        // domain count. hint (e.g. where the incoming atom is) picks between equivalent sites; it is also the
        // fallback when no ideal angle is modeled or the neighbors are degenerate.
        public static Vec3 FreeSite(IReadOnlyList<Vec3> neighbors, int domains, Vec3 hint)
        {
            var h = Unit(hint, new Vec3(0, 1, 0));
            int k = neighbors.Count;
            double ideal = IdealAngle(domains);
            if (k == 0 || domains <= k || double.IsNaN(ideal)) return h;
            if (k == 1)
            {
                var u = Unit(neighbors[0], h);
                var p = Unit(Sub(h, Scale(u, Dot(h, u))), Perpendicular(u));
                return Unit(Add(Scale(u, Math.Cos(ideal)), Scale(p, Math.Sin(ideal))), h);
            }
            var sum = new Vec3(0, 0, 0);
            foreach (var n in neighbors) sum = Add(sum, Unit(n, new Vec3(0, 0, 0)));
            if (Length(sum) < 1e-6)
                // Opposed neighbors: any direction perpendicular to them, nearest the hint.
                return Unit(Sub(h, Scale(Unit(neighbors[0], h), Dot(h, Unit(neighbors[0], h)))), Perpendicular(Unit(neighbors[0], h)));
            var back = Scale(Unit(sum, h), -1);
            if (k == 2 && domains == 4)
            {
                // Two tetrahedral sites remain, symmetric about the neighbors' plane; take the one nearer the hint.
                var normal = Cross(Unit(neighbors[0], h), Unit(neighbors[1], h));
                if (Length(normal) < 1e-6) return back;
                normal = Unit(normal, h);
                if (Dot(normal, h) < 0) normal = Scale(normal, -1);
                double half = ideal / 2;
                return Unit(Add(Scale(back, Math.Cos(half)), Scale(normal, Math.Sin(half))), back);
            }
            return back;
        }

        static Vec3 Add(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        static Vec3 Sub(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        static Vec3 Scale(Vec3 a, double s) => new Vec3(a.X * s, a.Y * s, a.Z * s);
        static double Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        static double Length(Vec3 a) => Math.Sqrt(Dot(a, a));
        static Vec3 Cross(Vec3 a, Vec3 b) => new Vec3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        static Vec3 Unit(Vec3 a, Vec3 fallback)
        {
            double l = Length(a);
            return l < 1e-9 ? fallback : Scale(a, 1 / l);
        }
        // A deterministic perpendicular built from the least-aligned world axis.
        static Vec3 Perpendicular(Vec3 u)
        {
            var axis = Math.Abs(u.X) <= Math.Abs(u.Y) && Math.Abs(u.X) <= Math.Abs(u.Z) ? new Vec3(1, 0, 0)
                : Math.Abs(u.Y) <= Math.Abs(u.Z) ? new Vec3(0, 1, 0) : new Vec3(0, 0, 1);
            return Unit(Cross(u, axis), new Vec3(1, 0, 0));
        }
    }

    // Qualitative constrained geometry minimizer (CHEMISTRY G2/G3): bond-length, angle, double-bond planarity and
    // overlap terms with a bounded L-BFGS descent with backtracking. Positions in angstrom. No catalog input, no physics.
    public sealed class GeometrySolver
    {
        public const int DefaultIterations = 400;
        const double BondWeight = 1.0, AngleWeight = 0.3, LinearWeight = 0.3, OverlapWeight = 0.5, PlanarWeight = 0.5;
        // Specified stereo: one-sided terms that only act when a configuration drifts toward or past flat.
        const double StereoWeight = 1.0, ChiralMargin = 0.35, CisTransMargin = 0.25;
        const double MaxStep = 0.1, GradientTolerance = 1e-6;
        const int Memory = 8;
        readonly double[][] _s = new double[Memory][], _y = new double[Memory][];
        readonly double[] _rho = new double[Memory], _alpha = new double[Memory];

        struct Pair { public int A, B; public double Target; }
        // A center whose pair angles come from an ideal shape's slots; Terms index its angle terms pair by pair.
        struct Template { public int Center; public int[] Neighbors; public Vec3[] Slots; public List<int> Terms; }
        readonly List<Template> _templates = new List<Template>();
        struct Angle { public int Center, A, B; public double Cos; public bool Linear; }
        // Substituents a-B=C-d of a double bond between trigonal centers; Scale normalizes the triple product.
        struct Planar { public int A, B, C, D; public double Scale; }
        // Specified stereo (StereoSpec): tetrahedral B = center, A/C/D the references; alkene A-B=C-D.
        struct Chiral
        {
            public int A, B, C, D;
            public int Sign;
            public double Scale;
            public bool Alkene;
            // Atoms moved together to invert a wrong start: tetrahedral, the center and its fourth substituent's
            // branch (umbrella flip); alkene, the branches on C's side (half turn about B=C).
            public int[] Flip;
        }

        readonly int _n;
        readonly List<Pair> _bonds = new List<Pair>();
        readonly List<Angle> _angles = new List<Angle>();
        readonly List<Pair> _overlaps = new List<Pair>();
        readonly List<Planar> _planars = new List<Planar>();
        readonly List<Chiral> _chirals = new List<Chiral>();
        Pair[] _bondTerms, _overlapTerms;
        Angle[] _angleTerms;
        Planar[] _planarTerms;
        Chiral[] _chiralTerms;
        readonly string[] _ids;
        readonly List<int> _pyramidal = new List<int>();
        readonly Dictionary<int, (int, int, int)> _first = new Dictionary<int, (int, int, int)>();
        public ChemistryAnalysis Analysis { get; }
        public GeometryParameters Parameters { get; }

        public GeometrySolver(MolecularGraph graph, GeometryParameters parameters)
        {
            Parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
            _n = graph.Atoms.Count;
            _ids = new string[_n];
            var index = new Dictionary<string, int>();
            for (int i = 0; i < _n; i++) { _ids[i] = graph.Atoms[i].Id; index[_ids[i]] = i; }
            Analysis = ChemistryAnalysis.Analyze(graph);

            var linked = new HashSet<long>();
            var covalent = new List<int>[_n];
            for (int i = 0; i < _n; i++) covalent[i] = new List<int>();
            foreach (var bond in graph.Bonds)
            {
                int a = index[bond.AtomA], b = index[bond.AtomB];
                var ea = graph.Atoms[a].Element;
                var eb = graph.Atoms[b].Element;
                // Ionic links never enter the covalent length/angle terms (CHEMISTRY "Ionic structures").
                double target = bond.Kind == BondKind.Ionic ? parameters.AssociationLength
                    : parameters.BondLength(ea, eb, bond.Order);
                _bonds.Add(new Pair { A = a, B = b, Target = target });
                linked.Add(Key(a, b));
                // Coordinate bonds are neighbor directions like covalent ones (a shared lone pair).
                if (bond.Kind != BondKind.Ionic) { covalent[a].Add(b); covalent[b].Add(a); }
            }

            var bonded = new HashSet<long>(linked);
            bool strained = false;
            var domainsOf = new int[_n];
            for (int c = 0; c < _n; c++)
            {
                var info = Analysis.Atom(_ids[c]);
                int domains = GeometryParameters.Domains(info.State, covalent[c].Count, info.OpenUnits, graph.Donated(_ids[c]));
                // Coordination centers and five-domain linear centers (XeF2) take the domain count of their shape.
                if (info.Shape == ShapeClass.Linear) domains = 2;
                else if (graph.Accepted(_ids[c]) > 0 && ConnectionRules.IsMetal(graph.Atoms[c].Element))
                    domains = info.Shape == ShapeClass.TrigonalPlanar ? 3 : info.Shape == ShapeClass.Tetrahedral ? 4 : 0;
                domainsOf[c] = domains;
                if (covalent[c].Count < 2) continue;
                var slots = GeometryParameters.Slots(info.Shape);
                if (slots != null && slots.Length == covalent[c].Count)
                {
                    // Angles differ by pair (90, 120, 180 degrees); which neighbor takes which slot is matched to
                    // the starting pose in Start.
                    var template = new Template { Center = c, Neighbors = covalent[c].ToArray(), Slots = slots, Terms = new List<int>() };
                    for (int i = 0; i < template.Neighbors.Length; i++)
                        for (int j = i + 1; j < template.Neighbors.Length; j++)
                        {
                            template.Terms.Add(_angles.Count);
                            _angles.Add(new Angle { Center = c, A = template.Neighbors[i], B = template.Neighbors[j], Cos = 0 });
                            linked.Add(Key(template.Neighbors[i], template.Neighbors[j]));
                        }
                    _templates.Add(template);
                    continue;
                }
                double ideal = GeometryParameters.IdealAngle(domains);
                if (double.IsNaN(ideal)) continue;
                var list = covalent[c];
                if (domains == 4 && list.Count >= 3)
                {
                    _pyramidal.Add(c);
                    _first[c] = (list[0], list[1], list[2]);
                }
                for (int i = 0; i < list.Count; i++)
                    for (int j = i + 1; j < list.Count; j++)
                    {
                        // A 3- or 4-membered ring fixes its internal angle near 60 or 90 degrees; aiming that pair at
                        // the domain angle would only stretch the ring bonds. Other angles at the center keep it.
                        int ring = SmallRing(covalent, bonded, c, list[i], list[j]);
                        double cos = ring == 3 ? 0.5 : ring == 4 ? 0 : Math.Cos(ideal);
                        strained |= ring > 0;
                        _angles.Add(new Angle { Center = c, A = list[i], B = list[j], Cos = cos, Linear = domains == 2 && ring == 0 });
                        linked.Add(Key(list[i], list[j]));
                    }
            }

            // A double bond between two trigonal centers keeps its substituents in one plane (no rotation about the
            // pi bond). Both cis and trans are minima, so the starting pose keeps E/Z isomers distinct.
            foreach (var bond in graph.Bonds)
            {
                if (bond.Kind != BondKind.Covalent || bond.Order != 2) continue;
                int b = index[bond.AtomA], c = index[bond.AtomB];
                if (domainsOf[b] != 3 || domainsOf[c] != 3) continue;
                double bc = parameters.BondLength(graph.Atoms[b].Element, graph.Atoms[c].Element, 2);
                foreach (var a in covalent[b])
                {
                    if (a == c) continue;
                    double ab = parameters.BondLength(graph.Atoms[a].Element, graph.Atoms[b].Element, Order(graph, a, b));
                    foreach (var d in covalent[c])
                    {
                        if (d == b) continue;
                        double cd = parameters.BondLength(graph.Atoms[c].Element, graph.Atoms[d].Element, Order(graph, c, d));
                        _planars.Add(new Planar { A = a, B = b, C = c, D = d, Scale = 1 / (ab * bc * cd) });
                    }
                }
            }

            foreach (var spec in graph.Stereo)
            {
                int a = index[spec.Atoms[0]], b = index[spec.Atoms[1]], c = index[spec.Atoms[2]], d = index[spec.Atoms[3]];
                double L(int x, int y) => parameters.BondLength(graph.Atoms[x].Element, graph.Atoms[y].Element, Order(graph, x, y));
                var flip = new List<int>();
                if (spec.Kind == StereoKind.Tetrahedral)
                {
                    flip.Add(a);
                    foreach (var n in covalent[a])
                        if (n != b && n != c && n != d) flip.AddRange(Branch(covalent, n, a));
                    _chirals.Add(new Chiral { B = a, A = b, C = c, D = d, Sign = spec.Sign, Scale = 1 / (L(a, b) * L(a, c) * L(a, d)), Flip = flip.ToArray() });
                }
                else
                {
                    foreach (var n in covalent[c])
                        if (n != b) flip.AddRange(Branch(covalent, n, c));
                    _chirals.Add(new Chiral { A = a, B = b, C = c, D = d, Sign = spec.Sign, Scale = 1 / (L(a, b) * L(c, d)), Alkene = true, Flip = flip.ToArray() });
                }
            }

            // Every other pair (1-4 and beyond included) only repels when too close.
            for (int a = 0; a < _n; a++)
                for (int b = a + 1; b < _n; b++)
                    if (!linked.Contains(Key(a, b)))
                        _overlaps.Add(new Pair
                        {
                            A = a, B = b,
                            Target = parameters.OverlapDistance(graph.Atoms[a].Element, graph.Atoms[b].Element),
                        });
            _bondTerms = _bonds.ToArray();
            _angleTerms = _angles.ToArray();
            _overlapTerms = _overlaps.ToArray();
            _planarTerms = _planars.ToArray();
            _chiralTerms = _chirals.ToArray();

            _support = Analysis.Support;
            var reasons = new List<string>(Analysis.Reasons);
            if (strained)
            {
                if (_support == GeometrySupport.Supported) _support = GeometrySupport.Approximate;
                reasons.Add("Small ring: its ring angles are held near 60 or 90 degrees instead of the ideal domain angle.");
            }
            _reasons = reasons;
        }

        readonly GeometrySupport _support;
        readonly IReadOnlyList<string> _reasons;

        // 3 when a and b (both bonded to center) are bonded to each other, 4 when they share another neighbor, else 0.
        static int SmallRing(List<int>[] covalent, HashSet<long> bonded, int center, int a, int b)
        {
            if (bonded.Contains(Key(a, b))) return 3;
            foreach (var e in covalent[a])
                if (e != center && covalent[e].Contains(b)) return 4;
            return 0;
        }

        // Atoms reached from start without passing through exclude; just start when the branch rings back to it.
        static List<int> Branch(List<int>[] covalent, int start, int exclude)
        {
            var seen = new HashSet<int> { start };
            var stack = new Stack<int>();
            stack.Push(start);
            while (stack.Count > 0)
            {
                int id = stack.Pop();
                foreach (var n in covalent[id])
                {
                    if (n == exclude) { if (id != start) return new List<int> { start }; continue; }
                    if (seen.Add(n)) stack.Push(n);
                }
            }
            return new List<int>(seen);
        }

        int Order(MolecularGraph graph, int a, int b) => graph.FindBondBetween(_ids[a], _ids[b]).Order;

        static long Key(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;

        // Relaxes positions in place in one call (missing ids start at the origin and are spread deterministically).
        // anchorId, when given, keeps that atom where it started; otherwise the centroid is preserved.
        public GeometryResult Relax(IDictionary<string, Vec3> positions, string anchorId = null, int maxIterations = DefaultIterations)
        {
            Start(positions, anchorId);
            Step(maxIterations);
            Read(positions);
            return Result;
        }

        // Resumable form for bounded per-frame scheduling: Start once, Step in slices, Read coherent iterations.
        double[] _x, _g, _trial, _gTrial, _direction;
        double _score, _ax, _ay, _az;
        int _anchor, _history, _newest;
        Vec3 _before;
        public GeometryResult Result { get; private set; }
        public bool Done => Result == null || Result.Status != GeometryStatus.Budget;
        // Terms evaluated per objective call; schedulers divide their work budget by this.
        public int TermCount => _bonds.Count + _angles.Count + _overlaps.Count + _planars.Count + _chirals.Count;

        public void Start(IDictionary<string, Vec3> positions, string anchorId = null)
        {
            Result = new GeometryResult { Support = _support, Reasons = _reasons, Status = GeometryStatus.Budget };
            if (_n == 0) { Result.Status = GeometryStatus.Empty; return; }
            int length = _n * 3;
            if (_x == null)
            {
                _x = new double[length]; _g = new double[length]; _trial = new double[length];
                _gTrial = new double[length]; _direction = new double[length];
                for (int m = 0; m < Memory; m++) { _s[m] = new double[length]; _y[m] = new double[length]; }
            }
            for (int i = 0; i < _n; i++)
            {
                positions.TryGetValue(_ids[i], out var p);
                _x[i * 3] = p.X; _x[i * 3 + 1] = p.Y; _x[i * 3 + 2] = p.Z;
            }
            _anchor = anchorId == null ? -1 : Array.IndexOf(_ids, anchorId);
            if (_anchor >= 0) { _ax = _x[_anchor * 3]; _ay = _x[_anchor * 3 + 1]; _az = _x[_anchor * 3 + 2]; }
            _before = Centroid(_x);
            Seed(_x);
            AssignTemplates(_x);
            _score = Evaluate(_x, _g);
            _history = 0;
            _newest = -1;
            Result.Score = _score;
        }

        // Runs up to maxIterations more iterations; returns true once converged (or nothing to do).
        public bool Step(int maxIterations)
        {
            if (Done) return true;
            var x = _x; var g = _g; var trial = _trial; var gTrial = _gTrial; var direction = _direction;
            for (int done = 0; done < maxIterations; done++)
            {
                if (MaxAbs(g) < GradientTolerance) { Result.Status = GeometryStatus.Converged; break; }
                Direction(g, direction, _history, _newest);
                double slope = Dot(direction, g);
                if (slope >= 0)
                {
                    // Not a descent direction: drop the curvature history and use steepest descent.
                    _history = 0;
                    for (int k = 0; k < g.Length; k++) direction[k] = -g[k];
                    slope = -Dot(g, g);
                }
                // Backtracking (Armijo) keeps every accepted step downhill; MaxStep bounds any atom's move.
                double t = 1, trialScore = double.PositiveInfinity;
                bool accepted = false;
                for (int tries = 0; tries < 30; tries++)
                {
                    TakeStep(x, direction, t, trial);
                    trialScore = Evaluate(trial, gTrial);
                    if (trialScore <= _score + 1e-4 * t * slope) { accepted = true; break; }
                    t *= 0.5;
                }
                if (!accepted) { Result.Status = GeometryStatus.Converged; break; }
                _newest = (_newest + 1) % Memory;
                double sy = 0;
                var sNew = _s[_newest]; var yNew = _y[_newest];
                for (int k = 0; k < x.Length; k++)
                {
                    sNew[k] = trial[k] - x[k];
                    yNew[k] = gTrial[k] - g[k];
                    sy += sNew[k] * yNew[k];
                }
                _rho[_newest] = sy > 1e-18 ? 1 / sy : 0;
                _history = sy > 1e-18 ? Math.Min(_history + 1, Memory) : 0;
                Array.Copy(trial, x, x.Length);
                Array.Copy(gTrial, g, g.Length);
                bool stalled = _score - trialScore <= 1e-15 * (1 + _score);
                _score = trialScore;
                Result.Iterations++;
                if (stalled) { Result.Status = GeometryStatus.Converged; break; }
            }
            Result.Score = _score;
            return Done;
        }

        // Writes the current iterate, translated so the anchor (or else the starting centroid) stays fixed.
        public void Read(IDictionary<string, Vec3> positions)
        {
            if (_n == 0 || _x == null) return;
            var x = _x;
            double dx, dy, dz;
            if (_anchor >= 0) { dx = _ax - x[_anchor * 3]; dy = _ay - x[_anchor * 3 + 1]; dz = _az - x[_anchor * 3 + 2]; }
            else
            {
                var after = Centroid(x);
                dx = _before.X - after.X; dy = _before.Y - after.Y; dz = _before.Z - after.Z;
            }
            for (int i = 0; i < _n; i++)
                positions[_ids[i]] = new Vec3(x[i * 3] + dx, x[i * 3 + 1] + dy, x[i * 3 + 2] + dz);
        }

        public double Score(IDictionary<string, Vec3> positions)
        {
            var x = new double[_n * 3];
            for (int i = 0; i < _n; i++)
            {
                var p = positions[_ids[i]];
                x[i * 3] = p.X; x[i * 3 + 1] = p.Y; x[i * 3 + 2] = p.Z;
            }
            return Evaluate(x, new double[x.Length]);
        }

        // Analytic gradient for derivative tests.
        public double[] Gradient(IDictionary<string, Vec3> positions)
        {
            var x = new double[_n * 3];
            for (int i = 0; i < _n; i++)
            {
                var p = positions[_ids[i]];
                x[i * 3] = p.X; x[i * 3 + 1] = p.Y; x[i * 3 + 2] = p.Z;
            }
            var g = new double[x.Length];
            Evaluate(x, g);
            return g;
        }

        public IReadOnlyList<string> AtomIds => _ids;

        Vec3 Centroid(double[] x)
        {
            double sx = 0, sy = 0, sz = 0;
            for (int i = 0; i < _n; i++) { sx += x[i * 3]; sy += x[i * 3 + 1]; sz += x[i * 3 + 2]; }
            return new Vec3(sx / _n, sy / _n, sz / _n);
        }

        static double Dot(double[] a, double[] b)
        {
            double sum = 0;
            for (int k = 0; k < a.Length; k++) sum += a[k] * b[k];
            return sum;
        }

        // L-BFGS two-loop recursion: direction = -H*g from the last `history` curvature pairs.
        void Direction(double[] g, double[] d, int history, int newest)
        {
            for (int k = 0; k < g.Length; k++) d[k] = -g[k];
            if (history == 0) return;
            int i = newest;
            for (int h = 0; h < history; h++, i = (i + Memory - 1) % Memory)
            {
                _alpha[i] = _rho[i] * Dot(_s[i], d);
                for (int k = 0; k < d.Length; k++) d[k] -= _alpha[i] * _y[i][k];
            }
            double gamma = Dot(_s[newest], _y[newest]) / Math.Max(Dot(_y[newest], _y[newest]), 1e-18);
            for (int k = 0; k < d.Length; k++) d[k] *= gamma;
            i = (newest + Memory - history + 1) % Memory;
            for (int h = 0; h < history; h++, i = (i + 1) % Memory)
            {
                double beta = _rho[i] * Dot(_y[i], d);
                for (int k = 0; k < d.Length; k++) d[k] += (_alpha[i] - beta) * _s[i][k];
            }
        }

        static double MaxAbs(double[] v)
        {
            double m = 0;
            foreach (var d in v) m = Math.Max(m, Math.Abs(d));
            return m;
        }

        // Clamps each atom's displacement so one step cannot fling an atom through its neighbors.
        void TakeStep(double[] x, double[] direction, double step, double[] into)
        {
            for (int i = 0; i < _n; i++)
            {
                double mx = direction[i * 3] * step, my = direction[i * 3 + 1] * step, mz = direction[i * 3 + 2] * step;
                double len = Math.Sqrt(mx * mx + my * my + mz * mz);
                double scale = len > MaxStep ? MaxStep / len : 1;
                into[i * 3] = x[i * 3] + mx * scale;
                into[i * 3 + 1] = x[i * 3 + 1] + my * scale;
                into[i * 3 + 2] = x[i * 3 + 2] + mz * scale;
            }
        }

        // Deterministic symmetry breaking: coincident atoms and collinear neighbors of bent centers have zero
        // gradient, so they would never separate or bend. Tie-breaks depend only on atom order.
        void Seed(double[] x)
        {
            for (int a = 0; a < _n; a++)
                for (int b = a + 1; b < _n; b++)
                    if (Distance(x, a, b) < 0.05)
                    {
                        double t = 0.6 + 0.1 * (b % 5);
                        x[b * 3] += t * Math.Cos(b * 2.399);
                        x[b * 3 + 1] += t * 0.5;
                        x[b * 3 + 2] += t * Math.Sin(b * 2.399);
                    }
            foreach (var angle in _angles)
            {
                if (angle.Linear) continue;
                int c = angle.Center, b = angle.B;
                double ux = x[angle.A * 3] - x[c * 3], uy = x[angle.A * 3 + 1] - x[c * 3 + 1], uz = x[angle.A * 3 + 2] - x[c * 3 + 2];
                double vx = x[b * 3] - x[c * 3], vy = x[b * 3 + 1] - x[c * 3 + 1], vz = x[b * 3 + 2] - x[c * 3 + 2];
                double lu = Math.Sqrt(ux * ux + uy * uy + uz * uz), lv = Math.Sqrt(vx * vx + vy * vy + vz * vz);
                if (lu < 1e-9 || lv < 1e-9 || Math.Abs((ux * vx + uy * vy + uz * vz) / (lu * lv)) < 0.995) continue;
                // Rotate b about the center by 30 degrees in a plane fixed by the least-aligned world axis.
                double px, py, pz;
                if (Math.Abs(ux) <= Math.Abs(uy) && Math.Abs(ux) <= Math.Abs(uz)) { px = 0; py = -uz; pz = uy; }
                else if (Math.Abs(uy) <= Math.Abs(uz)) { px = uz; py = 0; pz = -ux; }
                else { px = -uy; py = ux; pz = 0; }
                double lp = Math.Sqrt(px * px + py * py + pz * pz);
                double s = Math.Sin(Math.PI / 6) * lv / lp, k = Math.Cos(Math.PI / 6);
                x[b * 3] = x[c * 3] + vx * k + px * s;
                x[b * 3 + 1] = x[c * 3 + 1] + vy * k + py * s;
                x[b * 3 + 2] = x[c * 3 + 2] + vz * k + pz * s;
            }
            // A center whose three first neighbors lie in its plane sits on the planar saddle of a pyramid or
            // tetrahedron; lift it out of that plane along the deterministic normal.
            foreach (var c in _pyramidal)
            {
                int a = _first[c].Item1 * 3, b = _first[c].Item2 * 3, d = _first[c].Item3 * 3, o = c * 3;
                double ux = x[b] - x[a], uy = x[b + 1] - x[a + 1], uz = x[b + 2] - x[a + 2];
                double vx = x[d] - x[a], vy = x[d + 1] - x[a + 1], vz = x[d + 2] - x[a + 2];
                double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
                double ln = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                if (ln < 1e-9) continue;
                nx /= ln; ny /= ln; nz /= ln;
                double h = (x[o] - x[a]) * nx + (x[o + 1] - x[a + 1]) * ny + (x[o + 2] - x[a + 2]) * nz;
                if (Math.Abs(h) > 0.05) continue;
                double lift = 0.3 - h;
                x[o] += nx * lift; x[o + 1] += ny * lift; x[o + 2] += nz * lift;
            }
            // A specified configuration that starts inverted (e.g. right after a mirror edit) is flipped once here,
            // so the one-sided stereo terms only have to hold it rather than drag it through a flat saddle.
            foreach (var t in _chiralTerms)
            {
                if (ChiralValue(x, t) * t.Sign > 0) continue;
                if (t.Alkene) { HalfTurn(x, t); continue; }
                // Reflect the center and its fourth branch through the plane of the three references.
                int a = t.A * 3, c = t.C * 3, d = t.D * 3, o = t.B * 3;
                double ux = x[c] - x[a], uy = x[c + 1] - x[a + 1], uz = x[c + 2] - x[a + 2];
                double vx = x[d] - x[a], vy = x[d + 1] - x[a + 1], vz = x[d + 2] - x[a + 2];
                double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
                double ln = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                if (ln < 1e-9) continue;
                nx /= ln; ny /= ln; nz /= ln;
                // A center (nearly) on the plane is first moved off it with its branch.
                double h = (x[o] - x[a]) * nx + (x[o + 1] - x[a + 1]) * ny + (x[o + 2] - x[a + 2]) * nz;
                if (Math.Abs(h) < 0.05)
                {
                    foreach (var i in t.Flip) { x[i * 3] += 0.3 * nx; x[i * 3 + 1] += 0.3 * ny; x[i * 3 + 2] += 0.3 * nz; }
                    if (ChiralValue(x, t) * t.Sign > 0) continue;
                }
                foreach (var i in t.Flip)
                {
                    int k = i * 3;
                    double hi = (x[k] - x[a]) * nx + (x[k + 1] - x[a + 1]) * ny + (x[k + 2] - x[a + 2]) * nz;
                    x[k] -= 2 * hi * nx; x[k + 1] -= 2 * hi * ny; x[k + 2] -= 2 * hi * nz;
                }
            }
        }

        // Matches each template center's neighbors to its ideal slots: every choice of two slots for the first two
        // neighbors fixes a rotation; the others take the free slot nearest them; the best total alignment wins.
        void AssignTemplates(double[] x)
        {
            foreach (var t in _templates)
            {
                int n = t.Neighbors.Length;
                var u = new Vec3[n];
                for (int i = 0; i < n; i++)
                {
                    int a = t.Neighbors[i] * 3, c = t.Center * 3;
                    u[i] = UnitOr(new Vec3(x[a] - x[c], x[a + 1] - x[c + 1], x[a + 2] - x[c + 2]), new Vec3(Math.Cos(i), Math.Sin(i), 0.3));
                }
                int[] best = null;
                double bestScore = double.NegativeInfinity;
                Vec3 be1 = default, be2 = default, be3 = default, bf1 = default, bf2 = default, bf3 = default;
                var assign = new int[n];
                var used = new bool[n];
                for (int s0 = 0; s0 < n; s0++)
                    for (int s1 = 0; s1 < n; s1++)
                    {
                        if (s1 == s0) continue;
                        Frame(t.Slots[s0], t.Slots[s1], out var e1, out var e2, out var e3);
                        Frame(u[0], u[1], out var f1, out var f2, out var f3);
                        Array.Clear(used, 0, n);
                        assign[0] = s0; assign[1] = s1; used[s0] = used[s1] = true;
                        double score = 0;
                        for (int i = 0; i < n; i++)
                        {
                            if (i >= 2)
                            {
                                int pick = -1;
                                double near = double.NegativeInfinity;
                                for (int k = 0; k < n; k++)
                                {
                                    if (used[k]) continue;
                                    double d = Dot3(Rotate(t.Slots[k], e1, e2, e3, f1, f2, f3), u[i]);
                                    if (d > near) { near = d; pick = k; }
                                }
                                assign[i] = pick;
                                used[pick] = true;
                            }
                            score += Dot3(Rotate(t.Slots[assign[i]], e1, e2, e3, f1, f2, f3), u[i]);
                        }
                        if (score > bestScore)
                        {
                            bestScore = score;
                            best = (int[])assign.Clone();
                            be1 = e1; be2 = e2; be3 = e3; bf1 = f1; bf2 = f2; bf3 = f3;
                        }
                    }
                // A neighbor far from its matched slot (more than 60 degrees) starts on it: the trans term has no slope
                // when two neighbors point the same way, so they would never separate.
                for (int i = 0; i < n; i++)
                {
                    var slot = Rotate(t.Slots[best[i]], be1, be2, be3, bf1, bf2, bf3);
                    if (Dot3(slot, u[i]) > 0.5) continue;
                    int a = t.Neighbors[i] * 3, c = t.Center * 3;
                    double dx = x[a] - x[c], dy = x[a + 1] - x[c + 1], dz = x[a + 2] - x[c + 2];
                    double length = Math.Max(0.5, Math.Sqrt(dx * dx + dy * dy + dz * dz));
                    x[a] = x[c] + slot.X * length; x[a + 1] = x[c + 1] + slot.Y * length; x[a + 2] = x[c + 2] + slot.Z * length;
                }
                int term = 0;
                for (int i = 0; i < n; i++)
                    for (int j = i + 1; j < n; j++)
                    {
                        double cos = Dot3(t.Slots[best[i]], t.Slots[best[j]]);
                        int k = t.Terms[term++];
                        _angleTerms[k].Cos = cos;
                        _angleTerms[k].Linear = cos < -0.999;
                    }
            }
        }

        static double Dot3(Vec3 a, Vec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        static Vec3 UnitOr(Vec3 a, Vec3 fallback)
        {
            double l = Math.Sqrt(Dot3(a, a));
            return l < 1e-9 ? fallback : new Vec3(a.X / l, a.Y / l, a.Z / l);
        }

        static Vec3 Cross3(Vec3 a, Vec3 b) => new Vec3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

        // Orthonormal frame from two directions (the second made perpendicular; any perpendicular when parallel).
        static void Frame(Vec3 a, Vec3 b, out Vec3 e1, out Vec3 e2, out Vec3 e3)
        {
            e1 = UnitOr(a, new Vec3(1, 0, 0));
            double along = Dot3(b, e1);
            var perp = new Vec3(b.X - along * e1.X, b.Y - along * e1.Y, b.Z - along * e1.Z);
            if (Dot3(perp, perp) < 1e-8)
                perp = Math.Abs(e1.X) < 0.9 ? Cross3(e1, new Vec3(1, 0, 0)) : Cross3(e1, new Vec3(0, 1, 0));
            e2 = UnitOr(perp, new Vec3(0, 1, 0));
            e3 = Cross3(e1, e2);
        }

        static Vec3 Rotate(Vec3 s, Vec3 e1, Vec3 e2, Vec3 e3, Vec3 f1, Vec3 f2, Vec3 f3)
        {
            double a = Dot3(s, e1), b = Dot3(s, e2), c = Dot3(s, e3);
            return new Vec3(a * f1.X + b * f2.X + c * f3.X, a * f1.Y + b * f2.Y + c * f3.Y, a * f1.Z + b * f2.Z + c * f3.Z);
        }

        // Tetrahedral: (a-X).((c-X)x(d-X)) with X = B. Alkene: (a-B).(d-C). Unnormalized.
        static double ChiralValue(double[] x, Chiral t)
        {
            int a = t.A * 3, b = t.B * 3, c = t.C * 3, d = t.D * 3;
            if (t.Alkene)
                return (x[a] - x[b]) * (x[d] - x[c]) + (x[a + 1] - x[b + 1]) * (x[d + 1] - x[c + 1]) + (x[a + 2] - x[b + 2]) * (x[d + 2] - x[c + 2]);
            double ux = x[a] - x[b], uy = x[a + 1] - x[b + 1], uz = x[a + 2] - x[b + 2];
            double vx = x[c] - x[b], vy = x[c + 1] - x[b + 1], vz = x[c + 2] - x[b + 2];
            double wx = x[d] - x[b], wy = x[d + 1] - x[b + 1], wz = x[d + 2] - x[b + 2];
            return ux * (vy * wz - vz * wy) + uy * (vz * wx - vx * wz) + uz * (vx * wy - vy * wx);
        }

        // Alkene start in the wrong configuration: turn C's substituent branches half a turn about the B=C axis.
        static void HalfTurn(double[] x, Chiral t)
        {
            int b = t.B * 3, c = t.C * 3;
            double ax = x[c] - x[b], ay = x[c + 1] - x[b + 1], az = x[c + 2] - x[b + 2];
            double la = Math.Sqrt(ax * ax + ay * ay + az * az);
            if (la < 1e-9) return;
            ax /= la; ay /= la; az /= la;
            foreach (var i in t.Flip)
            {
                int k = i * 3;
                double px = x[k] - x[c], py = x[k + 1] - x[c + 1], pz = x[k + 2] - x[c + 2];
                double along = px * ax + py * ay + pz * az;
                x[k] = x[c] + 2 * along * ax - px;
                x[k + 1] = x[c + 1] + 2 * along * ay - py;
                x[k + 2] = x[c + 2] + 2 * along * az - pz;
            }
        }

        static double Distance(double[] x, int a, int b)
        {
            double dx = x[a * 3] - x[b * 3], dy = x[a * 3 + 1] - x[b * 3 + 1], dz = x[a * 3 + 2] - x[b * 3 + 2];
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        // Normalized objective: sum of w*((d-d0)/d0)^2 per link, w*(cos-cos0)^2 per bent angle,
        // w*(1+cos) per linear angle (keeps a nonzero restoring slope near 180 degrees),
        // w*(V/(l1 l2 l3))^2 per double-bond substituent pair (V the a-B, B-C, C-d triple product, l the target
        // lengths: no division by a vanishing cross product near linear), and w*((d0-d)/d0)^2 for overlapping
        // non-neighbors.
        double Evaluate(double[] x, double[] g)
        {
            Array.Clear(g, 0, g.Length);
            double e = 0;
            for (int i = 0; i < _bondTerms.Length; i++) e += Stretch(x, g, ref _bondTerms[i], BondWeight, onlyWhenShort: false);
            for (int i = 0; i < _overlapTerms.Length; i++) e += Stretch(x, g, ref _overlapTerms[i], OverlapWeight, onlyWhenShort: true);
            for (int i = 0; i < _angleTerms.Length; i++)
            {
                var angle = _angleTerms[i];
                int c = angle.Center * 3, a = angle.A * 3, b = angle.B * 3;
                double ux = x[a] - x[c], uy = x[a + 1] - x[c + 1], uz = x[a + 2] - x[c + 2];
                double vx = x[b] - x[c], vy = x[b + 1] - x[c + 1], vz = x[b + 2] - x[c + 2];
                double lu = Math.Sqrt(ux * ux + uy * uy + uz * uz), lv = Math.Sqrt(vx * vx + vy * vy + vz * vz);
                if (lu < 1e-9 || lv < 1e-9) continue;
                double cos = (ux * vx + uy * vy + uz * vz) / (lu * lv);
                double dE;
                if (angle.Linear) { e += LinearWeight * (1 + cos); dE = LinearWeight; }
                else
                {
                    double r = cos - angle.Cos;
                    e += AngleWeight * r * r;
                    dE = 2 * AngleWeight * r;
                }
                // d cos/d a = v/(|u||v|) - cos u/|u|^2 ; d cos/d b symmetric ; center gets the negated sum.
                double inv = 1 / (lu * lv), cu = cos / (lu * lu), cv = cos / (lv * lv);
                double gax = dE * (vx * inv - ux * cu), gay = dE * (vy * inv - uy * cu), gaz = dE * (vz * inv - uz * cu);
                double gbx = dE * (ux * inv - vx * cv), gby = dE * (uy * inv - vy * cv), gbz = dE * (uz * inv - vz * cv);
                g[a] += gax; g[a + 1] += gay; g[a + 2] += gaz;
                g[b] += gbx; g[b + 1] += gby; g[b + 2] += gbz;
                g[c] -= gax + gbx; g[c + 1] -= gay + gby; g[c + 2] -= gaz + gbz;
            }
            for (int i = 0; i < _planarTerms.Length; i++)
            {
                var t = _planarTerms[i];
                int a = t.A * 3, b = t.B * 3, c = t.C * 3, d = t.D * 3;
                double ux = x[a] - x[b], uy = x[a + 1] - x[b + 1], uz = x[a + 2] - x[b + 2];
                double vx = x[c] - x[b], vy = x[c + 1] - x[b + 1], vz = x[c + 2] - x[b + 2];
                double wx = x[d] - x[c], wy = x[d + 1] - x[c + 1], wz = x[d + 2] - x[c + 2];
                // V = u . (v x w); dV/du = v x w, dV/dv = w x u, dV/dw = u x v.
                double vwx = vy * wz - vz * wy, vwy = vz * wx - vx * wz, vwz = vx * wy - vy * wx;
                double wux = wy * uz - wz * uy, wuy = wz * ux - wx * uz, wuz = wx * uy - wy * ux;
                double uvx = uy * vz - uz * vy, uvy = uz * vx - ux * vz, uvz = ux * vy - uy * vx;
                double r = (ux * vwx + uy * vwy + uz * vwz) * t.Scale;
                e += PlanarWeight * r * r;
                double k = 2 * PlanarWeight * r * t.Scale;
                g[a] += k * vwx; g[a + 1] += k * vwy; g[a + 2] += k * vwz;
                g[b] -= k * (vwx + wux); g[b + 1] -= k * (vwy + wuy); g[b + 2] -= k * (vwz + wuz);
                g[c] += k * (wux - uvx); g[c + 1] += k * (wuy - uvy); g[c + 2] += k * (wuz - uvz);
                g[d] += k * uvx; g[d + 1] += k * uvy; g[d + 2] += k * uvz;
            }
            for (int i = 0; i < _chiralTerms.Length; i++)
            {
                var t = _chiralTerms[i];
                double r = t.Sign * ChiralValue(x, t) * t.Scale;
                double margin = t.Alkene ? CisTransMargin : ChiralMargin;
                if (r >= margin) continue;
                e += StereoWeight * (margin - r) * (margin - r);
                double k = -2 * StereoWeight * (margin - r) * t.Sign * t.Scale;
                int a = t.A * 3, b = t.B * 3, c = t.C * 3, d = t.D * 3;
                if (t.Alkene)
                {
                    // d/da = (d-C), d/dd = (a-B); B and C take the negatives.
                    for (int m = 0; m < 3; m++)
                    {
                        double u = x[a + m] - x[b + m], w = x[d + m] - x[c + m];
                        g[a + m] += k * w; g[b + m] -= k * w;
                        g[d + m] += k * u; g[c + m] -= k * u;
                    }
                    continue;
                }
                double ux = x[a] - x[b], uy = x[a + 1] - x[b + 1], uz = x[a + 2] - x[b + 2];
                double vx = x[c] - x[b], vy = x[c + 1] - x[b + 1], vz = x[c + 2] - x[b + 2];
                double wx = x[d] - x[b], wy = x[d + 1] - x[b + 1], wz = x[d + 2] - x[b + 2];
                double vwx = vy * wz - vz * wy, vwy = vz * wx - vx * wz, vwz = vx * wy - vy * wx;
                double wux = wy * uz - wz * uy, wuy = wz * ux - wx * uz, wuz = wx * uy - wy * ux;
                double uvx = uy * vz - uz * vy, uvy = uz * vx - ux * vz, uvz = ux * vy - uy * vx;
                g[a] += k * vwx; g[a + 1] += k * vwy; g[a + 2] += k * vwz;
                g[c] += k * wux; g[c + 1] += k * wuy; g[c + 2] += k * wuz;
                g[d] += k * uvx; g[d + 1] += k * uvy; g[d + 2] += k * uvz;
                g[b] -= k * (vwx + wux + uvx); g[b + 1] -= k * (vwy + wuy + uvy); g[b + 2] -= k * (vwz + wuz + uvz);
            }
            return e;
        }

        static double Stretch(double[] x, double[] g, ref Pair p, double weight, bool onlyWhenShort)
        {
            int a = p.A * 3, b = p.B * 3;
            double dx = x[a] - x[b], dy = x[a + 1] - x[b + 1], dz = x[a + 2] - x[b + 2];
            double d = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (onlyWhenShort && d >= p.Target) return 0;
            if (d < 1e-9) return weight;
            double r = (d - p.Target) / p.Target;
            double k = 2 * weight * r / (p.Target * d);
            g[a] += k * dx; g[a + 1] += k * dy; g[a + 2] += k * dz;
            g[b] -= k * dx; g[b + 1] -= k * dy; g[b + 2] -= k * dz;
            return weight * r * r;
        }
    }
}
