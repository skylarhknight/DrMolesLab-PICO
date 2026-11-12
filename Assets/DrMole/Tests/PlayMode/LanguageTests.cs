using System.Collections;
using DrMole.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DrMole.Tests
{
    // Interface language: labels render translated while their text stays English, Chinese glyphs come from the
    // bundled font, and switching back restores English in place.
    public class LanguageTests
    {
        GameObject _root;

        [TearDown]
        public void TearDown()
        {
            LabText.Use(LabText.English);
            if (_root != null) Object.Destroy(_root);
        }

        [UnityTest]
        public IEnumerator LabelsSwitchLanguageInPlace()
        {
            _root = new GameObject("Language Test");
            var label = Shapes.Label("Label", _root.transform, Vector3.zero, "<b>Settings</b>");
            yield return null;
            label.ForceMeshUpdate();
            Assert.AreEqual("Settings", label.GetParsedText());

            LabText.Use(LabText.ChineseSimplified);
            Assert.IsNull(LabText.Problem);
            Assert.AreEqual(LabText.ChineseSimplified, LabText.Current);
            yield return null;
            label.ForceMeshUpdate();
            Assert.AreEqual("<b>Settings</b>", label.text, "code keeps the English text");
            Assert.AreEqual("设置", label.GetParsedText());
            var first = label.textInfo.characterInfo[0];
            Assert.AreEqual('设', first.character);
            Assert.IsNotNull(first.fontAsset);
            StringAssert.Contains("Noto Sans SC", first.fontAsset.name, "the glyph comes from the bundled Chinese font");

            LabText.Use(LabText.English);
            yield return null;
            label.ForceMeshUpdate();
            Assert.AreEqual("Settings", label.GetParsedText());
        }

        [Test]
        public void SystemLanguageChoosesTheDefault()
        {
            Assert.AreEqual(LabText.ChineseSimplified, LabText.Resolve("", SystemLanguage.ChineseSimplified));
            Assert.AreEqual(LabText.ChineseSimplified, LabText.Resolve("", SystemLanguage.Chinese));
            Assert.AreEqual(LabText.English, LabText.Resolve("", SystemLanguage.ChineseTraditional));
            Assert.AreEqual(LabText.English, LabText.Resolve("", SystemLanguage.German));
            Assert.AreEqual(LabText.English, LabText.Resolve(LabText.English, SystemLanguage.ChineseSimplified));
            Assert.AreEqual(LabText.ChineseSimplified, LabText.Resolve(LabText.ChineseSimplified, SystemLanguage.English));
        }

        [Test]
        public void TypedTextSkipsTranslation()
        {
            _root = new GameObject("Language Test");
            var label = Shapes.Label("Typed", _root.transform, Vector3.zero, "Water");
            LabText.Attach(label, translate: false);
            LabText.Use(LabText.ChineseSimplified);
            label.ForceMeshUpdate();
            Assert.AreEqual("Water", label.GetParsedText());
            Assert.AreEqual("还剩 12 个", LabText.T("12 left"));
        }
    }
}
