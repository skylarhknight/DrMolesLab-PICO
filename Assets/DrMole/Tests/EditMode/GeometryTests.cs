using System;
using System.Collections.Generic;
using System.Diagnostics;
using DrMole.Content;
using DrMole.Domain;
using NUnit.Framework;

namespace DrMole.Tests
{
    // CHEMISTRY G2: geometry comes from local states and environment parameters only. No catalog is constructed
    // in these tests; every structure is built directly, so recognition cannot influence a target.
    public class GeometrySolverTests
    {
        // The bundled parameter file alone, parsed without the compound catalog.
        static readonly GeometryParameters P = ContentLoader.ParseGeometry(
            UnityEngine.Resources.Load<UnityEngine.TextAsset>(ContentLoader.GeometryPath).text);
        static readonly double Tetrahedral = Math.Acos(-1.0 / 3.0) * 180 / Math.PI;

        static MolecularGraph Graph(Atom[] atoms, params Bond[] bonds) => new MolecularGraph(atoms, bonds);
        static Atom A(string id, Element e, int charge = 0) => new Atom(id, e, charge);
        static Bond B(string a, string b, int order = 1) => new Bond(a + b, a, b, order);

        static Dictionary<string, Vec3> Start(MolecularGraph g, Func<int, Vec3> at)
        {
            var p = new Dictionary<string, Vec3>();
            for (int i = 0; i < g.Atoms.Count; i++) p[g.Atoms[i].Id] = at(i);
            return p;
        }

        static Dictionary<string, Vec3> Relax(MolecularGraph g, Func<int, Vec3> at, out GeometryResult result)
        {
            var p = Start(g, at);
            result = new GeometrySolver(g, P).Relax(p);
            return p;
        }

        static double Distance(Dictionary<string, Vec3> p, string a, string b)
        {
            var u = p[a]; var v = p[b];
            return Math.Sqrt((u.X - v.X) * (u.X - v.X) + (u.Y - v.Y) * (u.Y - v.Y) + (u.Z - v.Z) * (u.Z - v.Z));
        }

        static double Angle(Dictionary<string, Vec3> p, string center, string a, string b)
        {
            var c = p[center]; var u = p[a]; var v = p[b];
            double ux = u.X - c.X, uy = u.Y - c.Y, uz = u.Z - c.Z, vx = v.X - c.X, vy = v.Y - c.Y, vz = v.Z - c.Z;
            double cos = (ux * vx + uy * vy + uz * vz) / Math.Sqrt((ux * ux + uy * uy + uz * uz) * (vx * vx + vy * vy + vz * vz));
            return Math.Acos(Math.Max(-1, Math.Min(1, cos))) * 180 / Math.PI;
        }

        static Func<int, Vec3> Line(double spacing = 0.93) => i => new Vec3(i * spacing, 0, 0);

        [Test]
        public void Water_BendsFromCollinearJoin()
        {
            var g = Graph(new[] { A("H1", Element.H), A("O", Element.O), A("H2", Element.H) }, B("O", "H1"), B("O", "H2"));
            var p = Relax(g, Line(), out var r);
            Assert.AreEqual(GeometryStatus.Converged, r.Status);
            Assert.AreEqual(GeometrySupport.Supported, r.Support);
            // AX2E2: ideal tetrahedral domain angle, not the measured 104.5 degrees (that stays a catalog reference).
            Assert.AreEqual(Tetrahedral, Angle(p, "O", "H1", "H2"), 0.5);
            Assert.AreEqual(0.95, Distance(p, "O", "H1"), 0.005);
        }

        [Test]
        public void Ammonia_LeavesPlanarStart_AsPyramid()
        {
            var g = Graph(new[] { A("N", Element.N), A("a", Element.H), A("b", Element.H), A("c", Element.H) },
                B("N", "a"), B("N", "b"), B("N", "c"));
            var p = Relax(g, i => i == 0 ? new Vec3(0, 0, 0) : new Vec3(Math.Cos(i * 2.1), Math.Sin(i * 2.1), 0), out var r);
            Assert.AreEqual(GeometryStatus.Converged, r.Status);
            foreach (var (x, y) in new[] { ("a", "b"), ("b", "c"), ("a", "c") })
                Assert.AreEqual(Tetrahedral, Angle(p, "N", x, y), 0.5);
        }

        [Test]
        public void SaturatedCarbon_IsTetrahedral()
        {
            var g = Graph(new[] { A("C", Element.C), A("a", Element.H), A("b", Element.H), A("c", Element.H), A("d", Element.H) },
                B("C", "a"), B("C", "b"), B("C", "c"), B("C", "d"));
            var p = Relax(g, i => i == 0 ? new Vec3(0, 0, 0) : new Vec3(Math.Cos(i * 1.5), Math.Sin(i * 1.5), 0.01 * i), out _);
            foreach (var (x, y) in new[] { ("a", "b"), ("a", "c"), ("a", "d"), ("b", "c"), ("b", "d"), ("c", "d") })
                Assert.AreEqual(Tetrahedral, Angle(p, "C", x, y), 0.5);
            Assert.AreEqual(1.07, Distance(p, "C", "a"), 0.005);
        }

        [Test]
        public void MultipleBonds_GiveLinearAndTrigonalCenters()
        {
            var co2 = Graph(new[] { A("O1", Element.O), A("C", Element.C), A("O2", Element.O) }, B("C", "O1", 2), B("C", "O2", 2));
            var p = Relax(co2, i => new Vec3(i, i == 1 ? 0.4 : 0, 0), out _);
            Assert.Greater(Angle(p, "C", "O1", "O2"), 179.0);
            Assert.AreEqual(1.24, Distance(p, "C", "O1"), 0.005, "double-bond radii, not single");

            var hcn = Graph(new[] { A("H", Element.H), A("C", Element.C), A("N", Element.N) }, B("C", "H"), B("C", "N", 3));
            p = Relax(hcn, i => new Vec3(i, i * i * 0.3, 0), out _);
            Assert.Greater(Angle(p, "C", "H", "N"), 179.0);

            var ethylene = Graph(new[] { A("C1", Element.C), A("C2", Element.C), A("H1", Element.H), A("H2", Element.H),
                A("H3", Element.H), A("H4", Element.H) }, B("C1", "C2", 2), B("C1", "H1"), B("C1", "H2"), B("C2", "H3"), B("C2", "H4"));
            p = Relax(ethylene, i => new Vec3(i * 0.7, (i % 3) * 0.4, (i % 2) * 0.3), out _);
            Assert.AreEqual(120, Angle(p, "C1", "H1", "H2"), 0.5);
            Assert.AreEqual(120, Angle(p, "C2", "H3", "H4"), 0.5);
            Assert.AreEqual(120, Angle(p, "C1", "C2", "H1"), 0.5);
        }

        [Test]
        public void ElectronDeficientBoron_IsTrigonalPlanar()
        {
            var g = Graph(new[] { A("B", Element.B), A("a", Element.F), A("b", Element.F), A("c", Element.F) },
                B("B", "a"), B("B", "b"), B("B", "c"));
            var p = Relax(g, i => i == 0 ? new Vec3(0, 0, 0.3) : new Vec3(Math.Cos(i * 1.9), Math.Sin(i * 1.9), 0), out _);
            Assert.AreEqual(120, Angle(p, "B", "a", "b"), 0.5);
            Assert.AreEqual(360, Angle(p, "B", "a", "b") + Angle(p, "B", "b", "c") + Angle(p, "B", "a", "c"), 0.5);
        }

        [Test]
        public void PartialSite_GetsProvisionalShape_WithoutInventedLonePairs()
        {
            // CH2 with two open units: provisionally four domains; nothing is added and no lone pair is claimed.
            var g = Graph(new[] { A("C", Element.C), A("a", Element.H), A("b", Element.H) }, B("C", "a"), B("C", "b"));
            var p = Relax(g, Line(), out var r);
            Assert.AreEqual(GeometrySupport.Approximate, r.Support);
            Assert.AreEqual(-1, ChemistryAnalysis.Analyze(g).Atom("C").LonePairs);
            Assert.AreEqual(Tetrahedral, Angle(p, "C", "a", "b"), 0.5);
            Assert.AreEqual(3, p.Count, "the solver never adds atoms");
        }

        [Test]
        public void UnnamedStructure_RelaxesWithoutCatalog()
        {
            // CH3-NH-O-CH2-C#N: an arbitrary valid graph; no catalog exists in this test.
            var atoms = new List<Atom> { A("C1", Element.C), A("N", Element.N), A("O", Element.O), A("C2", Element.C),
                A("C3", Element.C), A("N2", Element.N) };
            var bonds = new List<Bond> { B("C1", "N"), B("N", "O"), B("O", "C2"), B("C2", "C3"), B("C3", "N2", 3) };
            int h = 0;
            foreach (var (center, count) in new[] { ("C1", 3), ("N", 1), ("C2", 2) })
                for (int k = 0; k < count; k++) { atoms.Add(A("H" + h, Element.H)); bonds.Add(B(center, "H" + h)); h++; }
            var g = Graph(atoms.ToArray(), bonds.ToArray());
            var rng = new Random(7);
            var p = Relax(g, _ => new Vec3(rng.NextDouble() * 3, rng.NextDouble() * 3, rng.NextDouble() * 3), out var r);
            Assert.AreEqual(GeometryStatus.Converged, r.Status);
            Assert.IsTrue(ChemistryAnalysis.Analyze(g).Complete);
            foreach (var bond in g.Bonds)
            {
                var ea = g.FindAtom(bond.AtomA).Element;
                var eb = g.FindAtom(bond.AtomB).Element;
                Assert.AreEqual(P.BondLength(ea, eb, bond.Order), Distance(p, bond.AtomA, bond.AtomB), 0.01, bond.Id);
            }
            Assert.Greater(Angle(p, "C3", "C2", "N2"), 179.0);
            Assert.AreEqual(Tetrahedral, Angle(p, "N", "C1", "O"), 1.0);
            AssertNoOverlaps(g, p);
        }

        static void AssertNoOverlaps(MolecularGraph g, Dictionary<string, Vec3> p)
        {
            for (int i = 0; i < g.Atoms.Count; i++)
                for (int j = i + 1; j < g.Atoms.Count; j++)
                    Assert.Greater(Distance(p, g.Atoms[i].Id, g.Atoms[j].Id), 0.8, $"{g.Atoms[i].Id}-{g.Atoms[j].Id}");
        }

        [Test]
        public void IonicAssociations_UseAssemblyLayout_NotCovalentTerms()
        {
            var nacl = Graph(new[] { A("Na", Element.Na, 1), A("Cl", Element.Cl, -1) }, Bond.Association("x", "Na", "Cl"));
            var p = Relax(nacl, Line(0.5), out var r);
            Assert.AreEqual(GeometrySupport.Approximate, r.Support);
            Assert.AreEqual(P.AssociationLength, Distance(p, "Na", "Cl"), 1e-3);

            var mgcl2 = Graph(new[] { A("a", Element.Cl, -1), A("Mg", Element.Mg, 2), A("b", Element.Cl, -1) },
                Bond.Association("x", "Mg", "a"), Bond.Association("y", "Mg", "b"));
            p = Relax(mgcl2, i => new Vec3(i * 0.9, i == 1 ? 0.2 : 0, 0), out _);
            Assert.GreaterOrEqual(Distance(p, "a", "b"), P.OverlapDistance(Element.Cl, Element.Cl) - 1e-3,
                "anions spread apart by overlap only; no covalent angle is imposed on an ionic center");
        }

        [Test]
        public void UnsupportedState_KeepsFinitePose()
        {
            // Legacy partial assembly: Mg+ is not a listed state. The pose stays finite and the status says why.
            var g = Graph(new[] { A("Mg", Element.Mg, 1), A("Cl", Element.Cl, -1) }, Bond.Association("x", "Mg", "Cl"));
            var p = Relax(g, Line(), out var r);
            Assert.AreEqual(GeometrySupport.Unsupported, r.Support);
            Assert.IsNotEmpty(r.Reasons);
            foreach (var v in p.Values) Assert.IsFalse(double.IsNaN(v.X + v.Y + v.Z) || double.IsInfinity(v.X + v.Y + v.Z));
        }

        [Test]
        public void Relaxation_IsDeterministic_AndSlicingMatchesOneShot()
        {
            var g = Alkane(6);
            var rng = new Random(3);
            var start = Start(g, _ => new Vec3(rng.NextDouble() * 4, rng.NextDouble() * 2, rng.NextDouble() * 2));
            var once = new Dictionary<string, Vec3>(start);
            var again = new Dictionary<string, Vec3>(start);
            new GeometrySolver(g, P).Relax(once);
            new GeometrySolver(g, P).Relax(again);
            var sliced = new Dictionary<string, Vec3>(start);
            var solver = new GeometrySolver(g, P);
            solver.Start(sliced);
            while (!solver.Step(3)) { }
            solver.Read(sliced);
            foreach (var id in start.Keys)
            {
                Assert.AreEqual(once[id].X, again[id].X, 0);
                Assert.AreEqual(once[id].X, sliced[id].X, 1e-12);
                Assert.AreEqual(once[id].Z, sliced[id].Z, 1e-12);
            }
        }

        [Test]
        public void Anchor_StaysPut_OtherwiseCentroidIsPreserved()
        {
            var g = Graph(new[] { A("O", Element.O), A("H1", Element.H), A("H2", Element.H) }, B("O", "H1"), B("O", "H2"));
            var p = Start(g, i => new Vec3(i * 2.0, 1, 0));
            new GeometrySolver(g, P).Relax(p, anchorId: "H2");
            Assert.AreEqual(4.0, p["H2"].X, 1e-9);
            Assert.AreEqual(1.0, p["H2"].Y, 1e-9);

            p = Start(g, i => new Vec3(i * 2.0, 1, 0));
            new GeometrySolver(g, P).Relax(p);
            double cx = 0, cy = 0;
            foreach (var v in p.Values) { cx += v.X / 3; cy += v.Y / 3; }
            Assert.AreEqual(2.0, cx, 1e-9);
            Assert.AreEqual(1.0, cy, 1e-9);
        }

        [Test]
        public void Gradient_MatchesFiniteDifferences()
        {
            // Covers stretch, bent and linear angle, ionic association and overlap terms.
            AssertGradient(Graph(new[] { A("O", Element.O), A("H1", Element.H), A("C", Element.C), A("N", Element.N),
                A("Na", Element.Na, 1), A("Cl", Element.Cl, -1), A("F", Element.F) },
                B("O", "H1"), B("O", "C"), B("C", "N", 3), Bond.Association("x", "Na", "Cl"), B("C", "F")), 11);
            // Double-bond planarity and small-ring angle terms.
            AssertGradient(Graph(new[] { A("C1", Element.C), A("C2", Element.C), A("H1", Element.H), A("H2", Element.H),
                A("O", Element.O), A("H3", Element.H) }, B("C1", "C2", 2), B("C1", "H1"), B("C1", "H2"), B("C2", "O"),
                B("C2", "H3")), 13);
            AssertGradient(Ring(3, Element.C, 2), 17);
        }

        static void AssertGradient(MolecularGraph g, int seed)
        {
            var rng = new Random(seed);
            var p = Start(g, _ => new Vec3(rng.NextDouble() * 1.5, rng.NextDouble() * 1.5, rng.NextDouble() * 1.5));
            var solver = new GeometrySolver(g, P);
            var grad = solver.Gradient(p);
            const double h = 1e-6;
            for (int i = 0; i < g.Atoms.Count; i++)
            {
                var id = solver.AtomIds[i];
                for (int axis = 0; axis < 3; axis++)
                {
                    var plus = new Dictionary<string, Vec3>(p) { [id] = Shift(p[id], axis, h) };
                    var minus = new Dictionary<string, Vec3>(p) { [id] = Shift(p[id], axis, -h) };
                    double numeric = (solver.Score(plus) - solver.Score(minus)) / (2 * h);
                    Assert.AreEqual(numeric, grad[i * 3 + axis], 1e-5 * (1 + Math.Abs(numeric)), $"{id} axis {axis}");
                }
            }
        }

        // ---------- G3: double-bond planarity and rings ----------

        // |u . (v x w)| / (|u||v||w|) for a-b-c-d: 0 when the four atoms share a plane.
        static double Twist(Dictionary<string, Vec3> p, string a, string b, string c, string d)
        {
            Vec3 Sub(Vec3 x, Vec3 y) => new Vec3(x.X - y.X, x.Y - y.Y, x.Z - y.Z);
            double Len(Vec3 x) => Math.Sqrt(x.X * x.X + x.Y * x.Y + x.Z * x.Z);
            var u = Sub(p[a], p[b]); var v = Sub(p[c], p[b]); var w = Sub(p[d], p[c]);
            double triple = u.X * (v.Y * w.Z - v.Z * w.Y) + u.Y * (v.Z * w.X - v.X * w.Z) + u.Z * (v.X * w.Y - v.Y * w.X);
            return Math.Abs(triple) / (Len(u) * Len(v) * Len(w));
        }

        [Test]
        public void DoubleBond_UntwistsIntoOnePlane()
        {
            var g = Graph(new[] { A("C1", Element.C), A("C2", Element.C), A("H1", Element.H), A("H2", Element.H),
                A("H3", Element.H), A("H4", Element.H) }, B("C1", "C2", 2), B("C1", "H1"), B("C1", "H2"), B("C2", "H3"), B("C2", "H4"));
            // C1's hydrogens in the xy plane, C2's rotated 70 degrees about the C=C axis.
            double t = 70 * Math.PI / 180;
            var start = new[] { new Vec3(0, 0, 0), new Vec3(1.34, 0, 0), new Vec3(-0.55, 0.93, 0), new Vec3(-0.55, -0.93, 0),
                new Vec3(1.89, 0.93 * Math.Cos(t), 0.93 * Math.Sin(t)), new Vec3(1.89, -0.93 * Math.Cos(t), -0.93 * Math.Sin(t)) };
            var p = Relax(g, i => start[i], out var r);
            Assert.AreEqual(GeometryStatus.Converged, r.Status);
            foreach (var (a, d) in new[] { ("H1", "H3"), ("H1", "H4"), ("H2", "H3"), ("H2", "H4") })
                Assert.Less(Twist(p, a, "C1", "C2", d), 0.02, $"{a}-C1=C2-{d}");
            Assert.AreEqual(120, Angle(p, "C1", "H1", "H2"), 0.5);
        }

        // 2-butene from a cis or a trans start: both are planar minima, so the isomers stay distinct.
        static Dictionary<string, Vec3> Butene(bool cis, out GeometryResult result)
        {
            var g = Graph(new[] { A("C1", Element.C), A("C2", Element.C), A("C3", Element.C), A("C4", Element.C),
                A("H2", Element.H), A("H3", Element.H), A("a1", Element.H), A("b1", Element.H), A("c1", Element.H),
                A("a4", Element.H), A("b4", Element.H), A("c4", Element.H) },
                B("C1", "C2"), B("C2", "C3", 2), B("C3", "C4"), B("C2", "H2"), B("C3", "H3"),
                B("C1", "a1"), B("C1", "b1"), B("C1", "c1"), B("C4", "a4"), B("C4", "b4"), B("C4", "c4"));
            double s = cis ? 1 : -1;
            var c1 = new Vec3(-0.75, 1.3, 0.1);
            var c4 = new Vec3(2.09, 1.3 * s, -0.1);
            var start = new[] { c1, new Vec3(0, 0, 0), new Vec3(1.34, 0, 0), c4,
                new Vec3(-0.5, -0.9, 0.1), new Vec3(1.84, -0.9 * s, 0.1),
                new Vec3(c1.X - 0.6, c1.Y + 0.4, 0.8), new Vec3(c1.X - 0.6, c1.Y + 0.4, -0.8), new Vec3(c1.X + 0.3, c1.Y + 0.9, 0),
                new Vec3(c4.X + 0.6, c4.Y + 0.4 * s, 0.8), new Vec3(c4.X + 0.6, c4.Y + 0.4 * s, -0.8), new Vec3(c4.X - 0.3, c4.Y + 0.9 * s, 0) };
            return Relax(g, i => start[i], out result);
        }

        [Test]
        public void DoubleBond_KeepsCisAndTransDistinct()
        {
            var cis = Butene(true, out var rc);
            var trans = Butene(false, out var rt);
            Assert.AreEqual(GeometryStatus.Converged, rc.Status);
            Assert.AreEqual(GeometryStatus.Converged, rt.Status);
            Assert.Less(Twist(cis, "C1", "C2", "C3", "C4"), 0.02);
            Assert.Less(Twist(trans, "C1", "C2", "C3", "C4"), 0.02);
            Assert.Less(Distance(cis, "C1", "C4"), 3.4, "cis methyls on one side");
            Assert.Greater(Distance(trans, "C1", "C4"), 3.6, "trans methyls on opposite sides");
        }

        // CnH(2n) ring with `hydrogens` per atom (2 saturated, 1 for a Kekule ring with alternating double bonds).
        static MolecularGraph Ring(int size, Element element, int hydrogens, bool alternate = false)
        {
            var atoms = new List<Atom>();
            var bonds = new List<Bond>();
            for (int i = 0; i < size; i++) atoms.Add(A("R" + i, element));
            for (int i = 0; i < size; i++)
            {
                bonds.Add(B("R" + i, "R" + ((i + 1) % size), alternate && i % 2 == 0 ? 2 : 1));
                for (int k = 0; k < hydrogens; k++)
                {
                    atoms.Add(A("H" + i + k, Element.H));
                    bonds.Add(B("R" + i, "H" + i + k));
                }
            }
            return new MolecularGraph(atoms, bonds);
        }

        // Ring atoms on a puckered circle, substituents pushed outward and alternately up/down.
        static Func<int, Vec3> RingStart(MolecularGraph g, int size, double radius, double pucker)
        {
            return i =>
            {
                var id = g.Atoms[i].Id;
                int ring = id[0] == 'R' ? int.Parse(id.Substring(1)) : id[1] - '0';
                double angle = 2 * Math.PI * ring / size;
                bool sub = id[0] == 'H';
                double r = sub ? radius + 1.0 : radius;
                double z = (ring % 2 == 0 ? pucker : -pucker) + (sub ? (id[2] == '0' ? 0.6 : -0.6) : 0);
                return new Vec3(r * Math.Cos(angle), r * Math.Sin(angle), z);
            };
        }

        [Test]
        public void SaturatedSixRing_HasTetrahedralRingAngles()
        {
            var g = Ring(6, Element.C, 2);
            var p = Relax(g, RingStart(g, 6, 1.5, 0.25), out var r);
            Assert.AreEqual(GeometryStatus.Converged, r.Status);
            Assert.AreEqual(GeometrySupport.Supported, r.Support);
            for (int i = 0; i < 6; i++)
            {
                Assert.AreEqual(Tetrahedral, Angle(p, "R" + i, "R" + ((i + 5) % 6), "R" + ((i + 1) % 6)), 3.0);
                Assert.AreEqual(1.50, Distance(p, "R" + i, "R" + ((i + 1) % 6)), 0.05);
            }
            AssertNoOverlaps(g, p);
        }

        [Test]
        public void KekuleSixRing_IsPlanar()
        {
            var g = Ring(6, Element.C, 1, alternate: true);
            var p = Relax(g, RingStart(g, 6, 1.4, 0.3), out var r);
            Assert.AreEqual(GeometryStatus.Converged, r.Status);
            for (int i = 0; i < 6; i++)
            {
                Assert.AreEqual(120, Angle(p, "R" + i, "R" + ((i + 5) % 6), "R" + ((i + 1) % 6)), 2.0);
                Assert.Less(Twist(p, "R" + i, "R" + ((i + 1) % 6), "R" + ((i + 2) % 6), "R" + ((i + 3) % 6)), 0.03);
                Assert.Less(Twist(p, "H" + i + "0", "R" + i, "R" + ((i + 1) % 6), "R" + ((i + 2) % 6)), 0.03);
            }
        }

        [Test]
        public void ThreeRing_IsApproximate_WithRingAnglesNearSixty()
        {
            // White phosphorus: four P(3 bonds, 1 lone pair) whose ideal domain angle cannot be met in a 3-ring.
            var g = Graph(new[] { A("a", Element.P), A("b", Element.P), A("c", Element.P), A("d", Element.P) },
                B("a", "b"), B("a", "c"), B("a", "d"), B("b", "c"), B("b", "d"), B("c", "d"));
            var p = Relax(g, i => new Vec3(i * 0.8, (i % 2) * 0.6, i == 3 ? 0.9 : 0), out var r);
            Assert.AreEqual(GeometryStatus.Converged, r.Status);
            Assert.AreEqual(GeometrySupport.Approximate, r.Support);
            Assert.IsTrue(new List<string>(r.Reasons).Exists(x => x.Contains("Small ring")));
            foreach (var bond in g.Bonds) Assert.AreEqual(2.22, Distance(p, bond.AtomA, bond.AtomB), 0.05, bond.Id);
            Assert.AreEqual(60, Angle(p, "a", "b", "c"), 2.0);

            var cyclopropane = Ring(3, Element.C, 2);
            p = Relax(cyclopropane, RingStart(cyclopropane, 3, 0.9, 0.1), out r);
            Assert.AreEqual(GeometrySupport.Approximate, r.Support);
            Assert.AreEqual(60, Angle(p, "R0", "R1", "R2"), 2.0);
            AssertNoOverlaps(cyclopropane, p);
        }

        // ---------- Join assistance: free local sites ----------

        static double Between(Vec3 a, Vec3 b) =>
            Math.Acos(Math.Max(-1, Math.Min(1, (a.X * b.X + a.Y * b.Y + a.Z * b.Z)
                / Math.Sqrt((a.X * a.X + a.Y * a.Y + a.Z * a.Z) * (b.X * b.X + b.Y * b.Y + b.Z * b.Z))))) * 180 / Math.PI;

        [Test]
        public void FreeSite_FollowsDomainGeometry_AndHandHint()
        {
            var x = new Vec3(1, 0, 0);
            // One neighbor, tetrahedral: 109.47 degrees away, on the hint's side.
            var site = GeometryParameters.FreeSite(new[] { x }, 4, new Vec3(0, 1, 0));
            Assert.AreEqual(Tetrahedral, Between(site, x), 0.01);
            Assert.Greater(site.Y, 0.9);
            // One neighbor, linear: straight opposite whatever the hint.
            site = GeometryParameters.FreeSite(new[] { x }, 2, new Vec3(0, 1, 0));
            Assert.AreEqual(180, Between(site, x), 0.01);
            // Two trigonal neighbors: the remaining in-plane site.
            var y = new Vec3(Math.Cos(2 * Math.PI / 3), Math.Sin(2 * Math.PI / 3), 0);
            site = GeometryParameters.FreeSite(new[] { x, y }, 3, new Vec3(0, 0, 1));
            Assert.AreEqual(120, Between(site, x), 0.01);
            Assert.AreEqual(120, Between(site, y), 0.01);
            // Two tetrahedral neighbors: one of the two remaining sites, chosen by the hint.
            var t = new Vec3(Math.Cos(Tetrahedral * Math.PI / 180), Math.Sin(Tetrahedral * Math.PI / 180), 0);
            site = GeometryParameters.FreeSite(new[] { x, t }, 4, new Vec3(0, 0, -1));
            Assert.AreEqual(Tetrahedral, Between(site, x), 0.01);
            Assert.AreEqual(Tetrahedral, Between(site, t), 0.01);
            Assert.Less(site.Z, 0);
            // Three tetrahedral neighbors: the last site opposite their sum.
            var last = GeometryParameters.FreeSite(new[] { x, t, site }, 4, new Vec3(0, 1, 0));
            foreach (var n in new[] { x, t, site }) Assert.AreEqual(Tetrahedral, Between(last, n), 0.01);
            // No modeled site (complete center or unknown domains): the hint itself.
            site = GeometryParameters.FreeSite(new[] { x }, 0, new Vec3(0, 2, 0));
            Assert.AreEqual(1, site.Y, 1e-12);
        }

        static Vec3 Shift(Vec3 v, int axis, double d) =>
            axis == 0 ? new Vec3(v.X + d, v.Y, v.Z) : axis == 1 ? new Vec3(v.X, v.Y + d, v.Z) : new Vec3(v.X, v.Y, v.Z + d);

        // CnH2n+2 chain built atom by atom; not a catalog entry.
        static MolecularGraph Alkane(int carbons, string prefix = "")
        {
            var atoms = new List<Atom>();
            var bonds = new List<Bond>();
            int h = 0;
            for (int i = 0; i < carbons; i++)
            {
                atoms.Add(A(prefix + "C" + i, Element.C));
                if (i > 0) bonds.Add(B(prefix + "C" + (i - 1), prefix + "C" + i));
                int count = carbons == 1 ? 4 : i == 0 || i == carbons - 1 ? 3 : 2;
                for (int k = 0; k < count; k++)
                {
                    atoms.Add(A(prefix + "H" + h, Element.H));
                    bonds.Add(B(prefix + "C" + i, prefix + "H" + h));
                    h++;
                }
            }
            return new MolecularGraph(atoms, bonds);
        }

        // Engineering load from CHEMISTRY "Performance": a 62-atom component and 128 atoms across models.
        // Records editor timings; headset timing is a separate device measurement.
        [Test]
        public void Budget_LargeComponentsConvergeWithinIterationLimit()
        {
            var big = Alkane(20);
            Assert.AreEqual(62, big.Atoms.Count);
            var rng = new Random(5);
            var p = Start(big, _ => new Vec3(rng.NextDouble() * 8, rng.NextDouble() * 3, rng.NextDouble() * 3));
            var solver = new GeometrySolver(big, P);
            var watch = Stopwatch.StartNew();
            var r = solver.Relax(p);
            watch.Stop();
            Assert.AreEqual(GeometryStatus.Converged, r.Status);
            Assert.Less(r.Iterations, GeometrySolver.DefaultIterations);
            AssertNoOverlaps(big, p);
            TestContext.WriteLine($"G2 62-atom alkane: {r.Iterations} iterations, {solver.TermCount} terms, " +
                $"{watch.Elapsed.TotalMilliseconds:F1} ms editor wall time");

            // 128 atoms in four models (two C10H22 at 32 atoms each, two more at 32).
            watch.Restart();
            int iterations = 0;
            for (int m = 0; m < 4; m++)
            {
                var g = Alkane(10, "m" + m);
                var q = Start(g, _ => new Vec3(rng.NextDouble() * 5, rng.NextDouble() * 2, rng.NextDouble() * 2));
                var result = new GeometrySolver(g, P).Relax(q);
                Assert.AreEqual(GeometryStatus.Converged, result.Status);
                iterations += result.Iterations;
            }
            watch.Stop();
            TestContext.WriteLine($"G2 128 atoms in 4 models: {iterations} iterations, {watch.Elapsed.TotalMilliseconds:F1} ms editor wall time");

            // A local edit on a relaxed model only needs a few iterations (warm start).
            var relaxed = new Dictionary<string, Vec3>(p);
            var warm = new GeometrySolver(big, P).Relax(relaxed);
            Assert.Less(warm.Iterations, 5);
        }
    }

    // CHEMISTRY "Implementation": geometry parameters load through ContentLoader with units, sources and coverage.
    public class GeometryParameterContentTests
    {
        static string Bundled => UnityEngine.Resources.Load<UnityEngine.TextAsset>(ContentLoader.GeometryPath).text;

        [Test]
        public void Bundled_ParametersLoadWithContent()
        {
            var p = ContentLoader.LoadBundled().Geometry;
            Assert.IsNotNull(p);
            Assert.AreEqual(4, p.Version);
            Assert.AreEqual(0.95, p.BondLength(Element.O, Element.H, 1), 1e-9);
            Assert.AreEqual(1.24, p.BondLength(Element.C, Element.O, 2), 1e-9);
            Assert.AreEqual(1.14, p.BondLength(Element.C, Element.N, 3), 1e-9);
            // Na has no listed triple-bond radius: falls back to its double-bond value.
            Assert.AreEqual(1.60, p.Radius(Element.Na, 3), 1e-9);
            Assert.AreEqual(1.6, p.AssociationLength, 1e-9);
        }

        [Test]
        public void Malformed_ParametersAreRejected()
        {
            Assert.Throws<ContentException>(() => ContentLoader.ParseGeometry(Bundled.Replace("\"radiusUnit\": \"pm\"", "\"radiusUnit\": \"A\"")));
            Assert.Throws<ContentException>(() => ContentLoader.ParseGeometry(Bundled.Replace("\"schemaVersion\": 1", "\"schemaVersion\": 2")));
            Assert.Throws<ContentException>(() => ContentLoader.ParseGeometry(Bundled.Replace("\"radiusSourceRef\": \"C09\"", "\"radiusSourceRef\": \"\"")));
            // A duplicate key (two O rows) and a missing element (no Al row).
            Assert.Throws<ContentException>(() => ContentLoader.ParseGeometry(Bundled.Replace("\"symbol\": \"N\"", "\"symbol\": \"O\"")));
            Assert.Throws<ContentException>(() => ContentLoader.ParseGeometry(
                System.Text.RegularExpressions.Regex.Replace(Bundled, @",\s*\{\s*""symbol"": ""Al""[^}]*\}", "")));
            Assert.Throws<ContentException>(() => ContentLoader.ParseGeometry(Bundled.Replace("\"singleBond\": 32", "\"singleBond\": 0")));
        }
    }
}