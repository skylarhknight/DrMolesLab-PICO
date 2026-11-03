using System;
using System.Collections.Generic;
using DrMole.Application;
using DrMole.Content;
using DrMole.Domain;
using NUnit.Framework;

namespace DrMole.Tests
{
    // F06 Why Lens: model-derived shape, lone pairs, qualitative polarity and attraction typing, independent of naming.
    public class InspectionTests
    {
        static readonly LabContent Content = ContentLoader.LoadBundled();

        static Inspection OfCompound(string id, bool settled = true)
        {
            var c = Content.Catalog.Find(id);
            Assert.IsNotNull(c, id);
            return ModelInspection.Inspect(c.Graph, c.Conformer.Positions, Content.Electronegativity, Content.Geometry, settled);
        }

        static int LonePairs(Inspection i)
        {
            int n = 0;
            foreach (var l in i.LonePairDirections.Values) n += l.Count;
            return n;
        }

        [TestCase("water", ShapeClass.Bent, 2)]
        [TestCase("ammonia", ShapeClass.TrigonalPyramidal, 1)]
        [TestCase("methane", ShapeClass.Tetrahedral, 0)]
        [TestCase("carbon-dioxide", ShapeClass.Linear, 0)]
        [TestCase("boron-trifluoride", ShapeClass.TrigonalPlanar, 0)]
        public void CentralAtom_ShapeAndLonePairs(string id, ShapeClass shape, int centralLonePairs)
        {
            var inspection = OfCompound(id);
            Assert.AreEqual(1, inspection.Centers.Count, id);
            Assert.AreEqual(shape, inspection.Centers[0].Shape, id);
            Assert.AreEqual(centralLonePairs, inspection.Centers[0].LonePairs, id);
        }

        [Test]
        public void LonePairs_PointAwayFromBonds()
        {
            var water = Content.Catalog.Find("water");
            var inspection = OfCompound("water");
            var p = water.Conformer.Positions;
            var lonePairs = inspection.LonePairDirections["O1"];
            Assert.AreEqual(2, lonePairs.Count);
            foreach (var d in lonePairs)
                foreach (var h in new[] { "H1", "H2" })
                {
                    var u = new Vec3(p[h].X - p["O1"].X, p[h].Y - p["O1"].Y, p[h].Z - p["O1"].Z);
                    double cos = (u.X * d.X + u.Y * d.Y + u.Z * d.Z) / Math.Sqrt(u.X * u.X + u.Y * u.Y + u.Z * u.Z);
                    Assert.Less(cos, -0.2, "lone pair points away from O-" + h);
                }
            Assert.AreEqual(4, LonePairs(OfCompound("carbon-dioxide")), "two per oxygen");
        }

        // Measured dipoles from C11 (debye): nonzero is polar, 0.000 nonpolar.
        [TestCase("water", 1.857)]
        [TestCase("ammonia", 1.476)]
        [TestCase("hydrogen-chloride", 1.093)]
        [TestCase("methanol", 1.672)]
        [TestCase("chloroform", 1.040)]
        [TestCase("acetone", 2.880)]
        [TestCase("formaldehyde", 2.332)]
        [TestCase("phosphine", 0.580)]
        [TestCase("hydrogen-sulfide", 0.977)]
        [TestCase("dimethyl-ether", 1.302)]
        [TestCase("carbon-dioxide", 0.0)]
        [TestCase("methane", 0.0)]
        [TestCase("boron-trifluoride", 0.0)]
        [TestCase("carbon-tetrachloride", 0.0)]
        [TestCase("ethene", 0.0)]
        [TestCase("acetylene", 0.0)]
        [TestCase("bromine", 0.0)]
        [TestCase("trans-but-2-ene", 0.0)]
        public void Polarity_AgreesWithMeasuredDipole(string id, double debye)
        {
            Assert.AreEqual(debye > 0 ? MolecularPolarity.Polar : MolecularPolarity.Nonpolar, OfCompound(id).Polarity, id);
        }

        [Test]
        public void Polarity_KnownMiss_WeakDipoleFromNearlyNonpolarBonds()
        {
            // cis-But-2-ene measures 0.257 D (C11), but its C-H and C-C bonds fall below the C10 threshold.
            Assert.AreEqual(MolecularPolarity.Nonpolar, OfCompound("cis-but-2-ene").Polarity);
        }

        [Test]
        public void Polarity_UnknownWhenUnsettledIncompleteOrIonic()
        {
            Assert.AreEqual(MolecularPolarity.Unknown, OfCompound("water", settled: false).Polarity);
            Assert.AreEqual(MolecularPolarity.Unknown, OfCompound("sodium-chloride").Polarity);
            Assert.IsFalse(OfCompound("sodium-chloride").Dispersion);

            var oh = new MolecularGraph(new[] { new Atom("O", Element.O), new Atom("H", Element.H) }, new[] { new Bond("b", "O", "H", 1) });
            var pose = new Dictionary<string, Vec3> { ["O"] = new Vec3(0, 0, 0), ["H"] = new Vec3(0.96, 0, 0) };
            var open = ModelInspection.Inspect(oh, pose, Content.Electronegativity, Content.Geometry, true);
            Assert.AreEqual(MolecularPolarity.Unknown, open.Polarity, "open site");
            StringAssert.Contains("Open connection", open.PolarityReason);

            var noValues = ModelInspection.Inspect(Content.Catalog.Find("water").Graph, Content.Catalog.Find("water").Conformer.Positions,
                e => -1, Content.Geometry, true);
            Assert.AreEqual(MolecularPolarity.Unknown, noValues.Polarity, "missing electronegativity");
            Assert.AreEqual(BondPolarity.Unknown, noValues.Bonds[0].Polarity);
        }

        [Test]
        public void UnnamedDichloromethane_FromSolvedPose_IsPolar()
        {
            // Not in the catalog; measured 1.620 D (C11). Geometry comes from the G2 solver, not a reference.
            var g = new MolecularGraph(
                new[] { new Atom("C", Element.C), new Atom("H1", Element.H), new Atom("H2", Element.H), new Atom("Cl1", Element.Cl), new Atom("Cl2", Element.Cl) },
                new[] { new Bond("a", "C", "H1", 1), new Bond("b", "C", "H2", 1), new Bond("c", "C", "Cl1", 1), new Bond("d", "C", "Cl2", 1) });
            Assert.AreNotEqual(RecognitionStatus.Recognized, Content.Catalog.Recognize(new ModelSnapshot(g.Atoms, g.Bonds)).Status);
            var pose = new Dictionary<string, Vec3>
            {
                ["C"] = new Vec3(0, 0, 0), ["H1"] = new Vec3(1, 0.2, 0), ["H2"] = new Vec3(-0.9, 0.3, 0.2),
                ["Cl1"] = new Vec3(0.1, -1, 0.9), ["Cl2"] = new Vec3(0, 1, -1),
            };
            new GeometrySolver(g, Content.Geometry).Relax(pose);
            var inspection = ModelInspection.Inspect(g, pose, Content.Electronegativity, Content.Geometry, true);
            Assert.AreEqual(ShapeClass.Tetrahedral, inspection.Centers[0].Shape);
            foreach (var angle in inspection.Centers[0].Angles) Assert.AreEqual(109.47, angle.degrees, 5, "estimated angle");
            Assert.AreEqual(MolecularPolarity.Polar, inspection.Polarity);
            Assert.IsTrue(inspection.DipoleDipole);
        }

        [Test]
        public void HydrogenBonding_TypedDonorsAndAcceptors()
        {
            var methanol = OfCompound("methanol");
            Assert.AreEqual(1, methanol.HydrogenBondDonors.Count, "only the O-H hydrogen");
            Assert.AreEqual(1, methanol.HydrogenBondAcceptors.Count);
            var ether = OfCompound("dimethyl-ether");
            Assert.AreEqual(0, ether.HydrogenBondDonors.Count);
            Assert.AreEqual(1, ether.HydrogenBondAcceptors.Count);
            var methane = OfCompound("methane");
            Assert.AreEqual(0, methane.HydrogenBondDonors.Count + methane.HydrogenBondAcceptors.Count);
            Assert.IsTrue(methane.Dispersion);
            Assert.IsFalse(methane.DipoleDipole);
            Assert.AreEqual(0, OfCompound("hydrogen-chloride").HydrogenBondDonors.Count, "Cl is not an N/O/F partner");
        }

        [Test]
        public void EstimatedAngle_ComparesWithReference()
        {
            var water = Content.Catalog.Find("water");
            var pose = new Dictionary<string, Vec3> { ["O1"] = new Vec3(0, 0, 0), ["H1"] = new Vec3(1, 0.1, 0), ["H2"] = new Vec3(-0.2, 1, 0.1) };
            new GeometrySolver(water.Graph, Content.Geometry).Relax(pose);
            double estimated = ModelInspection.Angle(pose, "H1", "O1", "H2");
            double reference = ModelInspection.Angle(water.Conformer.Positions, "H1", "O1", "H2");
            Assert.AreEqual(104.5, reference, 0.3, "S15 reference");
            Assert.AreEqual(109.47, estimated, 6, "ideal-class estimate, not the measured angle");
        }

        [Test]
        public void PolarityParameter_IsSourcedContent()
        {
            Assert.AreEqual(0.4, Content.Geometry.PolarBondDifference, 1e-9);
            var bundled = UnityEngine.Resources.Load<UnityEngine.TextAsset>(ContentLoader.GeometryPath).text;
            Assert.Throws<ContentException>(() => ContentLoader.ParseGeometry(bundled.Replace("\"polaritySourceRef\": \"C10\"", "\"polaritySourceRef\": \"\"")));
            Assert.Throws<ContentException>(() => ContentLoader.ParseGeometry(bundled.Replace("\"polarBondDifference\": 0.4", "\"polarBondDifference\": 0")));
        }
    }
}
