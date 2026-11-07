using System.IO;
using DrMole.Application;
using DrMole.Content;
using DrMole.Platform.Common;
using NUnit.Framework;

namespace DrMole.Tests
{
    // F12 compound log (discovery schema 6): found compounds persist, older files read as none found, and a
    // read-only store still counts them for the session.
    public class CompoundLogTests
    {
        string _dir;
        LabContent _content;

        [OneTimeSetUp] public void Load() => _content = ContentLoader.LoadBundled();
        [SetUp] public void SetUp() => _dir = Path.Combine(Path.GetTempPath(), "drmole-log-" + System.Guid.NewGuid().ToString("N"));
        [TearDown] public void TearDown() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        DiscoveryService Service()
        {
            var service = new DiscoveryService(new FileDiscoveryStore(_dir), _content.Catalog, _content.Profiles, new ContentPolicy(false));
            service.Open();
            return service;
        }

        [Test]
        public void MarkFound_FirstTimeOnly_AndPersists()
        {
            var service = Service();
            Assert.IsTrue(service.MarkFound("water"));
            Assert.IsFalse(service.MarkFound("water"), "Already in the log");
            Assert.IsTrue(service.MarkFound("ethanol"));
            var again = Service();
            CollectionAssert.AreEqual(new[] { "water", "ethanol" }, again.FoundCompounds);
            Assert.IsTrue(again.IsFound("ethanol"));
            Assert.AreEqual(6, DiscoveryFile.CurrentSchemaVersion);
        }

        [Test]
        public void Schema5File_ReadsAsNoneFound_AndKeepsEverythingElse()
        {
            Directory.CreateDirectory(_dir);
            File.WriteAllText(Path.Combine(_dir, "discoveries.json"),
                "{\"schemaVersion\":5,\"ruleVersion\":1,\"introCompleted\":true,\"completedExperiments\":[\"make-water\"],\"entries\":[]}");
            var service = Service();
            CollectionAssert.IsEmpty(service.FoundCompounds);
            Assert.IsTrue(service.IntroCompleted);
            Assert.IsTrue(service.IsExperimentCompleted("make-water"));
            Assert.IsTrue(service.MarkFound("water"));
            var read = new FileDiscoveryStore(_dir).Read();
            Assert.AreEqual(6, read.File.SchemaVersion, "Written forward as schema 6");
            CollectionAssert.AreEqual(new[] { "make-water" }, read.File.CompletedExperiments);
        }

        [Test]
        public void NewerFile_IsNotOverwritten_ButTheSessionStillCounts()
        {
            Directory.CreateDirectory(_dir);
            var path = Path.Combine(_dir, "discoveries.json");
            File.WriteAllText(path, "{\"schemaVersion\":99,\"entries\":[]}");
            var service = Service();
            Assert.IsTrue(service.MarkFound("water"));
            Assert.IsTrue(service.IsFound("water"));
            StringAssert.Contains("99", File.ReadAllText(path), "Newer file untouched");
        }
    }
}
