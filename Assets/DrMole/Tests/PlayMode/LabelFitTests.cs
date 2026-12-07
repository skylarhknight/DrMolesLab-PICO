#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DrMole.App;
using DrMole.Domain;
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
            // These suites cover the optional cradle and sample tools, which the shipped lab leaves out.
            LabBootstrap.CradleOverride = LabBootstrap.SampleToolsOverride = true;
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
            LabBootstrap.CradleOverride = LabBootstrap.SampleToolsOverride = false;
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
        void Shot(string name, Transform target, float distance, Vector3 offset = default, bool fromHead = false, Transform isolate = null,
            int width = 1200, int height = 900)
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
            const int reviewLayer = 29;
            var layers = new Dictionary<GameObject, int>();
            var rt = RenderTexture.GetTemporary(width, height, 24);
            var previous = RenderTexture.active;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            try
            {
                if (isolate != null)
                {
                    cam.cullingMask = 1 << reviewLayer;
                    foreach (var renderer in isolate.GetComponentsInChildren<Renderer>())
                    {
                        var part = renderer.gameObject;
                        if (layers.ContainsKey(part)) continue;
                        layers.Add(part, part.layer);
                        part.layer = reviewLayer;
                    }
                }
                cam.targetTexture = rt;
                cam.aspect = (float)width / height;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                File.WriteAllBytes(Path.Combine(folder, _combo + "-" + name + ".png"), tex.EncodeToPNG());
            }
            finally
            {
                foreach (var entry in layers) entry.Key.layer = entry.Value;
                cam.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                Object.Destroy(go);
                Object.Destroy(tex);
            }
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
            Button("Title New Lab").Press();
            if (Button("Confirm Start New") != null) Button("Confirm Start New").Press();
            yield return Page("name", null);
            var keyboard = title.GetComponentInChildren<PokeKeyboard>();
            foreach (char c in "my chemistry lab") keyboard.Type(c);
            keyboard.Submit();
            yield return Page("mode", null);
            _lab.Title.Open();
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

            // Populated instruments expose more text than their empty shells: cover the actual experiment flow.
            ctx.Guide.Skip();
            kit.StowAll();
            kit.Ensure(ToolId.ThermalChamber);
            var maker = kit.Get(ToolId.MatterMaker).GetComponent<MatterMaker>();
            var added = ctx.Editor.Apply(new GraphCommand.AddModel(ctx.Content.Catalog.Find("sodium-chloride").Graph), ctx.Editor.Current.Revision);
            Assert.IsTrue(added.Ok);
            yield return Frames(3);
            var saltModel = ctx.Workspace.Models.First(m => m.Contains(added.CreatedIds[0]));
            saltModel.transform.position += maker.transform.Find("Pad Top").position - saltModel.Centroid();
            yield return new WaitForSecondsRealtime(1.1f);
            Assert.IsNotNull(maker.SampleId);
            var chamber = kit.Get(ToolId.ThermalChamber).transform;
            Check("sample chamber loaded", chamber, null);
            Shot("sample-chamber-loaded", chamber, .65f, new Vector3(-.03f, .13f, -.03f), true, chamber);

            kit.Ensure(ToolId.WhyLens);
            var lens = ctx.LabRoot.GetComponentInChildren<WhyLens>(true);
            lens.enabled = false;
            lens.Inspector.Show(saltModel);
            yield return Frames(2);
            Check("lens summary", lens.transform, null);
            Shot("lens-summary", lens.transform, .55f, new Vector3(.1f, 0, 0), false, lens.transform);
            lens.Inspector.ShowDetails(true);
            yield return Frames(2);
            Check("lens details", lens.transform, null);
            Shot("lens-details", lens.transform, .65f, new Vector3(.1f, -.03f, 0), false, lens.transform);
            lens.Inspector.Show(null);
            lens.enabled = true;

            kit.Ensure(ToolId.DiscoveryCabinet);
            var cabinet = kit.Get(ToolId.DiscoveryCabinet).GetComponent<DiscoveryCabinet>();
            cabinet.RequestSave();
            yield return Frames(3);
            cabinet.Preview(ctx.Discoveries.Entries.Last().Id);
            yield return Frames(2);
            var preview = cabinet.transform.Find("Discovery Preview");
            Check("discovery preview", preview, preview.Find("Board"));
            Shot("discovery-preview", preview, .55f, default, false, preview);
            for (int page = 0; cabinet.PreviewSection != "Sources" && page < 30; page++)
            {
                Button("Discovery Details").Press();
                yield return new WaitForSecondsRealtime(.4f);
            }
            Assert.AreEqual("Sources", cabinet.PreviewSection);
            yield return Frames(2);
            Check("discovery sources", preview, preview.Find("Board"));
            Shot("discovery-sources", preview, .55f, default, false, preview);

            kit.StowAll();
            kit.Ensure(ToolId.Guide);
            var guide = kit.Get(ToolId.Guide).GetComponent<GuidePanel>();
            guide.Ask();
            guide.Speech.FinishSpeech();
            yield return Frames(2);
            Check("help actions", guide.transform.Find("Help Actions"), null);
            Shot("ask-dr-mole", guide.transform, .8f, new Vector3(0, .1f, 0), false, guide.transform);
            guide.Speech.CloseButton.Press();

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

        // Check the rendered characters of every element against its own tile, including localized names.
        void CheckTileLabels(Transform board)
        {
            float halfSide = board.Find("Buildable Alkali metal Tiles").GetComponent<MeshFilter>().sharedMesh.bounds.extents.x;
            foreach (var row in _lab.Context.Content.PeriodicTable.GroupBy(e => e.Row))
            {
                var symbols = board.Find("Row " + row.Key).GetComponent<TextMeshPro>();
                var numbers = board.Find("Numbers " + row.Key).GetComponent<TextMeshPro>();
                var names = board.Find("Names " + row.Key).GetComponent<TextMeshPro>();
                symbols.ForceMeshUpdate();
                numbers.ForceMeshUpdate();
                names.ForceMeshUpdate();
                int symbolIndex = 0, numberIndex = 0, nameIndex = 0;
                foreach (var element in row.OrderBy(e => e.Column))
                {
                    var center = board.InverseTransformPoint(board.Find("Tile " + element.Symbol).position);
                    var face = new Box { XMin = center.x - halfSide, XMax = center.x + halfSide,
                        YMin = center.y - halfSide, YMax = center.y + halfSide, Valid = true };
                    var symbol = GlyphBox(symbols, element.Symbol, ref symbolIndex);
                    var number = GlyphBox(numbers, element.AtomicNumber.ToString(), ref numberIndex);
                    var name = GlyphBox(names, LabText.T(element.Name), ref nameIndex);
                    Assert.IsTrue(Inside(name, face, Tolerance), $"{_combo} {element.Name} {name} outside face {face}");
                    Assert.Zero(Overlap(name, symbol), $"{_combo} {element.Name} overlaps its symbol");
                    Assert.Zero(Overlap(name, number), $"{_combo} {element.Name} overlaps its atomic number");
                    Assert.IsTrue(Inside(symbol, face, Tolerance), $"{_combo} {element.Symbol} symbol {symbol} outside face {face}");
                    Assert.IsTrue(Inside(number, face, Tolerance), $"{_combo} {element.Symbol} number {number} outside face {face}");
                    Assert.Zero(Overlap(symbol, number), $"{_combo} {element.Symbol} number overlaps symbol");
                }
                Assert.AreEqual(nameIndex, names.textInfo.characterCount, $"{_combo} extra name glyphs in row {row.Key}");
            }

            Box GlyphBox(TextMeshPro label, string expected, ref int index)
            {
                var box = new Box();
                for (int i = 0; i < expected.Length; i++)
                {
                    int scalar = char.ConvertToUtf32(expected, i);
                    if (char.IsHighSurrogate(expected[i])) i++;
                    Assert.Less(index, label.textInfo.characterCount, $"{_combo} {label.name} truncated {expected}");
                    var glyph = label.textInfo.characterInfo[index++];
                    Assert.IsTrue(glyph.isVisible, $"{_combo} {label.name} missing U+{scalar:X} in {expected}");
                    // TMP's character field is UTF-16. Rutherfordium and other Chinese names use supplementary glyphs.
                    Assert.AreEqual((uint)scalar, glyph.textElement.unicode, $"{_combo} {label.name} glyph {index} in {expected}");
                    box = Add(box, board.InverseTransformPoint(label.transform.TransformPoint(glyph.bottomLeft)));
                    box = Add(box, board.InverseTransformPoint(label.transform.TransformPoint(glyph.topRight)));
                }
                return box;
            }
        }

        [UnityTest]
        public IEnumerator PeriodicTableLegendFitsInBothLanguagesAndTextSizes()
        {
            yield return BootToTitle();
            _lab.NewLab();
            var kit = _lab.Context.Toolkit;
            kit.StowAll();
            kit.Ensure(ToolId.PeriodicTable);
            var tool = kit.Get(ToolId.PeriodicTable);
            var table = tool.GetComponent<PeriodicTable>();
            var board = tool.transform.Find("Board");
            var legend = board.Find("Family Legend");
            Assert.IsNotNull(legend);
            var search = board.Find("Table Search");
            var tallKey = legend.Find("Key Post-transition metal").GetComponentInChildren<TextMeshPro>();
            _problems.Clear();
            foreach (var language in LabText.Languages)
                foreach (int size in new[] { 0, LabSettings.TextScales.Length - 1 })
                {
                    _lab.Settings.Language = language;
                    _lab.Settings.TextSize = size;
                    _combo = language + "-" + LabSettings.TextSizeNames[size].ToLowerInvariant();
                    yield return Frames(2);
                    Check("Family legend", legend, null);
                    Check("Table search", search, null);
                    // Build fallback-font submeshes before the capture assigns its isolated rendering layer.
                    CheckTileLabels(board);
                    Assert.AreEqual(LabText.T("Search"), search.GetComponentInChildren<TextMeshPro>().GetParsedText());
                    // Frame the complete grid from its detached rows to the group numbers.
                    var top = TextBox(board.Find("Groups").GetComponent<TextMeshPro>(), board);
                    float bottom = board.Find("Tile Lr").localPosition.y - PeriodicTable.Pitch / 2;
                    float left = TextBox(board.Find("Period 1").GetComponent<TextMeshPro>(), board).XMin;
                    float right = board.InverseTransformPoint(board.Find("Tile He").position).x + PeriodicTable.Pitch / 2;
                    var center = new Vector3((left + right) / 2, (top.YMax + bottom) / 2, 0);
                    const int width = 1728, height = 1080;
                    float visibleWidth = (right - left) / .88f;
                    float distance = visibleWidth / (2 * Mathf.Tan(25 * Mathf.Deg2Rad) * width / height);
                    void Capture(string name) => Shot(name, board, distance, center, isolate: tool.transform, width: width, height: height);
                    Capture("periodic-table-open");
                    if (language == LabText.English && size == 0)
                    {
                        var detailCenter = (board.Find("Tile Rf").localPosition + board.Find("Tile Os").localPosition) * .5f;
                        Shot("periodic-table-detail", board, .16f, detailCenter, isolate: tool.transform, width: width, height: height);
                        legend.Find("Group Metals").GetComponent<PokeButton>().Press();
                        Capture("periodic-table-metals");
                        table.SetFilter(null);
                    }
                    CheckKeyDirection(language);
                }
            _lab.Settings.Language = LabText.English;
            yield return Frames(2);
            CheckKeyDirection(LabText.English);
            CheckTileLabels(board);
            Assert.IsEmpty(_problems, string.Join("\n", _problems));
            // Show the space between the live tiles against the packaged room, from the user's eye position.
            _lab.Settings.TextSize = 0;
            _combo = "en-normal";
            _lab.Settings.VirtualLab = true;
            yield return Frames(3);
            Assert.IsTrue(_lab.Environment.gameObject.activeInHierarchy);
            var bench = kit.Bench;
            Assert.AreEqual(BenchMode.Digital, bench.Mode);
            bench.ConfirmPlacement();
            var contact = tool.transform.InverseTransformPoint(tool.BasePoint);
            var placed = bench.transform.TransformPoint(new Vector3(.015f, -contact.y, .07f));
            kit.Place(ToolId.PeriodicTable, kit.Frame.InverseTransformPoint(placed), -8f);
            Assert.AreSame(bench.transform, tool.transform.parent, "Table rests on the confirmed virtual workbench");
            var head = Camera.main.transform;
            var controllers = new List<(Transform pose, Vector3 position, Quaternion rotation)>();
            try
            {
                // In an Editor session both untracked controller models default to the camera origin.
                foreach (bool leftHand in new[] { true, false })
                {
                    if (HandPoses.TryGetController(leftHand, out _)) continue;
                    var controller = head.parent.Find(leftHand ? "Left Controller" : "Right Controller");
                    if (controller == null) continue;
                    controllers.Add((controller, controller.localPosition, controller.localRotation));
                    float side = leftHand ? -1f : 1f;
                    controller.localPosition = new Vector3(side * .28f, -.45f, .04f);
                    controller.localRotation = Quaternion.Euler(55f, side * 45f, 0);
                }
                yield return Frames(3);
                var center = Vector3.up * (board.Find("Groups").localPosition.y * .50f);
                float eyeDistance = Vector3.Distance(head.position, board.TransformPoint(center));
                Shot("periodic-table-vr", board, eyeDistance, center, fromHead: true, width: 1728, height: 1080);
            }
            finally
            {
                foreach (var (pose, position, rotation) in controllers) pose.SetLocalPositionAndRotation(position, rotation);
                _lab.Settings.VirtualLab = false;
            }

            void CheckKeyDirection(string language)
            {
                tallKey.ForceMeshUpdate();
                bool upright = language == LabText.ChineseSimplified;
                var glyphs = tallKey.textInfo.characterInfo.Take(tallKey.textInfo.characterCount).Where(g => g.isVisible).ToArray();
                Assert.IsNotEmpty(glyphs);
                Vector3 InBoard(Vector3 v) => board.InverseTransformPoint(tallKey.transform.TransformPoint(v));
                foreach (var glyph in glyphs)
                {
                    var up = (InBoard(glyph.topLeft) - InBoard(glyph.bottomLeft)).normalized;
                    Assert.Greater(Vector3.Dot(upright ? Vector3.up : Vector3.right, up), .99f, language + " glyph direction");
                }
                if (!upright) return;
                Assert.AreEqual(LabText.T("Post-transition metals"), new string(glyphs.Select(g => g.character).ToArray()));
                for (int i = 1; i < glyphs.Length; i++)
                {
                    var center = InBoard((glyphs[i].topRight + glyphs[i].bottomLeft) * .5f);
                    var previous = InBoard((glyphs[i - 1].topRight + glyphs[i - 1].bottomLeft) * .5f);
                    Assert.Less(center.y, previous.y, "Chinese family name reads from top to bottom");
                    float glyphWidth = Vector3.Distance(InBoard(glyphs[i].topLeft), InBoard(glyphs[i].topRight));
                    Assert.Less(Mathf.Abs(center.x - previous.x), glyphWidth * .5f, "Han glyphs share one column");
                }
            }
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
