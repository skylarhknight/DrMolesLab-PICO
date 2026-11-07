using System;
using System.Collections.Generic;
using System.IO;
using DrMole.Application;
using DrMole.Content;
using DrMole.Domain;
using DrMole.Platform.Common;
using NUnit.Framework;

namespace DrMole.Tests
{
    // CHEM11 G3: specified stereo is identity stored with the graph, independent of pose; the solver keeps it.
    public class StereoTests
    {
        static readonly GeometryParameters P = ContentLoader.ParseGeometry(
            UnityEngine.Resources.Load<UnityEngine.TextAsset>(ContentLoader.GeometryPath).text);
        static readonly double Tetrahedral = Math.Acos(-1.0 / 3.0) * 180 / Math.PI;

        static Atom A(string id, Element e) => new Atom(id, e);
        static Bond B(string a, string b, int order = 1) => new Bond(a + b, a, b, order);

        // Bromochlorofluoromethane: one stereocenter, references in ordinal id order Br, Cl, F.
        static MolecularGraph Chfclbr(IEnumerable<StereoSpec> stereo = null) => new MolecularGraph(
            new[] { A("C", Element.C), A("H", Element.H), A("F", Element.F), A("Cl", Element.Cl), A("Br", Element.Br) },
            new[] { B("C", "H"), B("C", "F"), B("C", "Cl"), B("C", "Br") }, stereo);

        static Dictionary<string, Vec3> ChfclbrStart() => new Dictionary<string, Vec3>
        {
            ["C"] = new Vec3(0, 0, 0), ["H"] = new Vec3(0, 0, 1.1), ["F"] = new Vec3(1.3, 0, -0.4),
            ["Cl"] = new Vec3(-0.9, 1.5, -0.6), ["Br"] = new Vec3(-1.0, -1.6, -0.6),
        };

        // A chain with the given substituents on a center (ids prefixed to keep them unique).
        static MolecularGraph Alcohol(bool twoEthyls)
        {
            var atoms = new List<Atom> { A("X", Element.C), A("XH", Element.H), A("O", Element.O), A("OH", Element.H) };
            var bonds = new List<Bond> { B("X", "XH"), B("X", "O"), B("O", "OH") };
            void Chain(string p, int carbons)
            {
                string previous = "X";
                for (int i = 0; i < carbons; i++)
                {
                    var c = p + i;
                    atoms.Add(A(c, Element.C));
                    bonds.Add(B(previous, c));
                    int h = i == carbons - 1 ? 3 : 2;
                    for (int k = 0; k < h; k++) { atoms.Add(A(c + "h" + k, Element.H)); bonds.Add(B(c, c + "h" + k)); }
                    previous = c;
                }
            }
            Chain("a", 2);
            Chain("b", twoEthyls ? 2 : 1);
            return new MolecularGraph(atoms, bonds);
        }

        static MolecularGraph Butene(IEnumerable<StereoSpec> stereo = null) => new MolecularGraph(
            new[] { A("C1", Element.C), A("C2", Element.C), A("C3", Element.C), A("C4", Element.C),
                A("H2", Element.H), A("H3", Element.H), A("a1", Element.H), A("b1", Element.H), A("c1", Element.H),
                A("a4", Element.H), A("b4", Element.H), A("c4", Element.H) },
            new[] { B("C1", "C2"), B("C2", "C3", 2), B("C3", "C4"), B("C2", "H2"), B("C3", "H3"),
                B("C1", "a1"), B("C1", "b1"), B("C1", "c1"), B("C4", "a4"), B("C4", "b4"), B("C4", "c4") }, stereo);

        [Test]
        public void StereogenicUnits_NeedDistinctSubstituents()
        {
            Assert.AreEqual(StereoKind.Tetrahedral, StereoRules.UnitAt(Chfclbr(), "C").Kind);
            CollectionAssert.AreEqual(new[] { "C", "Br", "Cl", "F" }, StereoRules.UnitAt(Chfclbr(), "C").Atoms);
            var ch2fcl = new MolecularGraph(new[] { A("C", Element.C), A("H1", Element.H), A("H2", Element.H),
                A("F", Element.F), A("Cl", Element.Cl) }, new[] { B("C", "H1"), B("C", "H2"), B("C", "F"), B("C", "Cl") });
            Assert.IsNull(StereoRules.UnitAt(ch2fcl, "C"), "two hydrogens");
            Assert.IsNotNull(StereoRules.UnitAt(Alcohol(twoEthyls: false), "X"), "butan-2-ol C2");
            Assert.IsNull(StereoRules.UnitAt(Alcohol(twoEthyls: true), "X"), "pentan-3-ol C3: equivalent ethyl branches");

            Assert.AreEqual(StereoKind.Alkene, StereoRules.UnitAt(Butene(), "C2").Kind);
            var propene = new MolecularGraph(new[] { A("C1", Element.C), A("C2", Element.C), A("C3", Element.C),
                A("h1", Element.H), A("h2", Element.H), A("h3", Element.H), A("m1", Element.H), A("m2", Element.H), A("m3", Element.H) },
                new[] { B("C1", "C2", 2), B("C2", "C3"), B("C1", "h1"), B("C1", "h2"), B("C2", "h3"),
                    B("C3", "m1"), B("C3", "m2"), B("C3", "m3") });
            Assert.IsNull(StereoRules.UnitAt(propene, "C2"), "CH2= end has two equal substituents");

            // Cyclohexene: a ring double bond this small is always cis.
            var atoms = new List<Atom>();
            var bonds = new List<Bond>();
            for (int i = 0; i < 6; i++) atoms.Add(A("R" + i, Element.C));
            for (int i = 0; i < 6; i++)
            {
                bonds.Add(B("R" + i, "R" + ((i + 1) % 6), i == 0 ? 2 : 1));
                int h = i <= 1 ? 1 : 2;
                for (int k = 0; k < h; k++) { atoms.Add(A("H" + i + k, Element.H)); bonds.Add(B("R" + i, "H" + i + k)); }
            }
            Assert.IsNull(StereoRules.UnitAt(new MolecularGraph(atoms, bonds), "R0"));
        }

        static WorkspaceSnapshot Apply(GraphEditor editor, GraphCommand command)
        {
            var result = editor.Apply(command, editor.Current.Revision);
            Assert.IsTrue(result.Ok, result.Detail);
            return result.Workspace;
        }

        [Test]
        public void SetStereo_IsAnExplicitUndoableEdit_ThatLivesOnlyWithItsUnit()
        {
            var editor = new GraphEditor();
            var map = editor.Apply(new GraphCommand.AddModel(Chfclbr()), 0).IdMap;
            var unit = StereoRules.UnitAt(editor.Current, map["C"]);
            var ws = Apply(editor, new GraphCommand.SetStereo(unit.Kind, unit.Atoms, -1));
            Assert.AreEqual(1, ws.Stereo.Count);
            Assert.AreEqual(-1, ws.FindStereo(map["C"]).Sign);

            ws = Apply(editor, new GraphCommand.AddAtom(Element.O));
            Assert.AreEqual(1, ws.Stereo.Count, "unrelated edits keep it");
            Assert.AreEqual(1, ws.ComponentOf(map["C"]).Stereo.Count, "components carry it");

            ws = Apply(editor, new GraphCommand.RemoveBond(ws.FindBondBetween(map["C"], map["F"]).Id));
            Assert.AreEqual(0, ws.Stereo.Count, "no longer a stereocenter");
            ws = Apply(editor, new GraphCommand.Undo());
            Assert.AreEqual(-1, ws.FindStereo(map["C"]).Sign, "Undo restores the configuration with the bond");

            ws = Apply(editor, new GraphCommand.SetStereo(unit.Kind, unit.Atoms, 0));
            Assert.AreEqual(0, ws.Stereo.Count);
            Assert.IsFalse(editor.Apply(new GraphCommand.SetStereo(unit.Kind, unit.Atoms, 0), ws.Revision).Ok);

            // Not a stereo unit: rejected, nothing changes.
            var h = editor.Apply(new GraphCommand.AddModel(new MolecularGraph(new[] { A("C", Element.C), A("H1", Element.H),
                A("H2", Element.H), A("F", Element.F), A("Cl", Element.Cl) },
                new[] { B("C", "H1"), B("C", "H2"), B("C", "F"), B("C", "Cl") })), editor.Current.Revision).IdMap;
            int revision = editor.Current.Revision;
            var bad = editor.Apply(new GraphCommand.SetStereo(StereoKind.Tetrahedral, new[] { h["C"], h["H1"], h["F"], h["Cl"] }, 1), revision);
            Assert.AreEqual(ErrorCode.InvalidGraph, bad.Error);
            Assert.AreEqual(revision, editor.Current.Revision);
        }

        [Test]
        public void Stereo_IsRemappedOnLoad_AndSurvivesSave()
        {
            var spec = new StereoSpec(StereoKind.Tetrahedral, new[] { "C", "Br", "Cl", "F" }, 1);
            var editor = new GraphEditor();
            var result = editor.Apply(new GraphCommand.AddModel(Chfclbr(new[] { spec })), 0);
            var loaded = result.Workspace.Stereo[0];
            CollectionAssert.AreEqual(new[] { result.IdMap["C"], result.IdMap["Br"], result.IdMap["Cl"], result.IdMap["F"] }, loaded.Atoms);

            var dir = Path.Combine(Path.GetTempPath(), "drmole-stereo-" + Guid.NewGuid().ToString("N"));
            try
            {
                var file = new DiscoveryFile();
                file.Entries.Add(new DiscoveryRecord
                {
                    Id = "d1", CreatedUtc = "2026-10-31T00:00:00Z", Title = "t", Observation = "o",
                    Workspace = DiscoveryService.ToRecord(result.Workspace),
                });
                Assert.IsTrue(new FileDiscoveryStore(dir).Write(file, out var detail), detail);
                StringAssert.Contains("\"schemaVersion\": " + DiscoveryFile.CurrentSchemaVersion, File.ReadAllText(Path.Combine(dir, "discoveries.json")));
                var read = new FileDiscoveryStore(dir).Read();
                Assert.AreEqual(StoreStatus.Ok, read.Status);
                var graph = DiscoveryService.ToSnapshot(read.File.Entries[0].Workspace);
                Assert.AreEqual(1, graph.Stereo.Count);
                Assert.AreEqual(1, graph.Stereo[0].Sign);
                CollectionAssert.AreEqual(loaded.Atoms, graph.Stereo[0].Atoms);
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }

        static double Angle(Dictionary<string, Vec3> p, string center, string a, string b)
        {
            var c = p[center]; var u = p[a]; var v = p[b];
            double ux = u.X - c.X, uy = u.Y - c.Y, uz = u.Z - c.Z, vx = v.X - c.X, vy = v.Y - c.Y, vz = v.Z - c.Z;
            double cos = (ux * vx + uy * vy + uz * vz) / Math.Sqrt((ux * ux + uy * uy + uz * uz) * (vx * vx + vy * vy + vz * vz));
            return Math.Acos(Math.Max(-1, Math.Min(1, cos))) * 180 / Math.PI;
        }

        [Test]
        public void Solver_InvertsToTheSpecifiedCenter_AndHoldsIt()
        {
            var unit = StereoRules.UnitAt(Chfclbr(), "C");
            int shown = StereoRules.Measure(unit, ChfclbrStart());
            Assert.AreNotEqual(0, shown);
            foreach (var sign in new[] { shown, -shown })
            {
                var g = Chfclbr(new[] { new StereoSpec(unit.Kind, unit.Atoms, sign) });
                var p = ChfclbrStart();
                var r = new GeometrySolver(g, P).Relax(p);
                Assert.AreEqual(GeometryStatus.Converged, r.Status);
                Assert.AreEqual(sign, StereoRules.Measure(unit, p), "configuration follows the specification");
                foreach (var (x, y) in new[] { ("H", "F"), ("H", "Cl"), ("H", "Br"), ("F", "Cl"), ("F", "Br"), ("Cl", "Br") })
                    Assert.AreEqual(Tetrahedral, Angle(p, "C", x, y), 2.0, $"{x}-C-{y}");
            }

            // From a flat start the specified side is chosen, never left to the seed.
            foreach (var sign in new[] { 1, -1 })
            {
                var g = Chfclbr(new[] { new StereoSpec(unit.Kind, unit.Atoms, sign) });
                var flat = new Dictionary<string, Vec3>
                {
                    ["C"] = new Vec3(0, 0, 0), ["H"] = new Vec3(1, 0, 0), ["F"] = new Vec3(0, 1.3, 0),
                    ["Cl"] = new Vec3(-1.7, 0, 0), ["Br"] = new Vec3(0, -1.9, 0),
                };
                new GeometrySolver(g, P).Relax(flat);
                Assert.AreEqual(sign, StereoRules.Measure(unit, flat));
            }
        }

        [Test]
        public void Solver_TurnsCisIntoSpecifiedTrans()
        {
            var unit = StereoRules.UnitAt(Butene(), "C2");
            var trans = Butene(new[] { new StereoSpec(unit.Kind, unit.Atoms, -1) });
            // Cis start: methyls on the same side.
            var p = new Dictionary<string, Vec3>
            {
                ["C1"] = new Vec3(-0.75, 1.3, 0), ["C2"] = new Vec3(0, 0, 0), ["C3"] = new Vec3(1.34, 0, 0), ["C4"] = new Vec3(2.09, 1.3, 0),
                ["H2"] = new Vec3(-0.5, -0.9, 0), ["H3"] = new Vec3(1.84, -0.9, 0),
                ["a1"] = new Vec3(-1.4, 1.7, 0.8), ["b1"] = new Vec3(-1.4, 1.7, -0.8), ["c1"] = new Vec3(-0.4, 2.2, 0),
                ["a4"] = new Vec3(2.7, 1.7, 0.8), ["b4"] = new Vec3(2.7, 1.7, -0.8), ["c4"] = new Vec3(1.8, 2.2, 0),
            };
            var cisUnit = new StereoSpec(unit.Kind, new[] { "C1", "C2", "C3", "C4" }, 1);
            Assert.AreEqual(1, StereoRules.Measure(cisUnit, p), "starts cis");
            var r = new GeometrySolver(trans, P).Relax(p);
            Assert.AreEqual(GeometryStatus.Converged, r.Status);
            Assert.AreEqual(-1, StereoRules.Measure(cisUnit, p), "ends trans");
            Assert.Greater(Angle(p, "C2", "C1", "C3"), 115);
        }

        [Test]
        public void StereoTerms_GradientMatchesFiniteDifferences()
        {
            var t = StereoRules.UnitAt(Chfclbr(), "C");
            var e = StereoRules.UnitAt(Butene(), "C2");
            foreach (var g in new[] { Chfclbr(new[] { t.Mirrored() }), Butene(new[] { new StereoSpec(e.Kind, e.Atoms, 1) }) })
            {
                var rng = new Random(23);
                var p = new Dictionary<string, Vec3>();
                foreach (var atom in g.Atoms) p[atom.Id] = new Vec3(rng.NextDouble() * 1.5, rng.NextDouble() * 1.5, rng.NextDouble() * 1.5);
                var solver = new GeometrySolver(g, P);
                var grad = solver.Gradient(p);
                const double h = 1e-6;
                for (int i = 0; i < g.Atoms.Count; i++)
                {
                    var id = solver.AtomIds[i];
                    for (int axis = 0; axis < 3; axis++)
                    {
                        var v = p[id];
                        var plus = new Dictionary<string, Vec3>(p)
                            { [id] = new Vec3(v.X + (axis == 0 ? h : 0), v.Y + (axis == 1 ? h : 0), v.Z + (axis == 2 ? h : 0)) };
                        var minus = new Dictionary<string, Vec3>(p)
                            { [id] = new Vec3(v.X - (axis == 0 ? h : 0), v.Y - (axis == 1 ? h : 0), v.Z - (axis == 2 ? h : 0)) };
                        double numeric = (solver.Score(plus) - solver.Score(minus)) / (2 * h);
                        Assert.AreEqual(numeric, grad[i * 3 + axis], 1e-5 * (1 + Math.Abs(numeric)), $"{id} axis {axis}");
                    }
                }
            }
        }
    

        // ---------- Recognition ----------

        static CompoundDefinition Entry(string id, MolecularGraph graph) => new CompoundDefinition(id, id, graph,
            new Conformer("angstrom", new Dictionary<string, Vec3>()), null, new[] { "T" }, ReviewState.Draft, null);

        // The graph's own stereo unless other specs are given.
        static ModelSnapshot Model(MolecularGraph g, params StereoSpec[] stereo) =>
            new ModelSnapshot(g.Atoms, g.Bonds, stereo.Length > 0 ? stereo : g.Stereo);

        static string Named(CompoundCatalog catalog, ModelSnapshot model) => catalog.Recognize(model).Compound?.Id;

        [Test]
        public void Recognition_TellsCisFromTrans_WhateverReferenceAtoms()
        {
            var hydrogens = new[] { "H2", "C2", "C3", "H3" };
            var catalog = new CompoundCatalog(new[] {
                Entry("cis", Butene(new[] { new StereoSpec(StereoKind.Alkene, hydrogens, 1) })),
                Entry("trans", Butene(new[] { new StereoSpec(StereoKind.Alkene, hydrogens, -1) })) });
            var g = Butene();
            // Methyls trans means hydrogens trans: one flip per end whose reference differs.
            Assert.AreEqual("trans", Named(catalog, Model(g, new StereoSpec(StereoKind.Alkene, new[] { "C1", "C2", "C3", "C4" }, -1))));
            Assert.AreEqual("trans", Named(catalog, Model(g, new StereoSpec(StereoKind.Alkene, new[] { "C4", "C3", "C2", "C1" }, -1))), "read from the other end");
            Assert.AreEqual("cis", Named(catalog, Model(g, new StereoSpec(StereoKind.Alkene, new[] { "C1", "C2", "C3", "H3" }, -1))));

            Assert.AreEqual(RecognitionStatus.StereoUnspecified, catalog.Recognize(Model(g)).Status);
            var withGeneric = new CompoundCatalog(new[] { Entry("but-2-ene", Butene()), catalog.Compounds[0], catalog.Compounds[1] });
            Assert.AreEqual("but-2-ene", Named(withGeneric, Model(g)), "configuration-free entry names an unspecified model");
            Assert.AreEqual("cis", Named(withGeneric, Model(g, new StereoSpec(StereoKind.Alkene, hydrogens, 1))), "specific entry outranks it");
        }

        [Test]
        public void Recognition_TellsEnantiomers_AgreeingWithMeasuredPose()
        {
            var pose = ChfclbrStart();
            var catalog = new CompoundCatalog(new[] {
                Entry("plus", Chfclbr(new[] { new StereoSpec(StereoKind.Tetrahedral, new[] { "C", "Br", "Cl", "F" }, 1) })),
                Entry("minus", Chfclbr(new[] { new StereoSpec(StereoKind.Tetrahedral, new[] { "C", "Br", "Cl", "F" }, -1) })) });
            string expected = StereoRules.Measure(catalog.Compounds[0].Graph.Stereo[0], pose) == 1 ? "plus" : "minus";
            var ids = new[] { "H", "F", "Cl", "Br" };
            // Every ordered choice of three references, signed as the same pose shows them, names one enantiomer.
            foreach (var a in ids) foreach (var b in ids) foreach (var c in ids)
            {
                if (a == b || b == c || a == c) continue;
                var unit = new StereoSpec(StereoKind.Tetrahedral, new[] { "C", a, b, c }, 1);
                int sign = StereoRules.Measure(unit, pose);
                Assert.AreEqual(expected, Named(catalog, Model(Chfclbr(), new StereoSpec(unit.Kind, unit.Atoms, sign))), $"{a},{b},{c}");
                Assert.AreNotEqual(expected, Named(catalog, Model(Chfclbr(), new StereoSpec(unit.Kind, unit.Atoms, -sign))), $"mirror {a},{b},{c}");
            }
            var onlyPlus = new CompoundCatalog(new[] { catalog.Compounds[0] });
            Assert.AreEqual(RecognitionStatus.Unsupported, onlyPlus.Recognize(
                Model(Chfclbr(), catalog.Compounds[1].Graph.Stereo[0])).Status, "the other enantiomer is not in the catalog");
        }

        // 2,3-Dichlorobutane: two equivalent centers. With corresponding references, (+,-) is meso.
        static MolecularGraph Dichlorobutane(int s2 = 0, int s3 = 0)
        {
            var atoms = new List<Atom>();
            var bonds = new List<Bond>();
            for (int i = 1; i <= 4; i++) atoms.Add(A("C" + i, Element.C));
            bonds.Add(B("C1", "C2")); bonds.Add(B("C2", "C3")); bonds.Add(B("C3", "C4"));
            foreach (var c in new[] { "C2", "C3" })
            {
                atoms.Add(A("Cl" + c, Element.Cl)); bonds.Add(B(c, "Cl" + c));
                atoms.Add(A("H" + c, Element.H)); bonds.Add(B(c, "H" + c));
            }
            foreach (var c in new[] { "C1", "C4" })
                for (int k = 0; k < 3; k++) { atoms.Add(A(c + "h" + k, Element.H)); bonds.Add(B(c, c + "h" + k)); }
            var stereo = new List<StereoSpec>();
            if (s2 != 0) stereo.Add(new StereoSpec(StereoKind.Tetrahedral, new[] { "C2", "ClC2", "HC2", "C1" }, s2));
            if (s3 != 0) stereo.Add(new StereoSpec(StereoKind.Tetrahedral, new[] { "C3", "ClC3", "HC3", "C4" }, s3));
            return new MolecularGraph(atoms, bonds, stereo);
        }

        [Test]
        public void Recognition_TriesSymmetricMappings_ForMeso()
        {
            var catalog = new CompoundCatalog(new[] {
                Entry("meso", Dichlorobutane(1, -1)), Entry("pp", Dichlorobutane(1, 1)), Entry("mm", Dichlorobutane(-1, -1)) });
            Assert.AreEqual(2, catalog.Compounds[0].Graph.Stereo.Count);
            Assert.AreEqual("meso", Named(catalog, Model(Dichlorobutane(-1, 1))), "same meso form, centers swapped");
            Assert.AreEqual("pp", Named(catalog, Model(Dichlorobutane(1, 1))));
            Assert.AreEqual("mm", Named(catalog, Model(Dichlorobutane(-1, -1))));
            Assert.AreEqual(RecognitionStatus.StereoUnspecified, catalog.Recognize(Model(Dichlorobutane(1))).Status, "one center open");
        }

        static string StereoContent(string stereo) =>
            "{\"schemaVersion\":2,\"elements\":[],\"captions\":[],\"profiles\":[],\"compounds\":[{\"id\":\"chfclbr\"," +
            "\"displayName\":\"CHFClBr\",\"conformerUnit\":\"angstrom\",\"reviewState\":\"Draft\",\"sourceRefs\":[\"T\"]," +
            "\"atoms\":[{\"id\":\"C\",\"element\":\"C\",\"x\":0,\"y\":0,\"z\":0},{\"id\":\"H\",\"element\":\"H\",\"x\":0,\"y\":0,\"z\":1.1}," +
            "{\"id\":\"F\",\"element\":\"F\",\"x\":1.3,\"y\":0,\"z\":-0.4},{\"id\":\"Cl\",\"element\":\"Cl\",\"x\":-0.9,\"y\":1.5,\"z\":-0.6}," +
            "{\"id\":\"Br\",\"element\":\"Br\",\"x\":-1.0,\"y\":-1.6,\"z\":-0.6}]," +
            "\"bonds\":[{\"id\":\"b1\",\"a\":\"C\",\"b\":\"H\"},{\"id\":\"b2\",\"a\":\"C\",\"b\":\"F\"}," +
            "{\"id\":\"b3\",\"a\":\"C\",\"b\":\"Cl\"},{\"id\":\"b4\",\"a\":\"C\",\"b\":\"Br\"}]" +
            stereo + "}]}";

        [Test]
        public void ContentStereo_ParsedAndCheckedAgainstConformer()
        {
            var content = ContentLoader.Parse(StereoContent(",\"stereo\":[{\"kind\":\"Tetrahedral\",\"atoms\":[\"C\",\"Br\",\"Cl\",\"F\"],\"sign\":1}]"));
            Assert.AreEqual(1, content.Catalog.Find("chfclbr").Graph.Stereo.Count);
            Assert.AreEqual(0, ContentLoader.Parse(StereoContent("")).Catalog.Find("chfclbr").Graph.Stereo.Count);
            Assert.Throws<ContentException>(() => ContentLoader.Parse(StereoContent(
                ",\"stereo\":[{\"kind\":\"Tetrahedral\",\"atoms\":[\"C\",\"Br\",\"Cl\",\"F\"],\"sign\":-1}]")), "conformer shows the other sign");
            Assert.Throws<ContentException>(() => ContentLoader.Parse(StereoContent(
                ",\"stereo\":[{\"kind\":\"Tetrahedral\",\"atoms\":[\"H\",\"Br\",\"Cl\",\"F\"],\"sign\":1}]")), "not a stereo unit");
            Assert.Throws<ContentException>(() => ContentLoader.Parse(StereoContent(
                ",\"stereo\":[{\"kind\":\"Square\",\"atoms\":[\"C\",\"Br\",\"Cl\",\"F\"],\"sign\":1}]")), "unknown kind");
        }

        [Test]
        public void BundledCatalog_StillRecognized_AndUnspecifiedSampleExplains()
        {
            var content = ContentLoader.LoadBundled();
            foreach (var compound in content.Catalog.Compounds)
                Assert.AreEqual(compound.Id, Named(content.Catalog, Model(compound.Graph)));
            var spec = StereoRules.UnitAt(Chfclbr(), "C");
            var catalog = new CompoundCatalog(new[] { Entry("plus", Chfclbr(new[] { spec })) });
            var samples = new SampleService(catalog, content.Profiles, new ContentPolicy(true));
            StringAssert.Contains("stereocentre", samples.Create(Model(Chfclbr()), "room").Detail);
        }

        [Test]
        public void BundledButenes_NamedOnlyOnceTheDoubleBondIsSpecified()
        {
            var content = ContentLoader.LoadBundled();
            var cis = content.Catalog.Find("cis-but-2-ene");
            var trans = content.Catalog.Find("trans-but-2-ene");
            Assert.AreEqual(StereoKind.Alkene, cis.Graph.Stereo[0].Kind);
            Assert.AreEqual(1, StereoRules.Measure(cis.Graph.Stereo[0], cis.Conformer.Positions), "conformer methyls cis");
            Assert.AreEqual(-1, StereoRules.Measure(trans.Graph.Stereo[0], trans.Conformer.Positions), "conformer methyls trans");
            // C=C-C angles from the sourced frames (S97/S99).
            Assert.AreEqual(125.4, Angle(cis.Conformer.Positions, "C2", "C1", "C3"), 0.05);
            Assert.AreEqual(123.8, Angle(trans.Conformer.Positions, "C1", "C2", "C4"), 0.05);

            // A user-built but-2-ene with its own ids: unspecified until the double bond is set.
            var g = Butene();
            Assert.AreEqual(RecognitionStatus.StereoUnspecified, content.Catalog.Recognize(Model(g)).Status);
            Assert.AreEqual("cis-but-2-ene", Named(content.Catalog, Model(g, new StereoSpec(StereoKind.Alkene, new[] { "H2", "C2", "C3", "H3" }, 1))),
                "hydrogens cis means methyls cis");
            Assert.AreEqual("trans-but-2-ene", Named(content.Catalog, Model(g, new StereoSpec(StereoKind.Alkene, new[] { "C1", "C2", "C3", "H3" }, 1))),
                "a methyl cis to the far hydrogen means methyls trans");
            Assert.AreEqual("cis-but-2-ene", Named(content.Catalog, Model(g, new StereoSpec(StereoKind.Alkene, new[] { "C1", "C2", "C3", "C4" }, 1))));

            // The two isomers carry distinct sourced boiling points.
            Assert.AreEqual(276.87, content.Profile(cis.BehaviorProfileId).TransitionTemperatureK, 1e-6);
            Assert.AreEqual(274.03, content.Profile(trans.BehaviorProfileId).TransitionTemperatureK, 1e-6);
        }

        static double Angle(IReadOnlyDictionary<string, Vec3> p, string a, string b, string c)
        {
            Vec3 u = p[a], v = p[b], w = p[c];
            double ux = u.X - v.X, uy = u.Y - v.Y, uz = u.Z - v.Z, wx = w.X - v.X, wy = w.Y - v.Y, wz = w.Z - v.Z;
            double dot = ux * wx + uy * wy + uz * wz;
            return Math.Acos(dot / Math.Sqrt((ux * ux + uy * uy + uz * uz) * (wx * wx + wy * wy + wz * wz))) * 180 / Math.PI;
        }
    }
}
