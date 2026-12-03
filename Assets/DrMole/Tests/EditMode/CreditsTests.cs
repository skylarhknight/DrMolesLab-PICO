using System.Linq;
using System.Text.RegularExpressions;
using DrMole.Content;
using NUnit.Framework;
using UnityEngine;

namespace DrMole.Tests
{
    // F18: the in-app credits list every chemistry source the shipped content cites (regenerate with
    // tools/credits/generate_credits.py), and name the software the targets ship.
    public class CreditsTests
    {
        [Test]
        public void Credits_CoverEveryCitedContentSource()
        {
            var credits = CreditsData.LoadBundled();
            var listed = credits.sources.Select(s => s.id).ToHashSet();
            foreach (var path in new[] { ContentLoader.ResourcePath, ContentLoader.PeriodicTablePath, ContentLoader.GeometryPath })
            {
                var text = Resources.Load<TextAsset>(path).text;
                foreach (Match m in Regex.Matches(text, "\"sourceRefs?\"\\s*:\\s*(\\[[^\\]]*\\]|\"[^\"]*\")"))
                    foreach (Match id in Regex.Matches(m.Groups[1].Value, "[SC]\\d{2,3}"))
                        Assert.IsTrue(listed.Contains(id.Value), $"{path} cites {id.Value}, missing from credits.json");
            }
            foreach (var s in credits.sources)
            {
                Assert.IsNotEmpty(s.title, s.id);
                StringAssert.StartsWith("http", s.url, s.id);
            }
        }

        [Test]
        public void Credits_NameShippedSoftwareAndFont()
        {
            var credits = CreditsData.LoadBundled();
            var names = string.Join("|", credits.software.Select(s => s.name));
            StringAssert.Contains("PICO", names);
            StringAssert.Contains("Meta XR", names);
            StringAssert.Contains("Liberation Sans", names);
            StringAssert.Contains("Noto Sans SC", names);
            StringAssert.Contains("Fredoka", names);
            Assert.IsTrue(credits.software.All(s => !string.IsNullOrEmpty(s.license)));
        }

        [Test]
        public void Credits_RejectAnotherSchema() =>
            Assert.Throws<ContentException>(() => CreditsData.Parse("{\"schemaVersion\":2,\"software\":[],\"sources\":[]}"));
    }
}
