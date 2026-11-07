using System.Collections.Generic;
using DrMole.Domain;
using NUnit.Framework;

namespace DrMole.Tests
{
    // F07 CIP descriptors against compounds whose configuration is textbook-fixed: L-alanine is (S), D-glyceraldehyde
    // is (R), cis-but-2-ene is (Z). Each geometry is the one written by its isomeric SMILES (N[C@@H](C)C(=O)O and
    // O=C[C@H](O)CO); the stored sign is measured from those positions exactly as the cradle measures a fixed center.
    public class CipTests
    {
        static MolecularGraph Graph(string[] atoms, (string a, string b, int order)[] bonds)
        {
            var list = new List<Atom>();
            foreach (var spec in atoms)
            {
                var parts = spec.Split(':');
                list.Add(new Atom(parts[0], (Element)System.Enum.Parse(typeof(Element), parts[1])));
            }
            var bondList = new List<Bond>();
            for (int i = 0; i < bonds.Length; i++) bondList.Add(new Bond("b" + i, bonds[i].a, bonds[i].b, bonds[i].order));
            return new MolecularGraph(list, bondList);
        }

        static int SignOf(Vec3 x, Vec3 a, Vec3 b, Vec3 c)
        {
            Vec3 u = Sub(a, x), v = Sub(b, x), w = Sub(c, x);
            double volume = u.X * (v.Y * w.Z - v.Z * w.Y) - u.Y * (v.X * w.Z - v.Z * w.X) + u.Z * (v.X * w.Y - v.Y * w.X);
            return volume > 0 ? 1 : -1;
        }

        static Vec3 Sub(Vec3 p, Vec3 q) => new Vec3(p.X - q.X, p.Y - q.Y, p.Z - q.Z);

        // Neighbors at the corners of a tetrahedron around the origin: first at +Z, the rest below at 90, 210, 330 deg.
        static readonly Vec3 Up = new Vec3(0, 0, 1);
        static readonly Vec3 At90 = new Vec3(0, 1, -0.33);
        static readonly Vec3 At210 = new Vec3(-0.866, -0.5, -0.33);
        static readonly Vec3 At330 = new Vec3(0.866, -0.5, -0.33);

        [Test]
        public void LAlanine_IsS()
        {
            // N[C@@H](C)C(=O)O: seen from N, H -> CH3 -> COOH clockwise (90, 330, 210 deg).
            var g = Graph(new[] { "N:N", "CA:C", "HA:H", "CB:C", "C:C", "O1:O", "O2:O", "HO:H", "HN1:H", "HN2:H", "HB1:H", "HB2:H", "HB3:H" },
                new[] { ("N", "CA", 1), ("CA", "HA", 1), ("CA", "CB", 1), ("CA", "C", 1), ("C", "O1", 2), ("C", "O2", 1), ("O2", "HO", 1),
                        ("N", "HN1", 1), ("N", "HN2", 1), ("CB", "HB1", 1), ("CB", "HB2", 1), ("CB", "HB3", 1) });
            var x = new Vec3(0, 0, 0);
            int sign = SignOf(x, Up, At90, At330); // N, H, CB
            Assert.AreEqual("S", Cip.Descriptor(g, new StereoSpec(StereoKind.Tetrahedral, new[] { "CA", "N", "HA", "CB" }, sign)));
            Assert.AreEqual("R", Cip.Descriptor(g, new StereoSpec(StereoKind.Tetrahedral, new[] { "CA", "N", "HA", "CB" }, -sign)), "Mirror image");
            // The same configuration named through different reference atoms gives the same descriptor.
            int other = SignOf(x, At210, At330, Up); // C, CB, N
            Assert.AreEqual("S", Cip.Descriptor(g, new StereoSpec(StereoKind.Tetrahedral, new[] { "CA", "C", "CB", "N" }, other)));
        }

        [Test]
        public void DGlyceraldehyde_IsR_DuplicateOxygenRanksAldehydeOverCH2OH()
        {
            // O=C[C@H](O)CO: seen from the aldehyde C, H -> O -> CH2OH counterclockwise (90, 210, 330 deg).
            var g = Graph(new[] { "C1:C", "O1:O", "H1:H", "C2:C", "H2:H", "O2:O", "HO2:H", "C3:C", "H3a:H", "H3b:H", "O3:O", "HO3:H" },
                new[] { ("C1", "O1", 2), ("C1", "H1", 1), ("C1", "C2", 1), ("C2", "H2", 1), ("C2", "O2", 1), ("O2", "HO2", 1),
                        ("C2", "C3", 1), ("C3", "H3a", 1), ("C3", "H3b", 1), ("C3", "O3", 1), ("O3", "HO3", 1) });
            Assert.Greater(Cip.Compare(g, "C2", "C1", "C3"), 0, "CHO (O,O,H) outranks CH2OH (O,H,H)");
            int sign = SignOf(new Vec3(0, 0, 0), Up, At90, At210); // C1, H2, O2
            Assert.AreEqual("R", Cip.Descriptor(g, new StereoSpec(StereoKind.Tetrahedral, new[] { "C2", "C1", "H2", "O2" }, sign)));
        }

        static MolecularGraph Butene() => Graph(
            new[] { "C1:C", "C2:C", "C3:C", "C4:C", "H2:H", "H3:H", "H1a:H", "H1b:H", "H1c:H", "H4a:H", "H4b:H", "H4c:H" },
            new[] { ("C1", "C2", 1), ("C2", "C3", 2), ("C3", "C4", 1), ("C2", "H2", 1), ("C3", "H3", 1),
                    ("C1", "H1a", 1), ("C1", "H1b", 1), ("C1", "H1c", 1), ("C4", "H4a", 1), ("C4", "H4b", 1), ("C4", "H4c", 1) });

        [Test]
        public void Butene_CisIsZ_TransIsE()
        {
            var g = Butene();
            Assert.AreEqual("Z", Cip.Descriptor(g, new StereoSpec(StereoKind.Alkene, new[] { "C1", "C2", "C3", "C4" }, 1)));
            Assert.AreEqual("E", Cip.Descriptor(g, new StereoSpec(StereoKind.Alkene, new[] { "C1", "C2", "C3", "C4" }, -1)));
            // H on C2 and CH3 on C3 on the same side: the methyls are opposite.
            Assert.AreEqual("E", Cip.Descriptor(g, new StereoSpec(StereoKind.Alkene, new[] { "H2", "C2", "C3", "C4" }, 1)));
        }

        [Test]
        public void TiedBranches_GiveNoDescriptor()
        {
            // Propan-2-ol's C2 carries two equal methyls: not a stereocenter, so no R/S is invented.
            var g = Graph(new[] { "C1:C", "C2:C", "C3:C", "O:O", "H:H", "HO:H", "a:H", "b:H", "c:H", "d:H", "e:H", "f:H" },
                new[] { ("C1", "C2", 1), ("C2", "C3", 1), ("C2", "O", 1), ("C2", "H", 1), ("O", "HO", 1),
                        ("C1", "a", 1), ("C1", "b", 1), ("C1", "c", 1), ("C3", "d", 1), ("C3", "e", 1), ("C3", "f", 1) });
            Assert.IsNull(Cip.Descriptor(g, new StereoSpec(StereoKind.Tetrahedral, new[] { "C2", "C1", "C3", "O" }, 1)));
        }

        [Test]
        public void RingClosure_UsesDuplicateAtoms_AndTerminates()
        {
            // A cyclopropane carbon with H and CH3: its two ring branches differ only by the Cl on one of them, and
            // exploring around the ring meets a duplicate of the center instead of looping.
            var g = Graph(new[] { "X:C", "R1:C", "R2:C", "Cl:Cl", "H:H", "M:C", "h1:H", "h2:H", "h3:H", "r1:H", "r2:H", "r3:H" },
                new[] { ("X", "R1", 1), ("R1", "R2", 1), ("R2", "X", 1), ("R2", "Cl", 1), ("X", "H", 1), ("X", "M", 1),
                        ("M", "h1", 1), ("M", "h2", 1), ("M", "h3", 1), ("R1", "r1", 1), ("R1", "r2", 1), ("R2", "r3", 1) });
            var ranked = Cip.Ranked(g, "X", new List<string> { "R1", "R2", "H", "M" });
            Assert.IsNotNull(ranked);
            Assert.AreEqual(new[] { "R2", "R1", "M", "H" }, ranked.ToArray());
        }
    }
}
