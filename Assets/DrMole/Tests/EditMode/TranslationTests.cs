using System;
using System.Collections.Generic;
using System.Linq;
using DrMole.Application;
using DrMole.Content;
using NUnit.Framework;

namespace DrMole.Tests
{
    // Simplified Chinese: the bundled tables are valid, cover every displayed content text, and the translator
    // handles the lab's composed labels (tags, sentences, lists, numbers, built names) without touching symbols.
    public class TranslationTests
    {
        const string Chinese = "zh-Hans";
        static Translator _translator;

        static Translator Zh => _translator ??= new Translator(Chinese, TranslationTable.LoadBundled(Chinese));

        [Test]
        public void BundledTablesLoadAndValidate()
        {
            var entries = TranslationTable.LoadBundled(Chinese);
            Assert.Greater(entries.Count, 1000);
            Assert.AreEqual(entries.Count, entries.Select(e => e.en).Distinct().Count());
        }

        [Test]
        public void EveryDisplayedContentTextHasAnEntry()
        {
            var content = ContentLoader.LoadBundled();
            var texts = new List<string>();
            foreach (GuideStep step in Enum.GetValues(typeof(GuideStep))) texts.Add(content.Captions.For(step));
            foreach (var c in content.Catalog.Compounds) texts.Add(c.DisplayName);
            foreach (var e in content.PeriodicTable) texts.Add(e.Name);
            foreach (var e in content.Experiments)
            {
                texts.Add(e.Title);
                texts.Add(e.Question);
                texts.Add(e.Explanation);
                foreach (var o in e.Objectives)
                {
                    texts.Add(o.Text);
                    texts.AddRange(o.Hints);
                }
            }
            foreach (var r in content.Reactions)
            {
                texts.Add(r.Title);
                texts.Add(r.Explanation);
            }
            foreach (var p in content.Profiles) texts.AddRange(p.Facts.Select(f => f.Text));
            var missing = texts.Where(t => !string.IsNullOrEmpty(t) && !Zh.Has(t)).Distinct().ToList();
            Assert.IsEmpty(missing, "Content without a Chinese entry:\n" + string.Join("\n", missing));
        }

        [TestCase("<b>Settings</b>", "<b>设置</b>")]
        [TestCase("<b>Workbench</b>\n<size=75%>Start labs with the workbench</size>", "<b>工作台</b>\n<size=75%>开始实验时显示工作台</size>")]
        [TestCase("3 of 44 compounds built · 1 discovery saved", "已搭建 3/44 种化合物 · 已保存 1 个发现")]
        [TestCase("Saved Nov 3, 14:22", "保存于 11月3日 14:22")]
        [TestCase("<b>Take an atom:</b> pinch a bright tile on the periodic table and pull. With a controller, point and hold grip.",
            "<b>拿取原子：</b>在元素周期表上捏住一个亮色方块并往外拉。使用手柄时，指向它并按住握持键。")]
        [TestCase("<b>Take an atom.</b> Point at a bright tile on the periodic table, hold grip and pull it out.",
            "<b>拿取原子。</b>用手柄指向元素周期表上的一个亮色方块，按住握持键并把它拉出来。")]
        [TestCase("<b>Menu button: menu</b>", "<b>菜单键：菜单</b>")]
        [TestCase("Made a water sample from your model.", "已用你的模型制成水样品。")]
        [TestCase("Needs 1 more hydrogen, 1 more oxygen.", "还需要1 个氢气、1 个氧气。")]
        [TestCase("In this lab, Na<sup>+</sup>: ionic links to anions (up to 1)", "在这个实验室中，Na<sup>+</sup>：与阴离子形成离子连接（最多 1 个）")]
        [TestCase("<b>Cl</b>  Chlorine", "<b>Cl</b>  氯")]
        [TestCase("H · Hydrogen", "H · 氢")]
        [TestCase("Oxygen · O2", "氧气 · O2")]
        [TestCase("Carbon dioxide · CO2", "二氧化碳 · CO2")]
        [TestCase("Dinitrogen tetraoxide · N2O4", "四氧化二氮 · N2O4")]
        [TestCase("Iron(III) chloride · Cl3Fe", "氯化铁(III) · Cl3Fe")]
        [TestCase("Tetracarbonylnickel(0) · C4NiO4", "四羰基合镍(0) · C4NiO4")]
        [TestCase("2 discoveries match \"water\".", "有 2 个发现与“water”匹配。")]
        [TestCase("<size=90%>Challenge · Suggested after: Boiling vs reacting</size>", "<size=90%>挑战 · 建议先完成：沸腾与反应</size>")]
        public void TranslatesComposedLabels(string english, string expected)
        {
            Assert.AreEqual(expected, Zh.Translate(english));
        }

        // A fact from the content inside a composed sentence is still found sentence by sentence.
        [Test]
        public void ContentSentencesInsideComposedText()
        {
            var text = Zh.Translate("<size=70%>Sodium chloride melts at about 801 °C, so at 25 °C it is a solid. Source S40. This sample stays at that condition.</size>");
            Assert.AreEqual("<size=70%>氯化钠的熔点约为 801 °C，所以在 25 °C 时它是固体。来源：S40。此样品保持在这个条件下。</size>", text);
        }

        [Test]
        public void SubscriptsStayInsideTheirSentence()
        {
            var text = Zh.Translate("<size=75%><b>Hint 3 of 3:</b> H<sub>2</sub> is two H atoms joined by one single bond.</size>");
            Assert.AreEqual("<size=75%><b>提示 3/3：</b> H<sub>2</sub> 是两个 H 原子以一个单键相连。</size>", text);
        }

        [Test]
        public void SymbolsFormulasAndUnknownTextStayAsTheyAre()
        {
            foreach (var symbol in Translator.ElementSymbols) Assert.AreEqual(symbol, Zh.Translate(symbol));
            Assert.AreEqual("C2H6O", Zh.Translate("C2H6O"));
            Assert.AreEqual("<b>English</b> · 中文", Zh.Translate("<b>English</b> · 中文"));
            var missing = new List<string>();
            var translator = new Translator(Chinese, TranslationTable.LoadBundled(Chinese));
            translator.Missing += missing.Add;
            Assert.AreEqual("Something nobody wrote down.", translator.Translate("Something nobody wrote down."));
            CollectionAssert.Contains(missing, "Something nobody wrote down.");
        }

        [Test]
        public void PlaceholderKinds()
        {
            var t = new Translator(Chinese, new[]
            {
                new TranslationEntry { en = "Water", translation = "水" },
                new TranslationEntry { en = "{0:n} left", translation = "还剩 {0} 个" },
                new TranslationEntry { en = "Found \"{0:s}\"", translation = "找到“{0}”" },
                new TranslationEntry { en = "Made {0}", translation = "做了{0}" },
            });
            Assert.AreEqual("还剩 12 个", t.Translate("12 left"));
            Assert.AreEqual("many left", t.Translate("many left"));
            Assert.AreEqual("找到“Water”", t.Translate("Found \"Water\""));
            Assert.AreEqual("做了水", t.Translate("Made water"));
        }

        [TestCase("{\"language\":\"zh-Hans\",\"entries\":[{\"en\":\"A\",\"translation\":\"甲\"},{\"en\":\"A\",\"translation\":\"乙\"}]}")]
        [TestCase("{\"language\":\"zh-Hans\",\"entries\":[{\"en\":\"{0} left\",\"translation\":\"还剩\"}]}")]
        [TestCase("{\"language\":\"zh-Hans\",\"entries\":[{\"en\":\"{1} left\",\"translation\":\"还剩 {1}\"}]}")]
        [TestCase("{\"language\":\"zh-Hans\",\"entries\":[{\"en\":\"{0} left\",\"translation\":\"还剩 {0:n}\"}]}")]
        [TestCase("{\"language\":\"zh-Hans\",\"entries\":[{\"en\":\"{0}\",\"translation\":\"{0}\"}]}")]
        [TestCase("{\"language\":\"fr\",\"entries\":[]}")]
        public void MalformedTablesAreRejected(string json)
        {
            Assert.Throws<ContentException>(() => TranslationTable.Parse(json, Chinese));
        }
    }
}
