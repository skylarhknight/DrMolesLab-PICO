using System.Linq;
using DrMole.Application;
using DrMole.Content;
using NUnit.Framework;

namespace DrMole.Tests
{
    // F02 periodic-table search over the bundled 118-element table.
    public class ElementSearchTests
    {
        LabContent _content;

        [OneTimeSetUp] public void Load() => _content = ContentLoader.LoadBundled();

        string[] Symbols(string query) => ElementSearch.Find(_content.PeriodicTable, query).Select(e => e.Symbol).ToArray();

        [Test]
        public void ExactSymbolComesFirst_CaseInsensitive()
        {
            Assert.AreEqual("Na", Symbols("na")[0]);
            Assert.AreEqual("N", Symbols("N")[0], "Symbol N before names starting with N");
            Assert.Contains("Ne", Symbols("n"), "Prefix matches follow");
        }

        [Test]
        public void NameAndNumber()
        {
            Assert.AreEqual(new[] { "Na" }, Symbols("Sodium"));
            Assert.AreEqual(new[] { "C" }, Symbols("6"));
            Assert.AreEqual(new[] { "Og" }, Symbols(" 118 "));
            Assert.IsEmpty(Symbols("119"));
        }

        [Test]
        public void NamePrefixAndContains()
        {
            var chl = Symbols("chlo");
            Assert.AreEqual("Cl", chl[0]);
            // "gen" is inside hydrogen, nitrogen, oxygen, halogen-free names: contains needs three letters.
            var gen = Symbols("gen");
            CollectionAssert.IsSubsetOf(new[] { "H", "N", "O" }, gen);
            Assert.IsEmpty(Symbols("ge").Where(s => s == "H"), "Two letters do not search inside names");
        }

        [Test]
        public void EmptyOrUnknownFindsNothing()
        {
            Assert.IsEmpty(Symbols(""));
            Assert.IsEmpty(Symbols("   "));
            Assert.IsEmpty(Symbols("zzz"));
            Assert.IsEmpty(Symbols(null));
        }

        [Test]
        public void FamilyGroupsCoverTheSourcesWithoutMovingMetalloidsOrLosingHalogens()
        {
            var categories = _content.PeriodicTable.Select(e => e.Category).Distinct().ToArray();
            CollectionAssert.AreEquivalent(
                new[] { "Alkali metal", "Alkaline earth metal", "Lanthanide", "Actinide", "Transition metal", "Post-transition metal" },
                categories.Where(c => ElementFamilies.Matches(ElementFamilies.Metals, c)));
            CollectionAssert.AreEquivalent(new[] { "Nonmetal", "Halogen", "Noble gas" },
                categories.Where(c => ElementFamilies.Matches(ElementFamilies.Nonmetals, c)));
            CollectionAssert.AreEquivalent(new[] { "Metalloid" }, categories.Where(c =>
                !ElementFamilies.Matches(ElementFamilies.Nonmetals, c) && !ElementFamilies.Matches(ElementFamilies.Metals, c)));
            foreach (var family in categories)
                CollectionAssert.AreEqual(new[] { family }, categories.Where(c => ElementFamilies.Matches(family, c)));
            Assert.IsTrue(categories.All(c => ElementFamilies.Matches(null, c)), "Clearing restores all elements.");
        }
    }
}
