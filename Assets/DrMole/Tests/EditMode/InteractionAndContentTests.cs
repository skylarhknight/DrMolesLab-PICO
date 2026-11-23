using System.Collections.Generic;
using DrMole.Application;
using DrMole.Content;
using DrMole.Domain;
using DrMole.Interaction;
using NUnit.Framework;

namespace DrMole.Tests
{
    // T2 logic: previews never mutate; stale or tracking-interrupted previews never commit.
    public class PreviewGateTests
    {
        GraphEditor _editor;
        PreviewGate _gate;

        [SetUp]
        public void SetUp()
        {
            _editor = new GraphEditor();
            _gate = new PreviewGate(_editor);
        }

        [Test]
        public void Join_PreviewDoesNotMutate_CommitDoes()
        {
            var ids = TestGraphs.AddAtoms(_editor, Element.O, Element.H);
            var rev = _editor.Current.Revision;
            var preview = _gate.ProposeJoin(ids[0], ids[1]);
            Assert.IsNotNull(preview);
            Assert.AreEqual(rev, _editor.Current.Revision);
            Assert.IsTrue(_gate.Commit(preview).Ok);
            Assert.AreEqual(1, _editor.Current.Bonds.Count);
        }

        [Test]
        public void InvalidJoin_NoPreview()
        {
            var ids = TestGraphs.AddAtoms(_editor, Element.H, Element.H, Element.H);
            TestGraphs.Bond(_editor, ids[0], ids[1]);
            Assert.IsNull(_gate.ProposeJoin(ids[0], ids[2]));
        }

        [Test]
        public void StalePreview_DoesNotCommit()
        {
            var ids = TestGraphs.AddAtoms(_editor, Element.O, Element.H, Element.H);
            var preview = _gate.ProposeJoin(ids[0], ids[1]);
            TestGraphs.Bond(_editor, ids[0], ids[2]); // another commit moves the revision
            Assert.IsTrue(_gate.IsStale(preview));
            Assert.AreEqual(ErrorCode.StaleRevision, _gate.Commit(preview).Error);
            Assert.AreEqual(1, _editor.Current.Bonds.Count);
        }

        [Test]
        public void TrackingLoss_CancelsPreview()
        {
            var ids = TestGraphs.AddAtoms(_editor, Element.O, Element.H);
            var preview = _gate.ProposeJoin(ids[0], ids[1]);
            _gate.InvalidateSpace();
            Assert.IsNull(_gate.Active);
            Assert.IsFalse(_gate.Commit(preview).Ok);
            Assert.AreEqual(0, _editor.Current.Bonds.Count);
        }

        [Test]
        public void Detach_CommitsRemoveBond()
        {
            var model = TestGraphs.BuildWater(_editor);
            var preview = _gate.ProposeDetach(model.Bonds[0].Id);
            Assert.IsTrue(_gate.Commit(preview).Ok);
            Assert.AreEqual(3, _editor.Current.Atoms.Count);
            Assert.AreEqual(1, _editor.Current.Bonds.Count);
        }

        [Test]
        public void OnlyOneCommitPerPreview()
        {
            var ids = TestGraphs.AddAtoms(_editor, Element.O, Element.H);
            var preview = _gate.ProposeJoin(ids[0], ids[1]);
            Assert.IsTrue(_gate.Commit(preview).Ok);
            Assert.IsFalse(_gate.Commit(preview).Ok);
        }
    }

    public class ContentTests
    {
        [Test]
        public void BundledContent_LoadsAndIsVerified()
        {
            var content = ContentLoader.LoadBundled();
            Assert.IsNotNull(content.Catalog.Find("water"));
            Assert.IsNotNull(content.Profile("water-liquid-vapor"));
            Assert.AreEqual(System.Enum.GetValues(typeof(Element)).Length, content.Elements.Count);
            CollectionAssert.IsEmpty(content.DraftEntries(), "Release builds require Verified content.");
        }

        [Test]
        public void DataFiles_WithoutReviewState_AreDraft_AndVerifiedNeedsARecord()
        {
            var bundled = ContentLoader.LoadBundled();
            var lab = UnityEngine.Resources.Load<UnityEngine.TextAsset>(ContentLoader.ResourcePath).text;
            var table = UnityEngine.Resources.Load<UnityEngine.TextAsset>(ContentLoader.PeriodicTablePath).text;
            var geometry = UnityEngine.Resources.Load<UnityEngine.TextAsset>(ContentLoader.GeometryPath).text;
            CollectionAssert.Contains(bundled.DataFiles, ("periodic-table", ReviewState.Verified));

            var unreviewed = table.Replace("\"reviewState\": \"Verified\",", "");
            CollectionAssert.Contains(ContentLoader.Parse(lab, unreviewed, geometry).DraftEntries(), "file:periodic-table");

            var unrecorded = geometry.Replace("\"verifiedUtc\": \"2026-11-05\",", "");
            Assert.Throws<ContentException>(() => ContentLoader.Parse(lab, table, unrecorded));
            CollectionAssert.Contains(ContentLoader.Parse(lab, table, geometry.Replace("\"reviewState\": \"Verified\"", "\"reviewState\": \"Draft\""))
                .DraftEntries(), "file:geometry-parameters");
        }

        [Test]
        public void BundledWater_MatchesSourcedGeometryAndBoilingPoint()
        {
            var content = ContentLoader.LoadBundled();
            var water = content.Catalog.Find("water");
            Assert.AreEqual("angstrom", water.Conformer.Unit);
            var o = water.Conformer.Positions["O1"];
            var h = water.Conformer.Positions["H1"];
            double r = System.Math.Sqrt((h.X - o.X) * (h.X - o.X) + (h.Y - o.Y) * (h.Y - o.Y) + (h.Z - o.Z) * (h.Z - o.Z));
            Assert.AreEqual(0.958, r, 0.0005, "S15 r(O-H)");
            Assert.AreEqual(373.17, content.Profile("water-liquid-vapor").TransitionTemperatureK, 0.04, "S14 Tboil");
        }

        [Test]
        public void BundledContent_HasCaptionForEveryStep()
        {
            var content = ContentLoader.LoadBundled();
            foreach (GuideStep step in System.Enum.GetValues(typeof(GuideStep)))
                Assert.IsNotEmpty(content.Captions.For(step), step.ToString());
        }

        [Test]
        public void VerifiedWithoutRecord_Rejected()
        {
            const string json = "{\"schemaVersion\":1,\"elements\":[],\"profiles\":[],\"captions\":[],\"compounds\":[{\"id\":\"x\",\"displayName\":\"X\",\"atoms\":[{\"id\":\"H1\",\"element\":\"H\"}],\"bonds\":[],\"conformerUnit\":\"angstrom\",\"sourceRefs\":[\"S1\"],\"reviewState\":\"Verified\"}]}";
            Assert.Throws<ContentException>(() => ContentLoader.Parse(json));
        }

        [Test]
        public void UnsupportedSchema_Rejected()
        {
            Assert.Throws<ContentException>(() => ContentLoader.Parse("{\"schemaVersion\":3}"));
        }

        [Test]
        public void PeriodicTable_HasAllElementsInDistinctCells()
        {
            var table = ContentLoader.LoadBundled().PeriodicTable;
            Assert.AreEqual(118, table.Count);
            var numbers = new System.Collections.Generic.HashSet<int>();
            var cells = new System.Collections.Generic.HashSet<int>();
            foreach (var e in table)
            {
                Assert.IsTrue(numbers.Add(e.AtomicNumber), e.Symbol);
                Assert.IsTrue(cells.Add(e.Row * 100 + e.Column), e.Symbol);
                Assert.That(e.Column, Is.InRange(1, 18), e.Symbol);
                Assert.IsNotEmpty(e.SourceRef, e.Symbol);
            }
            for (int z = 1; z <= 118; z++) Assert.IsTrue(numbers.Contains(z), z.ToString());
        }

        [Test]
        public void PeriodicTable_BuildableElementsMatchElementCards()
        {
            var content = ContentLoader.LoadBundled();
            int buildable = 0;
            foreach (var e in content.PeriodicTable)
            {
                if (!e.TryGetBuildable(out var element)) continue;
                buildable++;
                var card = content.Card(element);
                Assert.IsNotNull(card, e.Symbol);
                Assert.AreEqual(card.AtomicNumber, e.AtomicNumber, e.Symbol);
                Assert.AreEqual(card.AtomicMass, e.AtomicMass, 1e-6, e.Symbol);
            }
            Assert.AreEqual(System.Enum.GetValues(typeof(Element)).Length, buildable);
        }

        // CHEM06 catalog: [id, Tboil K (source), bond length angstrom (CCCBDB), liquid at 25 °C].
        static readonly object[][] Chem06 =
        {
            new object[] { "ammonia", 239.80, 1.012, false },
            new object[] { "phosphine", 185.40, 1.421, false },
            new object[] { "hydrogen-sulfide", 212.87, 1.336, false },
            new object[] { "hydrogen-selenide", 231.85, 1.460, false },
            new object[] { "hydrogen-fluoride", 292.7, 0.917, false },
            new object[] { "hydrogen-chloride", 188.10, 1.275, false },
            new object[] { "hydrogen-bromide", 206.77, 1.414, false },
            new object[] { "hydrogen-iodide", 238.05, 1.609, false },
            new object[] { "silane", 161.15, 1.480, false },
            new object[] { "boron-trifluoride", 173.25, 1.307, false },
            new object[] { "bromine", 331.95, 2.281, true },
            new object[] { "carbon-tetrachloride", 349.8, 1.767, true },
        };

        [Test]
        public void BundledChem06Compounds_MatchSourcesAndPhaseAtReference()
        {
            var content = ContentLoader.LoadBundled();
            foreach (var row in Chem06)
            {
                var id = (string)row[0];
                var compound = content.Catalog.Find(id);
                Assert.IsNotNull(compound, id);
                Assert.AreEqual(ReviewState.Verified, compound.ReviewState, id);
                foreach (var bond in compound.Graph.Bonds)
                {
                    var a = compound.Conformer.Positions[bond.AtomA];
                    var b = compound.Conformer.Positions[bond.AtomB];
                    double r = System.Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));
                    Assert.AreEqual((double)row[2], r, 0.0015, id + " bond length");
                }
                var profile = content.Profile(compound.BehaviorProfileId);
                Assert.AreEqual((double)row[1], profile.TransitionTemperatureK, 1e-6, id + " Tboil");
                Assert.Less(profile.FindFact("melting-point").Value.Value, 298.15, id + " not solid at 25 °C");
                var phase = profile.Evaluate(profile.Presets["room"]).Phase;
                Assert.AreEqual((bool)row[3] ? Phase.Liquid : Phase.Vapor, phase, id);
            }
        }

        [Test]
        public void BundledCatalog_RecognizesEachCompoundFromItsOwnGraph()
        {
            var content = ContentLoader.LoadBundled();
            foreach (var compound in content.Catalog.Compounds)
            {
                var model = new ModelSnapshot(compound.Graph.Atoms, compound.Graph.Bonds, compound.Graph.Stereo);
                var recognition = content.Catalog.Recognize(model);
                Assert.AreEqual(RecognitionStatus.Recognized, recognition.Status, compound.Id);
                Assert.AreEqual(compound.Id, recognition.Compound.Id, compound.Id + " matches no other entry first");
            }
        }

        [Test]
        public void ReferenceProfile_SolidBelowMeltingPoint()
        {
            // CHEM09: a reference substance whose sourced melting point is above 25 °C is shown as a solid.
            var content = ContentLoader.Parse(ReferenceProfileJson(meltingK: 386.85, transitionK: 457.6));
            var profile = content.Profile("p");
            Assert.AreEqual(Phase.Solid, profile.Evaluate(new Conditions(298.15, 101325)).Phase);
            Assert.AreEqual(Phase.Vapor, profile.Evaluate(new Conditions(500, 101325)).Phase);
        }

        [Test]
        public void ReferenceProfile_MeltingAboveBoiling_Rejected()
        {
            Assert.Throws<ContentException>(() => ContentLoader.Parse(ReferenceProfileJson(meltingK: 400, transitionK: 350)));
        }

        static string ReferenceProfileJson(double meltingK, double transitionK) =>
            "{\"schemaVersion\":1,\"elements\":[],\"compounds\":[],\"captions\":[],\"profiles\":[{\"id\":\"p\",\"version\":1," +
            "\"kind\":\"reference-phase\",\"minTemperatureK\":298.15,\"maxTemperatureK\":298.15,\"pressurePa\":101325," +
            $"\"transitionTemperatureK\":{transitionK},\"presets\":[{{\"id\":\"room\",\"temperatureK\":298.15,\"pressurePa\":101325}}]," +
            $"\"facts\":[{{\"key\":\"melting-point\",\"kind\":\"Measured\",\"value\":{meltingK},\"unit\":\"K\",\"sourceRef\":\"S1\"}}]," +
            "\"reviewState\":\"Draft\"}]}";

        [Test]
        public void PeriodicTable_DuplicateCellRejected()
        {
            const string json = "{\"schemaVersion\":1,\"sourceRef\":\"S18\",\"elements\":[" +
                "{\"atomicNumber\":1,\"symbol\":\"H\",\"row\":1,\"column\":1}," +
                "{\"atomicNumber\":2,\"symbol\":\"He\",\"row\":1,\"column\":1}]}";
            Assert.Throws<ContentException>(() => ContentLoader.ParsePeriodicTable(json));
        }

        [Test]
        public void PeriodicTable_ElementFactsLoadedForAllElements()
        {
            foreach (var e in ContentLoader.LoadBundled().PeriodicTable)
            {
                var f = e.Facts;
                Assert.IsNotEmpty(f.ElectronConfiguration, e.Symbol);
                Assert.AreEqual(e.AtomicNumber, ElectronShells.Sum(new List<int>(f.Shells).ToArray()), e.Symbol);
                Assert.GreaterOrEqual(e.NeutronCount, 0, e.Symbol);
                // Not ordered: arsenic sublimes, so PubChem's melting point (under pressure) exceeds its "boiling" point.
                Assert.That(f.MeltingPointK, Is.EqualTo(-1).Or.GreaterThan(0), e.Symbol);
                Assert.That(f.BoilingPointK, Is.EqualTo(-1).Or.GreaterThan(0), e.Symbol);
            }
            var lu = ContentLoader.LoadBundled().PeriodicTable[70];
            Assert.AreEqual("Lu", lu.Symbol);
            Assert.AreEqual(new[] { 2, 8, 18, 32, 9, 2 }, lu.Facts.Shells);
            Assert.AreEqual(1936, lu.Facts.MeltingPointK, 1e-6);
            Assert.AreEqual(1907, lu.Facts.YearDiscovered);
            Assert.AreEqual(104, lu.NeutronCount);
        }

        [Test]
        public void PeriodicTable_ConfigurationThatMissesElectronsRejected()
        {
            const string json = "{\"schemaVersion\":1,\"sourceRef\":\"S18\",\"elements\":[" +
                "{\"atomicNumber\":3,\"symbol\":\"Li\",\"row\":2,\"column\":1,\"electronConfiguration\":\"[He]2s2\"}]}";
            Assert.Throws<ContentException>(() => ContentLoader.ParsePeriodicTable(json));
        }
    }

    // Element panel Bohr model: electrons per principal shell from a sourced configuration.
    public class ElectronShellsTests
    {
        [TestCase("1s1", new[] { 1 })]
        [TestCase("[Ne]3s1", new[] { 2, 8, 1 })]
        [TestCase("[Ar]4s2 3d6", new[] { 2, 8, 14, 2 })]
        [TestCase("[Kr]4d10", new[] { 2, 8, 18, 18 })]
        [TestCase("[Xe]6s2 4f14 5d1", new[] { 2, 8, 18, 32, 9, 2 })]
        [TestCase("[Rn]7s2 7p6 5f14 6d10 (predicted)", new[] { 2, 8, 18, 32, 32, 18, 8 })]
        public void FromConfiguration_CountsShells(string configuration, int[] expected)
        {
            Assert.AreEqual(expected, ElectronShells.FromConfiguration(configuration));
        }

        [TestCase("")]
        [TestCase("[Zz]1s2")]
        [TestCase("1x2")]
        [TestCase("1s3")]
        public void FromConfiguration_UnreadableIsNull(string configuration)
        {
            Assert.IsNull(ElectronShells.FromConfiguration(configuration));
        }

        [Test]
        public void FromAtomicNumber_FillsInMadelungOrder()
        {
            Assert.AreEqual(new[] { 1 }, ElectronShells.FromAtomicNumber(1));
            Assert.AreEqual(new[] { 2, 8, 8, 2 }, ElectronShells.FromAtomicNumber(20));
            // Real chromium is [Ar]3d5 4s1; the fallback ignores such exceptions, which is why content supplies configurations.
            Assert.AreEqual(new[] { 2, 8, 12, 2 }, ElectronShells.FromAtomicNumber(24));
        }
    }

    public class GuideFlowTests
    {
        [Test]
        public void Tutorial_RequiresRealBondsFreshWaterAndToolActions()
        {
            var editor = new GraphEditor();
            var samples = TestGraphs.Samples();
            var flow = new GuideFlow(editor, samples, new CompoundCatalog(new[] { TestGraphs.WaterCompound() }), "water");
            flow.BeginTutorial();
            flow.NotifyTableTaken();
            Assert.AreEqual(GuideStep.WelcomeMenu, flow.Step);
            flow.NotifyMenuOpened();
            flow.NotifyToolkitOpened();
            flow.NotifyTableTaken();
            var water = TestGraphs.BuildWater(editor);
            Assert.AreEqual(GuideStep.ReadElement, flow.Step);
            flow.NotifyElementInspected();
            var ids = TestGraphs.AddAtoms(editor, Element.H, Element.O);
            Assert.IsFalse(TestGraphs.Bond(editor, ids[0], ids[0]).Ok);
            Assert.AreEqual(GuideStep.MakeBond, flow.Step);
            Assert.IsTrue(TestGraphs.Bond(editor, ids[0], ids[1]).Ok);
            Assert.AreEqual(GuideStep.BreakBond, flow.Step);
            var bond = editor.Current.FindBondBetween(ids[0], ids[1]);
            editor.Apply(new GraphCommand.RemoveBond(bond.Id), editor.Current.Revision);
            Assert.AreEqual(GuideStep.MakeWater, flow.Step);
            TestGraphs.Bond(editor, ids[0], ids[1]);
            Assert.AreEqual(GuideStep.MakeWater, flow.Step, "The water already on the bench does not count.");
            var extra = TestGraphs.AddAtoms(editor, Element.H);
            TestGraphs.Bond(editor, ids[1], extra[0]);
            Assert.AreEqual(GuideStep.TrashAtom, flow.Step);
            flow.NotifyModelInspected();
            Assert.AreEqual(GuideStep.TrashAtom, flow.Step);
            flow.NotifyModelTrashed();
            flow.NotifyModelInspected();
            var sample = samples.Create(water, "room").Sample;
            Assert.AreEqual(GuideStep.TryMaker, flow.Step, "Only the Matter Maker reports its completed sample.");
            flow.NotifySampleMade(sample.Id);
            Assert.AreEqual(GuideStep.TryChamber, flow.Step);
            flow.NotifyTemperatureChanged("missing");
            Assert.AreEqual(GuideStep.TryChamber, flow.Step);
            flow.NotifyTemperatureChanged(sample.Id);
            Assert.AreEqual(GuideStep.Explore, flow.Step);
            flow.Skip();
            Assert.IsTrue(flow.QuietSandbox);
            flow.NotifyMenuOpened();
            Assert.AreEqual(GuideStep.Sandbox, flow.Step);
            flow.Dispose();
        }

        [Test]
        public void Advances_FromCommittedEventsOnly()
        {
            var editor = new GraphEditor();
            var samples = TestGraphs.Samples();
            var catalog = new CompoundCatalog(new[] { TestGraphs.WaterCompound() });
            var flow = new GuideFlow(editor, samples, catalog, "water");

            Assert.AreEqual(GuideStep.PlaceBench, flow.Step);
            flow.NotifyBenchPlaced();
            Assert.AreEqual(GuideStep.TakeAtom, flow.Step);

            var model = TestGraphs.BuildWater(editor);
            Assert.AreEqual(GuideStep.MakeSample, flow.Step);

            var sample = samples.Create(model, "room").Sample;
            Assert.AreEqual(GuideStep.ChangeTemperature, flow.Step);

            samples.SetTemperature(sample.Id, 330);
            Assert.AreEqual(GuideStep.ChangeTemperature, flow.Step, "Still liquid");
            samples.SetTemperature(sample.Id, 380);
            Assert.AreEqual(GuideStep.InspectLens, flow.Step);

            flow.NotifyLensInspected();
            Assert.AreEqual(GuideStep.Sandbox, flow.Step);
            flow.Dispose();
        }

        [Test]
        public void Begin_StartsIntroOrFreePlay_AndSuspendWaits()
        {
            var editor = new GraphEditor();
            var flow = new GuideFlow(editor, TestGraphs.Samples(), new CompoundCatalog(new[] { TestGraphs.WaterCompound() }), "water");
            var steps = new List<GuideStep>();
            flow.GuidanceStepChanged += steps.Add;

            flow.Begin(intro: true);
            Assert.AreEqual(GuideStep.TakeAtom, flow.Step);
            flow.Suspend();
            Assert.AreEqual(GuideStep.PlaceBench, flow.Step, "Start screen: the lab waits");
            flow.Begin(intro: false);
            Assert.AreEqual(GuideStep.Sandbox, flow.Step);
            flow.Replay();
            Assert.AreEqual(GuideStep.TakeAtom, flow.Step, "Replay after Begin skips placement");
            CollectionAssert.AreEqual(new[] { GuideStep.TakeAtom, GuideStep.PlaceBench, GuideStep.Sandbox, GuideStep.TakeAtom }, steps);
            flow.Dispose();
        }

        [Test]
        public void Skip_AndReplay()
        {
            var editor = new GraphEditor();
            var flow = new GuideFlow(editor, TestGraphs.Samples(), new CompoundCatalog(new[] { TestGraphs.WaterCompound() }), "water");
            flow.Skip();
            Assert.AreEqual(GuideStep.Sandbox, flow.Step);
            flow.Replay();
            Assert.AreEqual(GuideStep.PlaceBench, flow.Step);
            flow.NotifyBenchPlaced();
            flow.Replay();
            Assert.AreEqual(GuideStep.TakeAtom, flow.Step, "A placed bench is not placed again");
        }

        static GuideFlow FullFlow(GraphEditor editor, SampleService samples, LabContent content, DiscoveryService discoveries) =>
            new GuideFlow(editor, samples, content.Catalog, "water", discoveries, "ethanol", "dimethyl-ether");

        [Test]
        public void FullIntro_CompareThenSaveThenSandbox()
        {
            var content = ContentLoader.LoadBundled();
            var editor = new GraphEditor();
            var samples = new SampleService(content.Catalog, content.Profiles, new ContentPolicy(allowDraft: false));
            var store = new MemoryStore();
            var discoveries = new DiscoveryService(store, content.Catalog, content.Profiles, new ContentPolicy(allowDraft: false));
            discoveries.Open();
            var flow = FullFlow(editor, samples, content, discoveries);

            flow.NotifyBenchPlaced();
            var water = samples.Create(TestGraphs.BuildWater(editor), "room").Sample;
            samples.SetTemperature(water.Id, 380);
            flow.NotifyLensInspected();
            Assert.AreEqual(GuideStep.Compare, flow.Step);

            var ethanol = editor.Apply(new GraphCommand.AddModel(content.Catalog.Find("ethanol").Graph), editor.Current.Revision);
            samples.Create(editor.Current.ComponentOf(ethanol.CreatedIds[0]), "room");
            Assert.AreEqual(GuideStep.Compare, flow.Step, "Needs both structures");
            var ether = editor.Apply(new GraphCommand.AddModel(content.Catalog.Find("dimethyl-ether").Graph), editor.Current.Revision);
            samples.Create(editor.Current.ComponentOf(ether.CreatedIds[0]), "room");
            Assert.AreEqual(GuideStep.SaveDiscovery, flow.Step);

            var record = new DiscoveryRecord { Workspace = new ModelRecord(), Title = "t", Observation = "o", CreatedUtc = "2026-10-22T00:00:00Z" };
            Assert.IsTrue(discoveries.Save(record).Ok);
            Assert.AreEqual(GuideStep.Sandbox, flow.Step);
            Assert.IsTrue(store.Written.IntroCompleted);
            flow.Dispose();
        }

        [Test]
        public void ReturningUser_SkipsIntroAfterPlacement()
        {
            var content = ContentLoader.LoadBundled();
            var store = new MemoryStore { NextRead = new StoreRead(StoreStatus.Ok, new DiscoveryFile { IntroCompleted = true }) };
            var discoveries = new DiscoveryService(store, content.Catalog, content.Profiles, new ContentPolicy(allowDraft: false));
            discoveries.Open();
            var editor = new GraphEditor();
            var flow = FullFlow(editor, new SampleService(content.Catalog, content.Profiles, new ContentPolicy(false)), content, discoveries);

            Assert.AreEqual(GuideStep.PlaceBench, flow.Step);
            flow.NotifyBenchPlaced();
            Assert.AreEqual(GuideStep.Sandbox, flow.Step);
            flow.Replay();
            Assert.AreEqual(GuideStep.TakeAtom, flow.Step);
        }

        [Test]
        public void ComparisonSample_DoesNotAdvanceWaterSteps()
        {
            var content = ContentLoader.LoadBundled();
            var editor = new GraphEditor();
            var samples = new SampleService(content.Catalog, content.Profiles, new ContentPolicy(allowDraft: false));
            var flow = FullFlow(editor, samples, content, null);
            flow.NotifyBenchPlaced();
            TestGraphs.BuildWater(editor);
            Assert.AreEqual(GuideStep.MakeSample, flow.Step);

            var ethanol = editor.Apply(new GraphCommand.AddModel(content.Catalog.Find("ethanol").Graph), editor.Current.Revision);
            samples.Create(editor.Current.ComponentOf(ethanol.CreatedIds[0]), "room");
            Assert.AreEqual(GuideStep.MakeSample, flow.Step);
        }
    }

    // On-device English text uses only the bundled Latin font's static atlas: the dynamic fallback atlas is cleared
    // on build, so glyphs outside it can drop out at runtime. Chinese text (the translation tables and the language
    // button's own name) renders from the bundled Noto Sans SC subset, whose atlas LabText builds at runtime.
    public class GlyphCoverageTests
    {
        const string Atlas = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        const string ChineseFont = "DrMoleFonts/NotoSansSC-Regular";

        static HashSet<int> StaticAtlas()
        {
            var have = new HashSet<int>();
            foreach (System.Text.RegularExpressions.Match m in
                     System.Text.RegularExpressions.Regex.Matches(System.IO.File.ReadAllText(Atlas), @"m_Unicode: (\d+)"))
                have.Add(int.Parse(m.Groups[1].Value));
            Assert.Greater(have.Count, 90, "atlas glyph table not found");
            return have;
        }

        static System.Func<int, bool> ChineseGlyphs()
        {
            var font = UnityEngine.Resources.Load<UnityEngine.Font>(ChineseFont);
            Assert.IsNotNull(font, "bundled Chinese font");
            Assert.AreEqual(UnityEngine.TextCore.LowLevel.FontEngineError.Success,
                UnityEngine.TextCore.LowLevel.FontEngine.LoadFontFace(font));
            return code => UnityEngine.TextCore.LowLevel.FontEngine.TryGetGlyphIndex((uint)code, out var glyph) && glyph != 0;
        }

        static bool Wide(int code) => code >= 0x2E80;

        [Test]
        public void DisplayedText_UsesOnlyStaticAtlasGlyphs()
        {
            var have = StaticAtlas();
            var chinese = ChineseGlyphs();
            var files = new List<string> { "Assets/DrMole/Content/Resources/DrMoleContent/lab-content.json" };
            foreach (var dir in new[] { "Assets/DrMole/Application", "Assets/DrMole/Presentation", "Assets/DrMole/App" })
                if (System.IO.Directory.Exists(dir))
                    files.AddRange(System.IO.Directory.GetFiles(dir, "*.cs", System.IO.SearchOption.AllDirectories));

            var missing = new List<string>();
            foreach (var file in files)
            {
                var text = System.IO.File.ReadAllText(file);
                // Review notes are never shown in the lab.
                text = System.Text.RegularExpressions.Regex.Replace(text, "\"verifiedBy\": \"[^\"]*\"", "");
                text = System.Text.RegularExpressions.Regex.Replace(text, @"\\u([0-9a-fA-F]{4})",
                    m => ((char)System.Convert.ToInt32(m.Groups[1].Value, 16)).ToString());
                foreach (var ch in text)
                    if (ch > 127 && !have.Contains(ch) && !(Wide(ch) && chinese(ch)))
                        missing.Add($"U+{(int)ch:X4} '{ch}' in {file}");
            }
            Assert.IsEmpty(missing, string.Join("\n", new HashSet<string>(missing)));
        }

        // Every character a translation shows is in the static Latin atlas or the bundled Chinese font, so a new
        // translation never shows empty boxes on the headset.
        [Test]
        public void Translations_UseOnlyBundledGlyphs()
        {
            var have = StaticAtlas();
            var chinese = ChineseGlyphs();
            var missing = new HashSet<string>();
            foreach (var entry in TranslationTable.LoadBundled("zh-Hans"))
            {
                var text = entry.translation;
                for (int i = 0; i < text.Length; i++)
                {
                    int code = char.IsHighSurrogate(text[i]) && i + 1 < text.Length ? char.ConvertToUtf32(text[i], text[++i]) : text[i];
                    if (code > 127 && !have.Contains(code) && !chinese(code)) missing.Add($"U+{code:X4} in '{entry.en}'");
                }
            }
            Assert.IsEmpty(missing, string.Join("\n", missing));
        }
    }
}
