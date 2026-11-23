using System.Collections.Generic;
using DrMole.Application;
using DrMole.Content;
using DrMole.Domain;
using NUnit.Framework;

namespace DrMole.Tests
{
    // F07: how two structures relate, from connectivity and specified stereo only.
    public class StructureComparisonTests
    {
        LabContent _content;

        [OneTimeSetUp] public void Load() => _content = ContentLoader.LoadBundled();

        ModelSnapshot Model(string id)
        {
            var g = _content.Catalog.Find(id).Graph;
            return new ModelSnapshot(g.Atoms, g.Bonds, g.Stereo);
        }

        // Bromochlorofluoromethane with one fixed configuration.
        static ModelSnapshot Chiral(int sign) => new ModelSnapshot(
            new[] { new Atom("C", Element.C), new Atom("H", Element.H), new Atom("F", Element.F), new Atom("Cl", Element.Cl), new Atom("Br", Element.Br) },
            new[] { new Bond("1", "C", "H"), new Bond("2", "C", "F"), new Bond("3", "C", "Cl"), new Bond("4", "C", "Br") },
            new[] { new StereoSpec(StereoKind.Tetrahedral, new[] { "C", "Br", "Cl", "F" }, sign) });

        [Test]
        public void EthanolAndDimethylEther_AreStructuralIsomers()
        {
            Assert.AreEqual(StructureRelation.StructuralIsomers, StructureComparison.Relate(Model("ethanol"), Model("dimethyl-ether")));
        }

        [Test]
        public void CisAndTransButene_AreStereoisomers_NotMirrorImages()
        {
            Assert.AreEqual(StructureRelation.Stereoisomers, StructureComparison.Relate(Model("cis-but-2-ene"), Model("trans-but-2-ene")));
        }

        [Test]
        public void SameCompound_AndDifferentFormulas()
        {
            Assert.AreEqual(StructureRelation.Identical, StructureComparison.Relate(Model("water"), Model("water")));
            Assert.AreEqual(StructureRelation.Different, StructureComparison.Relate(Model("water"), Model("methane")));
        }

        [Test]
        public void InvertedCenter_IsMirrorImage_WithOppositeDescriptor()
        {
            var r = Chiral(1);
            var mirror = StructureComparison.MirrorImage(r);
            Assert.AreEqual(StructureRelation.MirrorImages, StructureComparison.Relate(r, mirror));
            Assert.AreEqual(StructureRelation.Identical, StructureComparison.Relate(r, Chiral(1)));
            var a = Cip.Descriptor(r, r.Stereo[0]);
            var b = Cip.Descriptor(mirror, mirror.Stereo[0]);
            CollectionAssert.AreEquivalent(new[] { "R", "S" }, new[] { a, b });
        }

        [Test]
        public void MirrorImage_KeepsAlkeneArrangement()
        {
            var cis = Model("cis-but-2-ene");
            Assert.AreEqual(StructureRelation.Identical, StructureComparison.Relate(cis, StructureComparison.MirrorImage(cis)),
                "A flat cis alkene is its own mirror image");
        }
    }
}
