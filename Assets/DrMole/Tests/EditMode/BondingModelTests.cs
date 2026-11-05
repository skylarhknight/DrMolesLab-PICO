using System.Collections.Generic;
using System.Linq;
using DrMole.Application;
using DrMole.Content;
using DrMole.Domain;
using NUnit.Framework;

namespace DrMole.Tests
{
    // Whole-table bonding: expanded octets with electronegative ligands (C06, C17), noble-gas compounds (C16),
    // coordinate bonds to Lewis acids and transition-metal ions (C06, C14), shapes past four domains (C01, C14) and
    // names from the naming rules (C14, C15).
    public class BondingModelTests
    {
        GraphEditor _editor;
        LabContent _content;

        [SetUp]
        public void SetUp()
        {
            _editor = new GraphEditor();
            _content = ContentLoader.LoadBundled();
        }

        // A center bonded to n atoms of one element.
        string[] Star(Element center, int centerCharge, Element ligand, int ligandCharge, int n)
        {
            var spec = new List<(Element, int)> { (center, centerCharge) };
            for (int i = 0; i < n; i++) spec.Add((ligand, ligandCharge));
            var ids = TestGraphs.AddIons(_editor, spec.ToArray());
            for (int i = 1; i <= n; i++) Assert.IsTrue(TestGraphs.Bond(_editor, ids[0], ids[i]).Ok, $"{center} bond {i} to {ligand}");
            return ids;
        }

        ModelSnapshot Component(string id) => _editor.Current.ComponentOf(id);

        string Name(string id) => Nomenclature.Name(Component(id), e => _content.Card(e).Name)?.Name;

        [TestCase(Element.S, 6, ShapeClass.Octahedral, 0)]
        [TestCase(Element.S, 4, ShapeClass.Seesaw, 1)]
        [TestCase(Element.P, 5, ShapeClass.TrigonalBipyramidal, 0)]
        [TestCase(Element.Cl, 3, ShapeClass.TShaped, 2)]
        [TestCase(Element.Xe, 2, ShapeClass.Linear, 3)]
        [TestCase(Element.Xe, 4, ShapeClass.SquarePlanar, 2)]
        [TestCase(Element.I, 5, ShapeClass.SquarePyramidal, 1)]
        [TestCase(Element.I, 7, ShapeClass.PentagonalBipyramidal, 0)]
        public void ExpandedOctet_WithFluorine_IsCompleteWithVseprShape(Element center, int n, ShapeClass shape, int lonePairs)
        {
            var ids = Star(center, 0, Element.F, 0, n);
            var analysis = ChemistryAnalysis.Analyze(Component(ids[0]));
            Assert.IsTrue(analysis.Complete, $"{center}F{n}");
            Assert.AreEqual(shape, analysis.Atom(ids[0]).Shape);
            Assert.AreEqual(lonePairs, analysis.Atom(ids[0]).LonePairs);
        }

        [Test]
        public void ExpandedOctet_NeedsElectronegativeLigands()
        {
            var ids = Star(Element.S, 0, Element.H, 0, 2);
            var extra = TestGraphs.AddAtoms(_editor, Element.H);
            var result = TestGraphs.Bond(_editor, ids[0], extra[0]);
            Assert.AreEqual(ErrorCode.InvalidGraph, result.Error, "No SH3/SH4");
            StringAssert.Contains("electronegative", result.Detail);

            var n = Star(Element.N, 0, Element.F, 0, 3);
            var f = TestGraphs.AddAtoms(_editor, Element.F);
            Assert.AreEqual(ErrorCode.InvalidGraph, TestGraphs.Bond(_editor, n[0], f[0]).Error, "Period 2 never expands (C06)");
        }

        [Test]
        public void SulfurTetrafluoride_IsUnfinishedAtThree()
        {
            var ids = Star(Element.S, 0, Element.F, 0, 3);
            Assert.IsFalse(ChemistryAnalysis.Analyze(Component(ids[0])).Complete, "SF3 has an open site");
            Assert.AreEqual(1, _editor.Current.FreeConnections(ids[0]));
        }

        [Test]
        public void SulfurTrioxide_DoubleBondsUseExpandedValence()
        {
            var ids = Star(Element.S, 0, Element.O, 0, 3);
            foreach (var o in ids.Skip(1))
            {
                var bond = _editor.Current.FindBondBetween(ids[0], o);
                Assert.IsTrue(_editor.Apply(new GraphCommand.SetBondOrder(bond.Id, 2), _editor.Current.Revision).Ok);
            }
            var analysis = ChemistryAnalysis.Analyze(Component(ids[0]));
            Assert.IsTrue(analysis.Complete);
            Assert.AreEqual(ShapeClass.TrigonalPlanar, analysis.Atom(ids[0]).Shape);
            Assert.AreEqual("sulfur trioxide", Name(ids[0]));
        }

        [Test]
        public void NobleGases_FollowKnownCompounds()
        {
            var he = TestGraphs.AddAtoms(_editor, Element.He, Element.F);
            Assert.AreEqual(ErrorCode.InvalidGraph, TestGraphs.Bond(_editor, he[0], he[1]).Error, "No helium compounds (C16)");
            var kr = Star(Element.Kr, 0, Element.F, 0, 2);
            Assert.IsTrue(ChemistryAnalysis.Analyze(Component(kr[0])).Complete, "KrF2");
            var xe = TestGraphs.AddAtoms(_editor, Element.Xe, Element.Cl);
            Assert.AreEqual(ErrorCode.InvalidGraph, TestGraphs.Bond(_editor, xe[0], xe[1]).Error, "Xenon combines with F and O only");
            var xef4 = Star(Element.Xe, 0, Element.F, 0, 4);
            Assert.AreEqual("xenon tetrafluoride", Name(xef4[0]));
        }

        [Test]
        public void BoronTrifluoride_AcceptsAmmoniaLonePair()
        {
            var b = Star(Element.B, 0, Element.F, 0, 3);
            var n = Star(Element.N, 0, Element.H, 0, 3);
            var result = TestGraphs.Bond(_editor, b[0], n[0]);
            Assert.IsTrue(result.Ok, result.Detail);
            var bond = _editor.Current.FindBondBetween(b[0], n[0]);
            Assert.AreEqual(BondKind.Coordinate, bond.Kind);
            Assert.AreEqual(n[0], bond.AtomA, "Nitrogen is the donor");
            var analysis = ChemistryAnalysis.Analyze(Component(b[0]));
            Assert.AreEqual(ShapeClass.Tetrahedral, analysis.Atom(b[0]).Shape, "Boron becomes tetrahedral");
            Assert.AreEqual(ShapeClass.Tetrahedral, analysis.Atom(n[0]).Shape);
            Assert.AreEqual(0, analysis.Atom(n[0]).LonePairs, "Its lone pair is now shared");
            var more = Star(Element.N, 0, Element.H, 0, 3);
            Assert.AreEqual(ErrorCode.InvalidGraph, TestGraphs.Bond(_editor, b[0], more[0]).Error, "One lone pair fills boron");
        }

        string[] Ammonia() => Star(Element.N, 0, Element.H, 0, 3);
        string[] Water() => Star(Element.O, 0, Element.H, 0, 2);

        [Test]
        public void Tetraamminecopper_IsACoordinationComplexIon()
        {
            var cu = TestGraphs.AddIons(_editor, (Element.Cu, 2));
            for (int i = 0; i < 4; i++) Assert.IsTrue(TestGraphs.Bond(_editor, cu[0], Ammonia()[0]).Ok);
            var component = Component(cu[0]);
            Assert.AreEqual(4, component.Accepted(cu[0]));
            Assert.AreEqual(2, component.NetCharge);
            Assert.AreEqual("tetraamminecopper(II) ion", Name(cu[0]));
            Assert.AreEqual(ShapeClass.Tetrahedral, ChemistryAnalysis.Analyze(component).Atom(cu[0]).Shape);
        }

        [Test]
        public void Hexaaquairon_IsOctahedral_AndSevenLigandsAreRefused()
        {
            var fe = TestGraphs.AddIons(_editor, (Element.Fe, 3));
            for (int i = 0; i < 6; i++) Assert.IsTrue(TestGraphs.Bond(_editor, fe[0], Water()[0]).Ok);
            Assert.AreEqual(ErrorCode.InvalidGraph, TestGraphs.Bond(_editor, fe[0], Water()[0]).Error, "Coordination number six at most");
            Assert.AreEqual(ShapeClass.Octahedral, ChemistryAnalysis.Analyze(Component(fe[0])).Atom(fe[0]).Shape);
            Assert.AreEqual("hexaaquairon(III) ion", Name(fe[0]));
        }

        [Test]
        public void IronChloride_IsNamedAndBalanced()
        {
            var fe = TestGraphs.AddIons(_editor, (Element.Fe, 3));
            var cl = TestGraphs.AddIons(_editor, (Element.Cl, -1), (Element.Cl, -1), (Element.Cl, -1));
            Assert.IsTrue(TestGraphs.Bond(_editor, fe[0], cl[0]).Ok);
            Assert.IsTrue(TestGraphs.Bond(_editor, fe[0], cl[1]).Ok);
            Assert.AreEqual(BondKind.Coordinate, _editor.Current.FindBondBetween(fe[0], cl[0]).Kind, "Transition-metal halide bonds are coordinate (C14)");
            var partial = Nomenclature.Name(Component(fe[0]), e => _content.Card(e).Name);
            StringAssert.Contains("Fe", partial.Suggestion, "FeCl2 with Fe3+ suggests Fe2+");
            StringAssert.Contains("2+", partial.Suggestion);
            Assert.IsTrue(TestGraphs.Bond(_editor, fe[0], cl[2]).Ok);
            Assert.AreEqual("iron(III) chloride", Name(fe[0]));
        }

        [Test]
        public void SquarePlanar_ForD8()
        {
            var pt = TestGraphs.AddIons(_editor, (Element.Pt, 2));
            for (int i = 0; i < 2; i++) Assert.IsTrue(TestGraphs.Bond(_editor, pt[0], Ammonia()[0]).Ok);
            var cl = TestGraphs.AddIons(_editor, (Element.Cl, -1), (Element.Cl, -1));
            foreach (var c in cl) Assert.IsTrue(TestGraphs.Bond(_editor, pt[0], c).Ok);
            Assert.AreEqual(ShapeClass.SquarePlanar, ChemistryAnalysis.Analyze(Component(pt[0])).Atom(pt[0]).Shape, "Pt2+ is d8");
            Assert.AreEqual("diamminedichloroplatinum(II)", Name(pt[0]));
        }

        [Test]
        public void NickelCarbonyl_NeutralMetalTakesCarbonylsOnly()
        {
            var ni = TestGraphs.AddIons(_editor, (Element.Ni, 0));
            Assert.AreEqual(ErrorCode.InvalidGraph, TestGraphs.Bond(_editor, ni[0], Ammonia()[0]).Error, "Neutral metal: no ammine");
            for (int i = 0; i < 4; i++)
            {
                var co = TestGraphs.AddIons(_editor, (Element.C, -1), (Element.O, 1));
                Assert.IsTrue(TestGraphs.Bond(_editor, co[0], co[1]).Ok);
                var triple = _editor.Apply(new GraphCommand.SetBondOrder(_editor.Current.FindBondBetween(co[0], co[1]).Id, 3), _editor.Current.Revision);
                Assert.IsTrue(triple.Ok, triple.Detail ?? "C≡O");
                Assert.IsTrue(TestGraphs.Bond(_editor, ni[0], co[0]).Ok, "Carbonyl carbon donates");
            }
            Assert.AreEqual("tetracarbonylnickel(0)", Name(ni[0]));
            Assert.AreEqual(ShapeClass.Tetrahedral, ChemistryAnalysis.Analyze(Component(ni[0])).Atom(ni[0]).Shape, "d10");
        }

        [Test]
        public void IonicNames_UseStockNumeralsOnlyForVariableMetals()
        {
            var na = TestGraphs.AddIons(_editor, (Element.Ca, 2), (Element.Cl, -1), (Element.Cl, -1));
            TestGraphs.Bond(_editor, na[0], na[1]);
            TestGraphs.Bond(_editor, na[0], na[2]);
            Assert.AreEqual("calcium chloride", Name(na[0]));
            var tl = TestGraphs.AddIons(_editor, (Element.Tl, 1), (Element.Br, -1));
            TestGraphs.Bond(_editor, tl[0], tl[1]);
            Assert.AreEqual("thallium(I) bromide", Name(tl[0]));
        }

        [Test]
        public void MolecularNames_FollowPrefixRules()
        {
            Assert.AreEqual("phosphorus pentachloride", Name(Star(Element.P, 0, Element.Cl, 0, 5)[0]));
            Assert.AreEqual("sulfur hexafluoride", Name(Star(Element.S, 0, Element.F, 0, 6)[0]));
            var o = Star(Element.O, 0, Element.Cl, 0, 2);
            Assert.AreEqual("dichlorine monoxide", Name(o[0]), "Oxygen named last after chlorine");
            Assert.AreEqual("oxygen difluoride", Name(Star(Element.O, 0, Element.F, 0, 2)[0]));
        }

        [Test]
        public void HighCoordinationGeometry_RelaxesToIdealAngles()
        {
            var ids = Star(Element.S, 0, Element.F, 0, 6);
            var component = Component(ids[0]);
            var solver = new GeometrySolver(component, _content.Geometry);
            var positions = new Dictionary<string, Vec3>();
            for (int i = 0; i < component.Atoms.Count; i++)
                positions[component.Atoms[i].Id] = new Vec3(System.Math.Cos(i * 1.3), System.Math.Sin(i * 2.1), 0.4 * i - 1);
            solver.Relax(positions, null, 2000);
            var center = positions[ids[0]];
            int right = 0, straight = 0;
            var angles = new List<string>();
            for (int i = 1; i <= 6; i++)
                for (int j = i + 1; j <= 6; j++)
                {
                    double angle = Angle(center, positions[ids[i]], positions[ids[j]]);
                    angles.Add(angle.ToString("0"));
                    if (System.Math.Abs(angle - 90) < 8) right++;
                    else if (angle > 170) straight++;
                }
            string all = string.Join(" ", angles);
            Assert.AreEqual(12, right, "Octahedron: twelve 90-degree pairs; " + all);
            Assert.AreEqual(3, straight, "and three trans pairs; " + all);
        }

        static double Angle(Vec3 c, Vec3 a, Vec3 b)
        {
            double ux = a.X - c.X, uy = a.Y - c.Y, uz = a.Z - c.Z, vx = b.X - c.X, vy = b.Y - c.Y, vz = b.Z - c.Z;
            double cos = (ux * vx + uy * vy + uz * vz) / System.Math.Sqrt((ux * ux + uy * uy + uz * uz) * (vx * vx + vy * vy + vz * vz));
            return System.Math.Acos(System.Math.Max(-1, System.Math.Min(1, cos))) * 180 / System.Math.PI;
        }
    }
}
