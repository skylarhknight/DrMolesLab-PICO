#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DrMole.App;
using DrMole.Application;
using DrMole.Interaction;
using DrMole.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Object = UnityEngine.Object;

namespace DrMole.Tests
{
    // Real LabMain presentation and XRI events. Captures verify Editor appearance;
    // headset stereo, reach, legibility and frame timing still require device review.
    public class VillageLabStyleTests
    {
        const string ToolboxCaptureDirectory = "artifacts/toolbox-cartoon-icons";
        static readonly string[] Prefs = { LabSettings.WorkbenchKey, LabSettings.LeftHandedKey, LabSettings.IntroKey,
            LabSettings.NameLabelsKey, LabSettings.HintsKey, LabSettings.HintsDoneKey, LabSettings.LargeTextKey,
            LabSettings.TextSizeKey, LabSettings.ReducedMotionKey, LabSettings.SeatedKey, LabSettings.ShortReachKey, LabSettings.ElectronViewKey,
            LabSettings.CaptionSizeKey, LabSettings.VirtualLabKey, LabSettings.MutedKey };
        readonly string _folder = Path.GetFullPath("artifacts/village-lab");
        LabBootstrap _lab;
        LabContext _ctx;
        Toolkit _kit;
        GameObject _objects;
        XRInteractionManager _manager;
        FeedbackTestInteractor _hand;
        SimulatedSurface _savedSurface;
        int[] _savedPrefs;
        float _savedVolume, _savedTextScale, _savedCaptionScale, _savedWorkHeight;
        bool _savedReduced, _hadWorkHeight;
        string _sessionDirectory;

        [UnitySetUp]
        public IEnumerator Boot()
        {
            _savedSurface = SimulatedSurfaceSource.EditorMode;
            _savedPrefs = Prefs.Select(key => PlayerPrefs.GetInt(key, -1)).ToArray();
            _savedVolume = AudioListener.volume;
            _savedTextScale = Shapes.TextScale;
            _savedCaptionScale = Shapes.CaptionScale;
            _savedReduced = LabMotion.Reduced;
            _hadWorkHeight = PlayerPrefs.HasKey(LabSettings.WorkHeightKey);
            _savedWorkHeight = PlayerPrefs.GetFloat(LabSettings.WorkHeightKey);
            foreach (string key in Prefs) PlayerPrefs.SetInt(key, 0);
            PlayerPrefs.SetFloat(LabSettings.WorkHeightKey, 0f);
            SimulatedSurfaceSource.EditorMode = SimulatedSurface.Denied;
            _sessionDirectory = Path.Combine(Path.GetTempPath(), "drmole-village-" + Guid.NewGuid().ToString("N"));
            LabBootstrap.SessionDirectoryOverride = LabBootstrap.DiscoveryDirectoryOverride = _sessionDirectory;
            // These suites cover the optional cradle and sample tools, which the shipped lab leaves out.
            LabBootstrap.CradleOverride = LabBootstrap.SampleToolsOverride = true;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/LabMain.unity", new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 120 && (_lab == null || _lab.Title == null || !_lab.Title.IsOpen); i++)
            {
                _lab = Object.FindFirstObjectByType<LabBootstrap>();
                yield return null;
            }
            Assert.IsNotNull(_lab?.Context);
            Assert.IsTrue(_lab.Title.IsOpen);
            _ctx = _lab.Context;
            _kit = _ctx.Toolkit;
            _objects = new GameObject("Village Lab review objects");
            _manager = Object.FindFirstObjectByType<XRInteractionManager>();
            Assert.IsNotNull(_manager);
            var hand = new GameObject("Village style test hand");
            hand.transform.SetParent(_objects.transform, false);
            _hand = hand.AddComponent<FeedbackTestInteractor>();
            _hand.interactionManager = _manager;
            AudioListener.volume = 0f;
            Directory.CreateDirectory(_folder);
            yield return Frames(2);
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_hand != null) { _hand.Target = null; _hand.Selecting = false; }
            if (_ctx?.Trash != null) _ctx.Trash.Cancel();
            Object.Destroy(_objects);
            yield return null;
            SimulatedSurfaceSource.EditorMode = _savedSurface;
            LabBootstrap.SessionDirectoryOverride = LabBootstrap.DiscoveryDirectoryOverride = null;
            LabBootstrap.CradleOverride = LabBootstrap.SampleToolsOverride = false;
            if (_savedPrefs != null)
                for (int i = 0; i < Prefs.Length; i++)
                {
                    if (_savedPrefs[i] < 0) PlayerPrefs.DeleteKey(Prefs[i]);
                    else PlayerPrefs.SetInt(Prefs[i], _savedPrefs[i]);
                }
            if (_hadWorkHeight) PlayerPrefs.SetFloat(LabSettings.WorkHeightKey, _savedWorkHeight);
            else PlayerPrefs.DeleteKey(LabSettings.WorkHeightKey);
            AudioListener.volume = _savedVolume;
            Shapes.TextScale = _savedTextScale;
            Shapes.CaptionScale = _savedCaptionScale;
            LabMotion.Reduced = _savedReduced;
            if (_sessionDirectory != null && Directory.Exists(_sessionDirectory)) Directory.Delete(_sessionDirectory, true);
        }

        static IEnumerator Frames(int count) { for (int i = 0; i < count; i++) yield return null; }
        static PokeButton Button(Transform root, string name) => root.GetComponentsInChildren<PokeButton>(true).Single(b => b.name == name);

        void Press(PokeButton button)
        {
            Assert.IsTrue(button.gameObject.activeInHierarchy, button.name);
            var target = button.GetComponent<XRSimpleInteractable>();
            Assert.AreSame(_manager, target.interactionManager);
            _hand.Target = target;
            _hand.Selecting = true;
            _manager.SelectEnter((IXRSelectInteractor)_hand, (IXRSelectInteractable)target);
            _hand.Target = null;
            _hand.Selecting = false;
            if (target.isSelected) _manager.SelectExit((IXRSelectInteractor)_hand, (IXRSelectInteractable)target);
        }

        static float Luminance(Color color)
        {
            var linear = color.linear;
            return .2126f * linear.r + .7152f * linear.g + .0722f * linear.b;
        }

        static void Contrast(TextMeshPro text, Color background)
        {
            float a = Luminance(text.color), b = Luminance(background);
            Assert.GreaterOrEqual((Mathf.Max(a, b) + .05f) / (Mathf.Min(a, b) + .05f), 4.5f,
                text.name + " must retain readable foreground/background contrast.");
            text.ForceMeshUpdate();
            Assert.Greater(text.textInfo.characterCount, 0, text.name);
        }

        static void PaperLabel(TextMeshPro text, Renderer paper)
        {
            Assert.AreEqual("Village UI Paper", paper.sharedMaterial.name);
            Assert.Less(Luminance(text.color), .15f, text.name + " must use dark ink on paper.");
            Contrast(text, paper.sharedMaterial.color);
        }

        static void AssertRoundedButton(PokeButton button)
        {
            var cap = button.transform.Find("Cap");
            Assert.IsNotNull(cap);
            var target = button.GetComponent<XRSimpleInteractable>();
            // LabMain's real ray can already be over a button after the player-loop frames.
            Assert.AreEqual(target.isHovered ? "Village UI Mint" : "Village UI Leaf", cap.GetComponent<Renderer>().sharedMaterial.name);
            var mesh = cap.GetComponent<MeshFilter>().sharedMesh;
            Assert.Greater(mesh.vertexCount, 24, "The visible cap must have rounded corners, rather than the original cube.");
            Assert.That(mesh.bounds.size.x, Is.EqualTo(1f).Within(.001f));
            Assert.That(mesh.bounds.size.y, Is.EqualTo(1f).Within(.001f));
            Assert.That(mesh.bounds.size.z, Is.EqualTo(1f).Within(.001f));
            var collider = cap.GetComponent<BoxCollider>();
            Assert.IsNotNull(collider, "Rounding the visual cap must retain the box used for pokes.");
            Assert.AreEqual(Vector3.zero, collider.center);
            Assert.AreEqual(Vector3.one, collider.size);
            CollectionAssert.AreEqual(new[] { collider }, target.colliders);
            var filter = button.GetComponent<XRPokeFilter>();
            Assert.AreSame(collider, filter.pokeCollider);
            Assert.AreSame(target, filter.pokeInteractable);
            Contrast(button.GetComponentInChildren<TextMeshPro>(true), cap.GetComponent<Renderer>().sharedMaterial.color);
        }

        [UnityTest]
        public IEnumerator TitleAndToolkit_KeepReadablePaperLabelsAndRealPokeActions()
        {
            var title = _lab.Title.transform;
            PaperLabel(title.Find("Main/Title").GetComponent<TextMeshPro>(), title.Find("Board").GetComponent<Renderer>());
            foreach (var button in title.GetComponentsInChildren<PokeButton>()) AssertRoundedButton(button);
            SaveCapture(new[] { title }, "title.png", title.rotation);

            var settings = Button(title, "Title Settings");
            var target = settings.GetComponent<XRSimpleInteractable>();
            var cap = settings.transform.Find("Cap").GetComponent<Renderer>();
            _hand.Target = target;
            _manager.HoverEnter((IXRHoverInteractor)_hand, (IXRHoverInteractable)target);
            Assert.AreEqual("Village UI Mint", cap.sharedMaterial.name);
            Contrast(settings.GetComponentInChildren<TextMeshPro>(), cap.sharedMaterial.color);
            _manager.HoverExit((IXRHoverInteractor)_hand, (IXRHoverInteractable)target);
            _hand.Target = null;
            Assert.AreEqual("Village UI Leaf", cap.sharedMaterial.name);
            Contrast(settings.GetComponentInChildren<TextMeshPro>(), cap.sharedMaterial.color);
            Press(settings);
            yield return Frames(2);
            Assert.IsTrue(title.Find("Settings").gameObject.activeSelf);
            PaperLabel(title.Find("Settings/Heading").GetComponent<TextMeshPro>(), title.Find("Board").GetComponent<Renderer>());
            Press(Button(title, "Settings Back"));
            Press(Button(title, "Title New Lab"));
            Press(Button(title, "Key x"));
            Press(Button(title, "Key Done"));
            Press(Button(title, "New Lab Sandbox"));
            yield return Frames(2);
            Assert.IsFalse(_lab.Title.IsOpen, "The rounded button still starts the real lab through XRI.");

            var panel = _ctx.LabRoot.GetComponentsInChildren<ToolkitPanel>(true).Single();
            panel.Open();
            yield return Frames(2);
            var board = panel.transform.Find("Board").GetComponent<Renderer>();
            PaperLabel(panel.transform.Find("Title").GetComponent<TextMeshPro>(), board);
            var selectedName = panel.GetComponentsInChildren<TextMeshPro>(true).Single(label => label.name == "Selected Tool");
            var take = Button(panel.transform, "Toolkit Take");
            var away = Button(panel.transform, "Toolkit Away");
            AssertRoundedButton(take);
            selectedName.ForceMeshUpdate();
            StringAssert.StartsWith(_kit.Get(Toolkit.InstrumentIds[0]).Title, selectedName.GetParsedText());
            var initialVisibility = _kit.All.Select(tool => tool.IsOut).ToArray();
            var cards = Toolkit.InstrumentIds.Select(id => panel.transform.Find("Card " + id)).ToArray();
            Assert.AreEqual(6, cards.Length);
            Assert.AreEqual(3, cards.Select(card => Mathf.RoundToInt(card.localPosition.x * 10000f)).Distinct().Count());
            Assert.AreEqual(2, cards.Select(card => Mathf.RoundToInt(card.localPosition.y * 10000f)).Distinct().Count());
            foreach (var tool in Toolkit.InstrumentIds.Select(_kit.Get))
            {
                var card = panel.transform.Find("Card " + tool.Id);
                Assert.IsNull(card.Find("Back"), "The inventory uses open icon slots, not individual cards.");
                Assert.IsTrue(card.GetComponentsInChildren<TextMeshPro>().Any(label => label.text == tool.Title),
                    tool.Id + " needs a persistent name without waiting for hover.");
                var select = Button(card, "Select " + tool.Id);
                Assert.IsNotNull(select.GetComponent<Tooltip>(), tool.Id + " needs a hover explanation.");
                Assert.AreEqual(1, card.GetComponentsInChildren<PokeButton>(true).Length);
                var selector = select.GetComponent<XRSimpleInteractable>();
                var pokeCollider = select.transform.Find("Cap").GetComponent<BoxCollider>();
                Assert.AreSame(pokeCollider, selector.colliders.Single());
                Assert.AreSame(pokeCollider, select.GetComponent<XRPokeFilter>().pokeCollider);
                Assert.IsFalse(pokeCollider.GetComponent<Renderer>().enabled, "The hit target is not a visible button card.");
                Press(select);
                selectedName.ForceMeshUpdate();
                StringAssert.StartsWith(tool.Title, selectedName.GetParsedText(), tool.Id + " must select the matching action target.");
                PaperLabel(selectedName, board);
                Assert.AreEqual(tool.IsOut ? "Bring here" : "Take out", take.Text);
                Assert.AreEqual(tool.IsOut, away.gameObject.activeSelf);
                Assert.IsTrue(card.Find("Selected Mark").gameObject.activeSelf);
                Assert.IsTrue(card.Find("Highlight").gameObject.activeSelf);
                Assert.AreEqual(tool.IsOut, card.Find("Out Mark").gameObject.activeSelf);
                Assert.AreEqual(1, cards.Count(slot => slot.Find("Selected Mark").gameObject.activeSelf));
            }
            CollectionAssert.AreEqual(initialVisibility, _kit.All.Select(tool => tool.IsOut).ToArray(),
                "Selecting an icon changes the action target without taking out or stowing any tool.");

            _kit.PutAway(ToolId.ThermalChamber);
            yield return new WaitForSecondsRealtime(.4f); // The same selection button was pressed in the inventory sweep.
            Press(Button(panel.transform, "Select ThermalChamber"));
            Assert.AreEqual("Take out", take.Text);
            Assert.IsFalse(away.gameObject.activeSelf);

            // Reopen through the real lifecycle to start with fresh dwell clocks, even
            // when LabMain's controller ray happened to hover this slot during the sweep.
            panel.Close();
            panel.Open();
            var hoverButton = Button(panel.transform, "Select ThermalChamber");
            var hoverTarget = hoverButton.GetComponent<XRSimpleInteractable>();
            var tooltip = hoverButton.GetComponent<Tooltip>();
            _hand.Target = hoverTarget;
            _manager.HoverEnter((IXRHoverInteractor)_hand, (IXRHoverInteractable)hoverTarget);
            yield return Frames(1);
            yield return new WaitForSecondsRealtime(.3f);
            Assert.IsFalse(tooltip.IsVisible, "An inventory explanation must wait for half a second of continuous hover.");
            yield return new WaitForSecondsRealtime(.4f);
            Assert.IsTrue(tooltip.IsVisible);
            var tipCard = GameObject.Find("[DrMole] Tooltips/Tooltip Select ThermalChamber").transform;
            var tipText = tipCard.Find("Text").GetComponent<TextMeshPro>();
            StringAssert.Contains(_kit.Get(ToolId.ThermalChamber).Title, tipText.text);
            StringAssert.Contains(_kit.Get(ToolId.ThermalChamber).Blurb, tipText.text);
            StringAssert.Contains("In toolbox", tipText.text);
            SaveCapture(new[] { panel.transform, tipCard }, "toolkit-tooltip.png", panel.transform.rotation,
                Path.GetFullPath(ToolboxCaptureDirectory));
            _lab.Settings.LargeText = true;
            yield return Frames(2);
            selectedName.ForceMeshUpdate();
            tipText.ForceMeshUpdate();
            Assert.IsFalse(selectedName.isTextOverflowing, "The selected tool and status must fit at the supported larger text size.");
            Assert.IsFalse(tipText.isTextOverflowing, "The hover explanation must resize for larger text.");
            SaveCapture(new[] { panel.transform, tipCard }, "toolkit-large-text.png", panel.transform.rotation,
                Path.GetFullPath(ToolboxCaptureDirectory));
            _lab.Settings.LargeText = false;
            _manager.HoverExit((IXRHoverInteractor)_hand, (IXRHoverInteractable)hoverTarget);
            _hand.Target = null;

            Press(take);
            yield return Frames(2);
            Assert.IsTrue(_kit.IsOut(ToolId.ThermalChamber));
            Assert.AreEqual("Bring here", take.Text);
            Assert.IsTrue(away.gameObject.activeSelf);
            var chamber = _kit.Get(ToolId.ThermalChamber);
            chamber.transform.position += Vector3.right * 2f;
            yield return new WaitForSecondsRealtime(.4f);
            Press(take);
            Assert.Less(Vector3.Distance(chamber.transform.position, Camera.main.transform.position), .8f,
                "The shared Bring here button must return its selected tool within reach.");
            Press(away);
            yield return Frames(2);
            Assert.IsFalse(_kit.IsOut(ToolId.ThermalChamber));
            Assert.AreEqual("Take out", take.Text);
            Assert.IsFalse(away.gameObject.activeSelf);
            // Changes initiated outside the panel must refresh the same selected action target.
            _kit.TakeOut(ToolId.ThermalChamber);
            Assert.AreEqual("Bring here", take.Text);
            Assert.IsTrue(away.gameObject.activeSelf);
            _kit.PutAway(ToolId.ThermalChamber);
            Assert.AreEqual("Take out", take.Text);
            Assert.IsFalse(away.gameObject.activeSelf);
            SaveCapture(new[] { panel.transform }, "toolkit.png", panel.transform.rotation,
                Path.GetFullPath(ToolboxCaptureDirectory));
            Press(Button(panel.transform, "Toolkit Close"));
            Assert.IsFalse(panel.IsOpen);
        }

        [UnityTest]
        public IEnumerator Toolbox_RejectsInterruptedActionsAndKeepsShortReachScale()
        {
            _lab.NewLab();
            yield return Frames(2);
            var panel = _ctx.LabRoot.GetComponentsInChildren<ToolkitPanel>(true).Single();
            _lab.Settings.ShortReach = false;
            panel.Open();
            var head = Camera.main.transform;
            float normalDistance = Vector3.ProjectOnPlane(panel.transform.position - head.position, Vector3.up).magnitude;
            var normalScale = panel.transform.lossyScale;
            _lab.Settings.ShortReach = true;
            panel.Open();
            float shortDistance = Vector3.ProjectOnPlane(panel.transform.position - head.position, Vector3.up).magnitude;
            Assert.That(shortDistance, Is.EqualTo(normalDistance * Toolkit.ShortReachScale).Within(.001f));
            Assert.AreEqual(normalScale, panel.transform.lossyScale, "Short reach moves the toolbox closer without shrinking its targets.");

            var chamber = _kit.Get(ToolId.ThermalChamber);
            _kit.PutAway(ToolId.ComparisonStand);
            Press(Button(panel.transform, "Select ThermalChamber"));
            var selectOther = Button(panel.transform, "Select ComparisonStand");
            var take = Button(panel.transform, "Toolkit Take");
            var away = Button(panel.transform, "Toolkit Away");
            var tidy = Button(panel.transform, "Toolkit Tidy");
            var label = panel.GetComponentsInChildren<TextMeshPro>(true).Single(text => text.name == "Selected Tool");

            foreach (string interruption in new[] { "focus", "pause", "closed" })
            {
                yield return new WaitForSecondsRealtime(.4f); // Fresh presses, independent of the shared button cooldown.
                _kit.PutAway(ToolId.ThermalChamber);
                string selection = label.text;
                if (interruption == "focus") panel.SendMessage("OnApplicationFocus", false, SendMessageOptions.RequireReceiver);
                else if (interruption == "pause") panel.SendMessage("OnApplicationPause", true, SendMessageOptions.RequireReceiver);
                else panel.Close();

                // Active surfaces receive real XRI input. Retained callbacks on a closed
                // surface model input delivered after its owner was disabled.
                void Attempt(PokeButton button)
                {
                    if (panel.IsOpen) Press(button);
                    else button.Press();
                }
                Attempt(selectOther);
                Attempt(take);
                Assert.AreEqual(selection, label.text, interruption + " must not change the selected tool.");
                Assert.IsFalse(chamber.IsOut, interruption + " must not spawn a tool.");
                Assert.IsFalse(_kit.IsOut(ToolId.ComparisonStand));

                // An external owner can change tool visibility while this panel cannot act.
                _kit.TakeOut(ToolId.ThermalChamber);
                chamber.transform.position += Vector3.right * .31f;
                var positions = _kit.All.Where(tool => tool.IsOut).ToDictionary(tool => tool, tool => tool.transform.position);
                Attempt(away);
                Attempt(tidy);
                Assert.IsTrue(chamber.IsOut, interruption + " must not stow a tool.");
                foreach (var pair in positions)
                    Assert.That(Vector3.Distance(pair.Value, pair.Key.transform.position), Is.LessThan(.0001f),
                        interruption + " must not rearrange tools.");

                if (interruption == "focus") panel.SendMessage("OnApplicationFocus", true, SendMessageOptions.RequireReceiver);
                else if (interruption == "pause") panel.SendMessage("OnApplicationPause", false, SendMessageOptions.RequireReceiver);
                else panel.Open();
                yield return Frames(2);
                Assert.IsTrue(chamber.IsOut, "Resuming must not replay the blocked Put away action.");
                StringAssert.Contains(chamber.Title, label.text);
            }
            yield return new WaitForSecondsRealtime(.4f);
            Press(away);
            Assert.IsFalse(chamber.IsOut, "Fresh input works after the panel resumes.");
            Press(take);
            Assert.IsTrue(chamber.IsOut);
        }

        static void OriginalButton(PokeButton button, LabTheme theme, Mesh cube)
        {
            var cap = button.transform.Find("Cap");
            Assert.AreSame(cube, cap.GetComponent<MeshFilter>().sharedMesh, button.name);
            Assert.AreSame(theme.button, cap.GetComponent<Renderer>().sharedMaterial, button.name);
            Assert.AreEqual(Color.white, button.GetComponentInChildren<TextMeshPro>(true).color);
            Assert.IsNull(button.transform.Find("Ceramic rim"), button.name);
            Assert.IsNotNull(cap.GetComponent<BoxCollider>());
        }

        static void SameAuthoredArt(Transform instance, GameObject prefab)
        {
            Assert.IsNotNull(instance);
            Assert.IsNotNull(prefab);
            var expected = prefab.GetComponentsInChildren<Renderer>(true);
            var actual = instance.GetComponentsInChildren<Renderer>(true);
            Assert.AreEqual(expected.Length, actual.Length, instance.name);
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.AreEqual(expected[i].name, actual[i].name, instance.name);
                CollectionAssert.AreEqual(expected[i].sharedMaterials, actual[i].sharedMaterials, actual[i].name);
                Mesh expectedMesh = expected[i] is SkinnedMeshRenderer skin ? skin.sharedMesh : expected[i].GetComponent<MeshFilter>().sharedMesh;
                Mesh actualMesh = actual[i] is SkinnedMeshRenderer actualSkin ? actualSkin.sharedMesh : actual[i].GetComponent<MeshFilter>().sharedMesh;
                Assert.AreSame(expectedMesh, actualMesh, actual[i].name + " must keep the original authored mesh.");
            }
        }

        [UnityTest]
        public IEnumerator CharacterAndWorkbench_KeepOriginalArtMaterialsAndSpeechControls()
        {
            _lab.NewLab("Speech controls", tutorial: true);
            yield return Frames(2);
            var guide = _kit.Get(ToolId.Guide).GetComponent<GuidePanel>();
            var catalog = DrMoleCharacterAssets.Load();
            SameAuthoredArt(guide.Character.transform, catalog.Prefab);
            var panel = _ctx.LabRoot.GetComponentsInChildren<ToolkitPanel>(true).Single();
            Assert.IsNull(panel.transform.Find("Card Guide"), "Help has a direct menu action.");
            var primitive = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var cube = primitive.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(primitive);
            var close = guide.Speech.CloseButton.transform.Find("Cap");
            Assert.LessOrEqual(close.localScale.x, DrMoleSpeechBubble.CloseSize + 1e-5f, "Small round close control");
            Assert.AreEqual("<b>X</b>", guide.Speech.CloseButton.Text);
            OriginalButton(guide.Speech.TalkButton, _ctx.Theme, cube);
            Press(guide.Speech.CloseButton);
            Assert.IsFalse(guide.Speech.IsOpen);
            Assert.AreEqual(GuideStep.Sandbox, _ctx.Guide.Step, "The X ends the tutorial");
            Assert.IsTrue(guide.Character.gameObject.activeInHierarchy);
            // A lab notice reopens the bubble; closing it leaves Talk to bring it back.
            guide.SetStatus("Lab notice");
            Assert.IsTrue(guide.Speech.IsOpen);
            guide.Speech.Close();
            Assert.IsFalse(guide.Speech.IsOpen);
            Press(guide.Speech.TalkButton);
            Assert.IsTrue(guide.Speech.IsOpen);

            var bench = _ctx.LabRoot.GetComponentsInChildren<BenchController>(true).Single();
            var placement = _ctx.LabRoot.GetComponentsInChildren<BenchPlacement>(true).Single();
            placement.SetEnabled(true);
            yield return Frames(2);
            Assert.AreEqual(BenchMode.Digital, bench.Mode, "Denied table detection keeps the original digital fallback.");
            var art = bench.transform.Find("Chemistry Art - Workbench");
            SameAuthoredArt(art, AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DrMole/Art/ChemistryTools/Prefabs/Tool_Workbench.prefab"));
            var handle = _ctx.LabRoot.Find("Bench Handle");
            Assert.IsNotNull(handle);
            SameAuthoredArt(handle.Find("Chemistry Art - Grip"), AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DrMole/Art/ChemistryTools/Prefabs/Tool_Grip.prefab"));
            Assert.AreSame(AssetDatabase.LoadAssetAtPath<Material>("Assets/DrMole/Art/Bench.mat"), bench.transform.Find("Top").GetComponent<Renderer>().sharedMaterial);
            foreach (var leg in bench.transform.Find("Legs").GetComponentsInChildren<Renderer>(true))
                Assert.AreSame(_ctx.Theme.trim, leg.sharedMaterial);
            var confirm = Button(_ctx.LabRoot, "Confirm Bench");
            OriginalButton(confirm, _ctx.Theme, cube);
            Assert.IsTrue(bench.CanConfirm);
            Press(confirm);
            Assert.IsTrue(bench.CanMove, "The original bench confirmation remains wired.");
            Assert.IsFalse(bench.CanConfirm);
            yield return Frames(2);
            bench.PreviewOnSurface(bench.transform.position);
            Assert.IsFalse(art.gameObject.activeSelf, "A real table must still hide digital bench furniture.");
            bench.UseDigital();
            Assert.IsTrue(art.gameObject.activeSelf);
            SameAuthoredArt(art, AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DrMole/Art/ChemistryTools/Prefabs/Tool_Workbench.prefab"));
        }

        void SaveCapture(Transform[] roots, string filename, Quaternion rotation, string folder = null)
        {
            const int layer = 29, width = 1600, height = 1200;
            var renderers = roots.SelectMany(root => root.GetComponentsInChildren<Renderer>())
                .Where(renderer => renderer.enabled && renderer.gameObject.activeInHierarchy).Distinct().ToArray();
            Assert.IsNotEmpty(renderers, filename);
            var layers = new Dictionary<GameObject, int>();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
                if (!layers.ContainsKey(renderer.gameObject))
                { layers.Add(renderer.gameObject, renderer.gameObject.layer); renderer.gameObject.layer = layer; }
            }
            var cameraBounds = new Bounds(Vector3.zero, Vector3.zero);
            for (int corner = 0; corner < 8; corner++)
            {
                var sign = new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1);
                cameraBounds.Encapsulate(Quaternion.Inverse(rotation) * Vector3.Scale(bounds.extents, sign));
            }
            var go = new GameObject("Village Lab capture camera");
            go.transform.SetParent(_objects.transform, false);
            var camera = go.AddComponent<Camera>();
            camera.enabled = false;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            camera.cullingMask = 1 << layer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.14f, .18f, .13f);
            camera.orthographic = true;
            camera.aspect = (float)width / height;
            camera.orthographicSize = Mathf.Max(cameraBounds.extents.y, cameraBounds.extents.x / camera.aspect) * 1.12f + .008f;
            camera.nearClipPlane = .01f;
            camera.farClipPlane = 30f;
            camera.transform.SetPositionAndRotation(bounds.center - rotation * Vector3.forward * 10f, rotation);
            var target = RenderTexture.GetTemporary(width, height, 24);
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                camera.aspect = (float)width / height;
                camera.Render();
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                texture.Apply();
                var pixels = texture.GetPixels32();
                var background = pixels[0];
                int visible = 0;
                for (int y = height / 4; y < height * 3 / 4; y += 8)
                    for (int x = width / 4; x < width * 3 / 4; x += 8)
                    {
                        var pixel = pixels[y * width + x];
                        if (Mathf.Abs(pixel.r - background.r) + Mathf.Abs(pixel.g - background.g) + Mathf.Abs(pixel.b - background.b) > 20) visible++;
                    }
                Assert.Greater(visible, 50, filename + " must contain the live presentation.");
                string destination = folder ?? _folder;
                Directory.CreateDirectory(destination);
                File.WriteAllBytes(Path.Combine(destination, filename), texture.EncodeToPNG());
            }
            finally
            {
                foreach (var pair in layers) if (pair.Key != null) pair.Key.layer = pair.Value;
                RenderTexture.active = previous;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(texture);
                Object.Destroy(go);
            }
        }
    }
}
#endif
