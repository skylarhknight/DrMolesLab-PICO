#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DrMole.App;
using DrMole.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DrMole.Tests
{
    // F15/F20: every panel's text fits in English and Simplified Chinese at Normal and Largest text size. Text is
    // measured in each panel's plane: a button's label stays inside its button, labels stay on the panel's
    // board, and no label overlaps another label or another button. Renders go to artifacts/language-fit/.
    public class LabelFitTests
    {
        const string ScenePath = "Assets/Scenes/LabMain.unity";
        const float Tolerance = 0.0015f;
        static readonly string[] IntPrefs = { LabSettings.WorkbenchKey, LabSettings.IntroKey, LabSettings.NameLabelsKey,
            LabSettings.HintsKey, LabSettings.LargeTextKey, LabSettings.TextSizeKey, LabSettings.VirtualLabKey };

        LabBootstrap _lab;
        SimulatedSurface _savedSurface;
        int[] _savedPrefs;
        string _savedLanguage;
        string _sessionDir;
        readonly List<string> _problems = new List<string>();
        readonly List<string> _shrunk = new List<string>();
        string _combo;

        struct Box
        {
            public float XMin, XMax, YMin, YMax;
            public bool Valid;
            public float Width => XMax - XMin;
            public float Height => YMax - YMin;
            public override string ToString() => $"[{XMin:0.000},{XMax:0.000}]x[{YMin:0.000},{YMax:0.000}]";
        }

        IEnumerator BootToTitle()
        {
            _savedSurface = SimulatedSurfaceSource.EditorMode;
            _savedPrefs = IntPrefs.Select(k => PlayerPrefs.GetInt(k, -1)).ToArray();
            _savedLanguage = PlayerPrefs.HasKey(LabSettings.LanguageKey) ? PlayerPrefs.GetString(LabSettings.LanguageKey) : null;
            SimulatedSurfaceSource.EditorMode = SimulatedSurface.Denied;
            foreach (var key in IntPrefs) PlayerPrefs.DeleteKey(key);
            PlayerPrefs.SetInt(LabSettings.IntroKey, 0);
            PlayerPrefs.SetInt(LabSettings.NameLabelsKey, 1);
            _sessionDir = Path.Combine(Path.GetTempPath(), "drmole-labelfit-" + System.Guid.NewGuid().ToString("N"));
            LabBootstrap.SessionDirectoryOverride = _sessionDir;
            LabBootstrap.DiscoveryDirectoryOverride = _sessionDir;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 120 && (_lab == null || _lab.Title == null || !_lab.Title.IsOpen); i++)
            {
                _lab = Object.FindFirstObjectByType<LabBootstrap>();
                yield return null;
            }
            Assert.IsTrue(_lab != null && _lab.Title.IsOpen, "Start screen shown");
        }

        [TearDown]
        public void TearDown()
        {
            if (_savedPrefs == null) return;
            SimulatedSurfaceSource.EditorMode = _savedSurface;
            LabBootstrap.SessionDirectoryOverride = null;
            LabBootstrap.DiscoveryDirectoryOverride = null;
            for (int i = 0; i < IntPrefs.Length; i++)
            {
                if (_savedPrefs[i] < 0) PlayerPrefs.DeleteKey(IntPrefs[i]);
                else PlayerPrefs.SetInt(IntPrefs[i], _savedPrefs[i]);
            }
            if (_savedLanguage == null) PlayerPrefs.DeleteKey(LabSettings.LanguageKey);
            else PlayerPrefs.SetString(LabSettings.LanguageKey, _savedLanguage);
            LabText.Use(LabText.English);
            Shapes.TextScale = 1f;
            if (Directory.Exists(_sessionDir)) Directory.Delete(_sessionDir, true);
            _savedPrefs = null;
        }

        static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        static PokeButton Button(string name) =>
            Object.FindObjectsByType<PokeButton>(FindObjectsSortMode.None).FirstOrDefault(b => b.name == name);

        // ---------- Measuring ----------

        static Box Add(Box box, Vector3 p)
        {
            if (!box.Valid) return new Box { XMin = p.x, XMax = p.x, YMin = p.y, YMax = p.y, Valid = true };
            box.XMin = Mathf.Min(box.XMin, p.x);
            box.XMax = Mathf.Max(box.XMax, p.x);
            box.YMin = Mathf.Min(box.YMin, p.y);
            box.YMax = Mathf.Max(box.YMax, p.y);
            return box;
        }

        static Box TextBox(TMP_Text text, Transform space)
        {
            text.ForceMeshUpdate();
            var box = new Box();
            if (text.textInfo == null || text.textInfo.characterCount == 0) return box;
            var b = text.textBounds;
            if (b.size.x <= 0f || b.size.y <= 0f) return box;
            foreach (var x in new[] { b.min.x, b.max.x })
                foreach (var y in new[] { b.min.y, b.max.y })
                    box = Add(box, space.InverseTransformPoint(text.transform.TransformPoint(new Vector3(x, y, b.center.z))));
            return box;
        }

        static Box CubeBox(Transform cube, Transform space)
        {
            var box = new Box();
            foreach (var x in new[] { -0.5f, 0.5f })
                foreach (var y in new[] { -0.5f, 0.5f })
                    box = Add(box, space.InverseTransformPoint(cube.TransformPoint(new Vector3(x, y, 0f))));
            return box;
        }

        static bool Inside(Box inner, Box outer, float tolerance) =>
            inner.XMin >= outer.XMin - tolerance && inner.XMax <= outer.XMax + tolerance &&
            inner.YMin >= outer.YMin - tolerance && inner.YMax <= outer.YMax + tolerance;

        static float Overlap(Box a, Box b)
        {
            float w = Mathf.Min(a.XMax, b.XMax) - Mathf.Max(a.XMin, b.XMin);
            float h = Mathf.Min(a.YMax, b.YMax) - Mathf.Max(a.YMin, b.YMin);
            return w > Tolerance && h > Tolerance ? w * h : 0f;
        }

        static string Short(string text)
        {
            var plain = System.Text.RegularExpressions.Regex.Replace(text ?? "", "<[^>]*>", "").Replace("\n", " ⏎ ");
            return plain.Length > 60 ? plain.Substring(0, 57) + "..." : plain;
        }

        static string Shown(TMP_Text text) => Short(text.GetParsedText());

        // Measures one panel: root's local XY plane, its board (a unit cube scaled to the panel) when it has one.
        void Check(string panel, Transform root, Transform board)
        {
            var labels = root.GetComponentsInChildren<TMP_Text>()
                .Where(t => t.gameObject.activeInHierarchy && t.enabled && !string.IsNullOrEmpty(t.text))
                .Select(t => (text: t, box: TextBox(t, root), button: t.GetComponentInParent<PokeButton>()))
                .Where(l => l.box.Valid).ToList();
            var buttons = root.GetComponentsInChildren<PokeButton>()
                .Where(b => b.gameObject.activeInHierarchy && b.transform.Find("Cap") != null)
                .Select(b => (button: b, box: CubeBox(b.transform.Find("Cap"), root))).ToList();
            var boardBox = board != null ? CubeBox(board, root) : new Box();
            // At Normal size a fitted label shows at its authored size; shrinking is for long text and larger sizes.
            if (_combo.EndsWith("-normal"))
                foreach (var l in labels)
                {
                    var fit = l.text.GetComponent<FitLabel>();
                    if (fit != null && l.text.fontSize < fit.Max * 0.97f)
                        _shrunk.Add($"{_combo} | {panel} | {l.text.name}: \"{Shown(l.text)}\" | {l.text.fontSize / fit.Max:0.00} of its size");
                }

            foreach (var l in labels)
            {
                if (l.button != null && buttons.Any(b => b.button == l.button))
                {
                    // In the button's own plane: some stations tilt their controls.
                    var space = l.button.transform;
                    var text = TextBox(l.text, space);
                    var cap = CubeBox(space.Find("Cap"), space);
                    if (!Inside(text, cap, Tolerance))
                        Problem(panel, "button", l.text, $"text {text.Width:0.000}x{text.Height:0.000} in button {cap.Width:0.000}x{cap.Height:0.000}");
                }
                else if (boardBox.Valid && !Inside(l.box, boardBox, Tolerance))
                    Problem(panel, "off board", l.text, $"text {l.box} board {boardBox}");
            }
            for (int i = 0; i < labels.Count; i++)
            {
                for (int j = i + 1; j < labels.Count; j++)
                {
                    if (labels[i].button != null && labels[i].button == labels[j].button) continue;
                    if (Overlap(labels[i].box, labels[j].box) > 0f)
                        Problem(panel, "overlap", labels[i].text, "with \"" + Shown(labels[j].text) + "\"");
                }
                foreach (var b in buttons)
                    if (b.button != labels[i].button && Overlap(labels[i].box, b.box) > 0f)
                        Problem(panel, "covers button", labels[i].text, b.button.name);
            }
        }

        void Problem(string panel, string kind, TMP_Text text, string detail) =>
            _problems.Add($"{_combo} | {panel} | {kind} | {text.name}: \"{Shown(text)}\" | {detail}");

        // From the user's side of the panel: along its facing for boards, from the head for free-standing tools.
        void Shot(string name, Transform target, float distance, Vector3 offset = default, bool fromHead = false)
        {
            var folder = Path.GetFullPath("artifacts/language-fit");
            Directory.CreateDirectory(folder);
            var go = new GameObject("Fit Camera");
            var cam = go.AddComponent<Camera>();
            cam.stereoTargetEye = StereoTargetEyeMask.None;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.13f, 0.15f);
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.01f;
            var look = target.position + target.TransformVector(offset);
            var dir = target.forward;
            if (fromHead && Camera.main != null)
                dir = (look - Camera.main.transform.position).normalized;
            go.transform.position = look - dir * distance;
            go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            var rt = new RenderTexture(1200, 900, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1200, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1200, 900), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(folder, _combo + "-" + name + ".png"), tex.EncodeToPNG());
            Object.Destroy(go);
            Object.Destroy(rt);
            Object.Destroy(tex);
        }

        // ---------- Visiting every panel ----------

        IEnumerator TitlePages()
        {
            var title = _lab.Title.transform;
            var board = title.Find("Board");
            IEnumerator Page(string name, string button)
            {
                if (button != null)
                {
                    Button(button).Press();
                    yield return new WaitForSecondsRealtime(0.4f);
                }
                yield return Frames(2);
                Check("title " + name, title, board);
                Shot("title-" + name, title, 0.55f);
            }
            _lab.Title.Open();
            yield return Page("main", null);
            yield return Page("settings", "Title Settings");
            yield return Page("sound", "Settings Sound");
            Button("Sound Back").Press();
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Page("access", "Settings Access");
            yield return Page("room", "Access Room");
            _lab.Title.Open();
            yield return Page("log", "Title Compound Log");
            foreach (var tab in new[] { "Help", "Privacy", "Credits", "Sources" })
            {
                _lab.Title.OpenAbout(tab);
                yield return Frames(2);
                Check("title about " + tab, title, board);
                Shot("title-about-" + tab.ToLowerInvariant(), title, 0.55f);
            }
        }

        IEnumerator LabPanels()
        {
            _lab.NewLab();
            yield return Frames(3);
            var ctx = _lab.Context;
            var kit = ctx.Toolkit;

            var panel = ctx.LabRoot.GetComponentsInChildren<ToolkitPanel>(true).Single();
            panel.Open();
            yield return Frames(2);
            Check("toolkit", panel.transform, null);
            Shot("toolkit", panel.transform, 0.5f);
            panel.Close();

            _lab.Library.Open();
            yield return Frames(2);
            Check("experiments", _lab.Library.transform, null);
            Shot("experiments", _lab.Library.transform, 0.6f, new Vector3(0, -0.15f, 0));
            _lab.Library.Close();

            kit.StowAll();
            kit.Ensure(ToolId.PeriodicTable);
            var table = kit.Get(ToolId.PeriodicTable).GetComponent<PeriodicTable>();
            yield return Frames(2);
            foreach (int z in new[] { 1, 26, 104 })
            {
                table.Inspect(z);
                yield return Frames(2);
                var element = ctx.LabRoot.GetComponentsInChildren<ElementPanel>(true).FirstOrDefault(p => p.gameObject.activeInHierarchy);
                if (element == null) continue;
                Check("element " + z, element.transform, element.transform.Find("Back"));
                Shot("element-" + z, element.transform, 0.45f, new Vector3(0, -0.15f, 0));
                element.Close();
            }
            table.Search("ch");
            yield return Frames(2);
            Shot("periodic-table", table.transform, 0.6f, new Vector3(0, 0.12f, 0.05f), true);

            foreach (var id in new[] { ToolId.ReactionStation, ToolId.DiscoveryCabinet, ToolId.ComparisonStand, ToolId.ThermalChamber })
            {
                kit.StowAll();
                kit.Ensure(id);
                yield return Frames(3);
                var tool = kit.Get(id).transform;
                Check(id.ToString(), tool, null);
                Shot(id.ToString(), tool, 0.5f, new Vector3(0, 0.15f, 0), true);
            }

            _lab.StartExperiment("bond-order-gases");
            ctx.Experiments.RequestHint();
            ctx.Experiments.RequestHint();
            ctx.Experiments.RequestHint();
            yield return Frames(3);
            kit.StowAll();
            kit.Ensure(ToolId.Guide);
            yield return Frames(3);
            var bubble = ctx.LabRoot.GetComponentsInChildren<DrMoleSpeechBubble>(true).Single();
            Shot("guide-hint", bubble.Face, 0.65f, default, true);
            ctx.Experiments.Quit();
            _lab.ReturnToTitle();
            yield return Frames(2);
        }

        // F20: the start screen's button and the Settings row both switch the language, show it and remember it.
        [UnityTest]
        public IEnumerator Language_FromTheStartScreenAndFromSettings()
        {
            yield return BootToTitle();
            _lab.Settings.Language = LabText.English;
            yield return null;
            Assert.AreEqual("<b>English</b> · 中文", _lab.Title.LanguageText);

            Button("Title Language").Press();
            yield return null;
            Assert.AreEqual(LabText.ChineseSimplified, LabText.Current);
            Assert.AreEqual(LabText.ChineseSimplified, PlayerPrefs.GetString(LabSettings.LanguageKey));
            Assert.AreEqual("English · <b>中文</b>", _lab.Title.LanguageText);
            var newLab = Button("Title New Lab").GetComponentInChildren<TextMeshPro>();
            newLab.ForceMeshUpdate();
            Assert.AreEqual("新建实验室", newLab.GetParsedText());
            Assert.AreEqual("New Lab", newLab.text, "code still sees English");

            Button("Title Settings").Press();
            yield return null;
            var row = Button("Settings Language");
            Assert.AreEqual("简体中文", row.Text);
            row.Press();
            yield return null;
            Assert.AreEqual(LabText.English, LabText.Current);
            Assert.AreEqual(LabText.English, PlayerPrefs.GetString(LabSettings.LanguageKey));
            Assert.AreEqual("English", row.Text);
            Assert.AreEqual("<b>English</b> · 中文", _lab.Title.LanguageText);
        }

        [UnityTest]
        public IEnumerator EveryPanelFitsInBothLanguagesAndTextSizes()
        {
            yield return BootToTitle();
            foreach (var language in LabText.Languages)
                foreach (int size in new[] { 0, LabSettings.TextScales.Length - 1 })
                {
                    _lab.Settings.Language = language;
                    _lab.Settings.TextSize = size;
                    _combo = language + "-" + LabSettings.TextSizeNames[size].ToLowerInvariant();
                    yield return Frames(2);
                    yield return TitlePages();
                    yield return LabPanels();
                }
            var report = new StringBuilder();
            foreach (var p in _problems) report.AppendLine(p);
            Directory.CreateDirectory(Path.GetFullPath("artifacts/language-fit"));
            File.WriteAllText(Path.GetFullPath("artifacts/language-fit/report.txt"), report.ToString());
            File.WriteAllLines(Path.GetFullPath("artifacts/language-fit/shrunk-at-normal.txt"), _shrunk.Distinct());
            Assert.IsEmpty(_problems, "Text that does not fit:\n" + report);
        }
    }
}
#endif
