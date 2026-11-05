using System;
using System.Collections.Generic;
using DrMole.Application;
using DrMole.Content;
using DrMole.Domain;
using NUnit.Framework;

namespace DrMole.Tests
{
    // F19 electron view: electron bookkeeping from local-state rules only (no catalog lookups drive it; catalog graphs
    // are just inputs), conservation, agreement with ChemistryAnalysis, and electron moves between edits.
    public class ElectronLedgerTests
    {
        static readonly LabContent Content = ContentLoader.LoadBundled();

        static MolecularGraph G(Atom[] atoms, params Bond[] bonds) => new MolecularGraph(atoms, bonds);
        static Atom A(string id, Element e, int charge = 0) => new Atom(id, e, charge);
        static Bond B(string id, string a, string b, int order = 1) => new Bond(id, a, b, order);

        static int Count(ElectronLedger l, ElectronGroupKind kind, string atom = null)
        {
            int n = 0;
            foreach (var g in l.Groups)
                if (g.Kind == kind && (atom == null || g.AtomA == atom || g.AtomB == atom)) n++;
            return n;
        }

        static MolecularGraph Water() => G(new[] { A("O", Element.O), A("H1", Element.H), A("H2", Element.H) },
            B("b1", "O", "H1"), B("b2", "O", "H2"));

        [Test]
        public void Water_TwoSigmaPairs_TwoLonePairs_CoreOfTwo()
        {
            var l = ElectronLedger.Build(Water());
            Assert.AreEqual(2, Count(l, ElectronGroupKind.Sigma));
            Assert.AreEqual(2, Count(l, ElectronGroupKind.LonePair, "O"));
            Assert.AreEqual(2, l.Atom("O").Core);
            Assert.AreEqual(6, l.Atom("O").Valence);
            Assert.AreEqual(0, l.Atom("H1").Core);
            Assert.AreEqual(10, l.Total);
            Assert.IsTrue(l.Conserved);
        }

        [Test]
        public void CarbonDioxide_SigmaAndPiPairs()
        {
            var co2 = G(new[] { A("C", Element.C), A("O1", Element.O), A("O2", Element.O) },
                B("b1", "C", "O1", 2), B("b2", "C", "O2", 2));
            var l = ElectronLedger.Build(co2);
            Assert.AreEqual(2, Count(l, ElectronGroupKind.Sigma));
            Assert.AreEqual(2, Count(l, ElectronGroupKind.Pi));
            Assert.AreEqual(0, Count(l, ElectronGroupKind.LonePair, "C"));
            Assert.AreEqual(2, Count(l, ElectronGroupKind.LonePair, "O1"));
            Assert.IsTrue(l.Conserved);
        }

        [Test]
        public void Nitrogen_TripleBond_OneLonePairEach()
        {
            var n2 = G(new[] { A("N1", Element.N), A("N2", Element.N) }, B("b", "N1", "N2", 3));
            var l = ElectronLedger.Build(n2);
            Assert.AreEqual(1, Count(l, ElectronGroupKind.Sigma));
            Assert.AreEqual(2, Count(l, ElectronGroupKind.Pi));
            Assert.AreEqual(1, Count(l, ElectronGroupKind.LonePair, "N1"));
            Assert.AreEqual(14, l.Total);
        }

        [Test]
        public void Ammonium_EightBondingElectrons_NoLonePair()
        {
            var atoms = new List<Atom> { A("N", Element.N, 1) };
            var bonds = new List<Bond>();
            for (int i = 1; i <= 4; i++)
            {
                atoms.Add(A("H" + i, Element.H));
                bonds.Add(B("b" + i, "N", "H" + i));
            }
            var l = ElectronLedger.Build(new MolecularGraph(atoms, bonds));
            Assert.AreEqual(4, Count(l, ElectronGroupKind.Sigma));
            Assert.AreEqual(0, Count(l, ElectronGroupKind.LonePair, "N"));
            Assert.AreEqual(4, l.Atom("N").Bonding);
            Assert.AreEqual(10, l.Total, "7 + 4 - 1");
            Assert.IsTrue(l.Conserved);
        }

        [Test]
        public void BoronTrifluoride_NoLonePairOnBoron()
        {
            var bf3 = G(new[] { A("B", Element.B), A("F1", Element.F), A("F2", Element.F), A("F3", Element.F) },
                B("b1", "B", "F1"), B("b2", "B", "F2"), B("b3", "B", "F3"));
            var l = ElectronLedger.Build(bf3);
            Assert.AreEqual(0, l.Atom("B").Nonbonding);
            Assert.AreEqual(3, Count(l, ElectronGroupKind.LonePair, "F1"));
        }

        [Test]
        public void IonicAssociation_CarriesNoElectrons()
        {
            var nacl = G(new[] { A("Na", Element.Na, 1), A("Cl", Element.Cl, -1) }, Bond.Association("i", "Na", "Cl"));
            var l = ElectronLedger.Build(nacl);
            Assert.AreEqual(0, Count(l, ElectronGroupKind.Sigma));
            Assert.AreEqual(0, l.Atom("Na").Valence, "Na+ has given up its 3s electron");
            Assert.AreEqual(10, l.Atom("Na").Core);
            Assert.AreEqual(4, Count(l, ElectronGroupKind.LonePair, "Cl"), "Cl- holds an octet");
            Assert.AreEqual(28, l.Total);
            Assert.IsTrue(l.Conserved);
        }

        [Test]
        public void CoordinateBond_BothElectronsFromDonor()
        {
            // H3N->BF3: the shared pair is nitrogen's former lone pair.
            var atoms = new List<Atom> { A("N", Element.N), A("B", Element.B) };
            var bonds = new List<Bond> { Bond.Coordinate("c", "N", "B") };
            for (int i = 1; i <= 3; i++)
            {
                atoms.Add(A("H" + i, Element.H));
                bonds.Add(B("h" + i, "N", "H" + i));
                atoms.Add(A("F" + i, Element.F));
                bonds.Add(B("f" + i, "B", "F" + i));
            }
            var l = ElectronLedger.Build(new MolecularGraph(atoms, bonds));
            var pair = l.Group("s:c");
            Assert.IsTrue(pair.Dative);
            Assert.AreEqual(2, pair.SuppliedBy("N"));
            Assert.AreEqual(0, pair.SuppliedBy("B"));
            Assert.AreEqual(0, Count(l, ElectronGroupKind.LonePair, "N"), "lone pair now shared");
            Assert.IsTrue(l.Conserved);
        }

        [Test]
        public void FreeAtoms_ShowTheirLewisSymbol()
        {
            var o = ElectronLedger.Build(G(new[] { A("O", Element.O) }));
            Assert.AreEqual(2, o.Atom("O").Available);
            Assert.AreEqual(2, o.Atom("O").LonePairs);
            var c = ElectronLedger.Build(G(new[] { A("C", Element.C) }));
            Assert.AreEqual(4, c.Atom("C").Available);
            Assert.AreEqual(0, c.Atom("C").LonePairs);
            var na = ElectronLedger.Build(G(new[] { A("Na", Element.Na) }));
            Assert.AreEqual(1, na.Atom("Na").Unpaired);
            var ne = ElectronLedger.Build(G(new[] { A("Ne", Element.Ne) }));
            Assert.AreEqual(4, ne.Atom("Ne").LonePairs);
        }

        [Test]
        public void PartialSite_AvailableElectrons_NoInventedLonePairs()
        {
            var ch2 = G(new[] { A("C", Element.C), A("H1", Element.H), A("H2", Element.H) },
                B("b1", "C", "H1"), B("b2", "C", "H2"));
            var l = ElectronLedger.Build(ch2);
            Assert.AreEqual(2, l.Atom("C").Available);
            Assert.AreEqual(0, l.Atom("C").LonePairs);
            Assert.AreEqual(0, l.Atom("C").Unpaired);
        }

        [Test]
        public void TransitionMetalIon_ElectronsDiffuse_CountExact()
        {
            var fe = ElectronLedger.Build(G(new[] { A("Fe", Element.Fe, 3) }));
            var a = fe.Atom("Fe");
            Assert.AreEqual(5, a.Diffuse, "Fe3+ is d5");
            Assert.IsTrue(a.Approximate);
            Assert.AreEqual(23, fe.Total);
        }

        // Every shipped graph: electrons conserved, and the lone pairs agree with the shared local-state analysis.
        [Test]
        public void EveryCatalogGraph_ConservesElectrons_AndMatchesAnalysis()
        {
            int checkedAtoms = 0;
            foreach (var compound in Content.Catalog.Compounds)
            {
                var graph = compound.Graph;
                var l = ElectronLedger.Build(graph, Content.Electronegativity, Content.Geometry.PolarBondDifference);
                Assert.IsTrue(l.Conserved, $"{compound.Id}: {l.Total} vs {l.Expected}");
                var analysis = ChemistryAnalysis.Analyze(graph);
                foreach (var atom in graph.Atoms)
                {
                    var e = l.Atom(atom.Id);
                    Assert.IsTrue(e.Consistent, compound.Id + " " + atom.Id);
                    var info = analysis.Atom(atom.Id);
                    if (info.Complete && info.LonePairs >= 0 && !ElectronLedger.OpenShellBlock(atom.Element))
                    {
                        Assert.AreEqual(info.LonePairs, e.LonePairs, compound.Id + " " + atom.Id);
                        checkedAtoms++;
                    }
                }
            }
            Assert.Greater(checkedAtoms, 20);
        }

        [Test]
        public void PolarPair_DrawnTowardMoreElectronegativeAtom()
        {
            var l = ElectronLedger.Build(Water(), Content.Electronegativity, Content.Geometry.PolarBondDifference);
            Assert.AreEqual("O", l.Group("s:b1").PolarTowards);
            var h2 = G(new[] { A("H1", Element.H), A("H2", Element.H) }, B("b", "H1", "H2"));
            Assert.IsNull(ElectronLedger.Build(h2, Content.Electronegativity, Content.Geometry.PolarBondDifference).Group("s:b").PolarTowards);
        }

        [Test]
        public void Diff_BondFormation_OneElectronFromEachAtom()
        {
            var apart = ElectronLedger.Build(G(new[] { A("H1", Element.H), A("H2", Element.H) }));
            var joined = ElectronLedger.Build(G(new[] { A("H1", Element.H), A("H2", Element.H) }, B("b", "H1", "H2")));
            var moves = ElectronLedger.Diff(apart, joined);
            Assert.AreEqual(2, moves.Count);
            foreach (var m in moves)
            {
                Assert.AreEqual("s:b", m.To);
                Assert.AreEqual(ElectronGroupKind.Available, apart.Group(m.From).Kind);
            }
            Assert.AreNotEqual(moves[0].AtomId, moves[1].AtomId);
        }

        [Test]
        public void Diff_OrderIncrease_FormsPiFromOneElectronEach()
        {
            Atom[] atoms = { A("C1", Element.C), A("C2", Element.C) };
            var single = ElectronLedger.Build(G(atoms, B("b", "C1", "C2")));
            var dbl = ElectronLedger.Build(G(atoms, B("b", "C1", "C2", 2)));
            var moves = ElectronLedger.Diff(single, dbl);
            Assert.AreEqual(2, moves.Count);
            foreach (var m in moves) Assert.AreEqual("p:b:0", m.To);
        }

        [Test]
        public void Diff_Detach_SplitsThePair()
        {
            var joined = ElectronLedger.Build(Water());
            var apart = ElectronLedger.Build(G(new[] { A("O", Element.O), A("H1", Element.H), A("H2", Element.H) }, B("b2", "O", "H2")));
            var moves = ElectronLedger.Diff(joined, apart);
            Assert.AreEqual(2, moves.Count);
            foreach (var m in moves)
            {
                Assert.AreEqual("s:b1", m.From);
                Assert.AreEqual(ElectronGroupKind.Available, apart.Group(m.To).Kind);
            }
        }

        [Test]
        public void Diff_ChargeEdit_AddsElectronsFromOutside()
        {
            var neutral = ElectronLedger.Build(G(new[] { A("Cl", Element.Cl) }));
            var chloride = ElectronLedger.Build(G(new[] { A("Cl", Element.Cl, -1) }));
            var moves = ElectronLedger.Diff(neutral, chloride);
            int arriving = 0;
            foreach (var m in moves) if (m.From == null) arriving++;
            Assert.AreEqual(1, arriving);
            Assert.AreEqual(chloride.Total - neutral.Total, 1);
        }

        [Test]
        public void Summary_CountsSharedLoneAvailableAndCore()
        {
            Assert.AreEqual("Electrons: 8 valence (2 shared pairs, 2 lone pairs), 2 core", ElectronLedger.Build(Water()).Summary());
            var co2 = G(new[] { A("C", Element.C), A("O1", Element.O), A("O2", Element.O) },
                B("b1", "C", "O1", 2), B("b2", "C", "O2", 2));
            Assert.AreEqual("Electrons: 16 valence (4 shared pairs (2 pi), 4 lone pairs), 6 core", ElectronLedger.Build(co2).Summary());
            var oxygen = G(new[] { A("O", Element.O) });
            Assert.AreEqual("Electrons: 6 valence (2 lone pairs, 2 available for bonding), 2 core",
                ElectronLedger.Build(oxygen).Summary());
        }

        [Test]
        public void Domains_WaterLonePairsPointAwayFromBonds()
        {
            double a = 104.5 * Math.PI / 180;
            var bonds = new[] { new Vec3(Math.Sin(a / 2), Math.Cos(a / 2), 0), new Vec3(-Math.Sin(a / 2), Math.Cos(a / 2), 0) };
            var pairs = ElectronDomains.Spread(bonds, 2, new Vec3(0, 0, 1));
            Assert.AreEqual(2, pairs.Count);
            foreach (var p in pairs)
                foreach (var b in bonds)
                    Assert.Less(p.X * b.X + p.Y * b.Y + p.Z * b.Z, -0.1);
            double between = pairs[0].X * pairs[1].X + pairs[0].Y * pairs[1].Y + pairs[0].Z * pairs[1].Z;
            Assert.Less(between, 0, "the two lone pairs spread apart");
        }

        [Test]
        public void Domains_FreeCarbon_IsTetrahedral()
        {
            var d = ElectronDomains.Spread(new Vec3[0], 4, new Vec3(0, 1, 0));
            for (int i = 0; i < 4; i++)
                for (int j = i + 1; j < 4; j++)
                {
                    double cos = d[i].X * d[j].X + d[i].Y * d[j].Y + d[i].Z * d[j].Z;
                    Assert.AreEqual(-1.0 / 3.0, cos, 0.05);
                }
        }
    }
}
