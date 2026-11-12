#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DrMole.App;
using DrMole.Domain;
using DrMole.Interaction;
using DrMole.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Object = UnityEngine.Object;

namespace DrMole.Tests
{
    // Real LabMain factories, controls and data. Renders are Editor evidence, not headset comfort/performance checks.
    public class ChemistryToolArtTests
    {
        static readonly string[] Keys = { "Guide", "PeriodicTable", "Cradle", "MatterMaker", "ThermalChamber", "LensDock",
            "WhyLens", "ComparisonStand", "ReferenceVial", "ReactionStation", "DiscoveryCabinet", "RecoveryTray",
            "TemperatureDial", "Grip", "Workbench", "VillageGrip" };
        static readonly string[] Prefs = { LabSettings.WorkbenchKey, LabSettings.LeftHandedKey, LabSettings.IntroKey,
            LabSettings.NameLabelsKey, LabSettings.HintsKey, LabSettings.HintsDoneKey, LabSettings.LargeTextKey,
            LabSettings.ReducedMotionKey, LabSettings.SeatedKey, LabSettings.ShortReachKey, LabSettings.ElectronViewKey };
        readonly Dictionary<ToolId, string> _toolArt = new Dictionary<ToolId, string>
        {
            { ToolId.Guide, "Guide" }, { ToolId.PeriodicTable, "PeriodicTable" }, { ToolId.Cradle, "Cradle" },
            { ToolId.MatterMaker, "MatterMaker" }, { ToolId.ThermalChamber, "ThermalChamber" }, { ToolId.WhyLens, "LensDock" },
            { ToolId.ComparisonStand, "ComparisonStand" }, { ToolId.ReactionStation, "ReactionStation" },
            { ToolId.DiscoveryCabinet, "DiscoveryCabinet" }, { ToolId.RecoveryTray, "RecoveryTray" }
        };
        LabBootstrap _lab;
        LabContext _ctx;
        Toolkit _kit;
        SimulatedSurface _savedSurface;
        int[] _savedPrefs;
        float _savedVolume;
        string _sessionDirectory;
        FeedbackTestInteractor _hand;
        GameObject _testObjects;

        [UnitySetUp]
        public IEnumerator Boot()
        {
            _savedSurface = SimulatedSurfaceSource.EditorMode;
            _savedPrefs = Prefs.Select(key => PlayerPrefs.GetInt(key, -1)).ToArray();
            _savedVolume = PlayerPrefs.GetFloat(LabSettings.VolumeKey, 1f);
            SimulatedSurfaceSource.EditorMode = SimulatedSurface.Denied;
            foreach (string key in Prefs) PlayerPrefs.SetInt(key, 0);
            _sessionDirectory = Path.Combine(Path.GetTempPath(), "drmole-tool-art-" + Guid.NewGuid().ToString("N"));
            LabBootstrap.SessionDirectoryOverride = _sessionDirectory;
            LabBootstrap.DiscoveryDirectoryOverride = _sessionDirectory;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/LabMain.unity", new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 120 && (_lab == null || _lab.Title == null || !_lab.Title.IsOpen); i++)
            {
                _lab = Object.FindFirstObjectByType<LabBootstrap>();
                yield return null;
            }
            Assert.IsNotNull(_lab?.Context);
            Assert.IsTrue(_lab.Title.IsOpen);
            _lab.NewLab();
            _ctx = _lab.Context;
            _kit = _ctx.Toolkit;
            _testObjects = new GameObject("Chemistry art test objects");
            yield return Frames(2);
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_hand != null) { _hand.Selecting = false; _hand.Target = null; }
            if (_ctx?.Trash != null) _ctx.Trash.Cancel();
            Object.Destroy(_testObjects);
            yield return null;
            SimulatedSurfaceSource.EditorMode = _savedSurface;
            LabBootstrap.SessionDirectoryOverride = null;
            LabBootstrap.DiscoveryDirectoryOverride = null;
            if (_savedPrefs != null)
                for (int i = 0; i < Prefs.Length; i++)
                {
                    if (_savedPrefs[i] < 0) PlayerPrefs.DeleteKey(Prefs[i]);
                    else PlayerPrefs.SetInt(Prefs[i], _savedPrefs[i]);
                }
            PlayerPrefs.SetFloat(LabSettings.VolumeKey, _savedVolume);
            AudioListener.volume = _savedVolume;
            if (_sessionDirectory != null && Directory.Exists(_sessionDirectory)) Directory.Delete(_sessionDirectory, true);
        }

        static IEnumerator Frames(int count) { for (int i = 0; i < count; i++) yield return null; }
        static Transform Art(Transform root, string key) => root.GetComponentsInChildren<Transform>(true)
            .SingleOrDefault(t => t.name == "Chemistry Art - " + key);
        T Tool<T>(ToolId id) where T : Component => _kit.Get(id).GetComponent<T>();
        WhyLens Lens => _ctx.LabRoot.GetComponentsInChildren<WhyLens>(true).Single();

        static void AssertCosmetic(Transform art)
        {
            Assert.IsNotNull(art);
            bool original = art.name == "Chemistry Art - Guide" || art.name == "Chemistry Art - Grip"
                || art.name == "Chemistry Art - Workbench";
            Assert.IsEmpty(art.GetComponentsInChildren<Collider>(true), art.name + " must not add another interaction surface.");
            Assert.IsEmpty(art.GetComponentsInChildren<Rigidbody>(true));
            Assert.IsEmpty(art.GetComponentsInChildren<MonoBehaviour>(true));
            var renderers = art.GetComponentsInChildren<MeshRenderer>(true);
            Assert.IsNotEmpty(renderers);
            foreach (var renderer in renderers)
            {
                Assert.IsTrue(renderer.enabled);
                foreach (var material in renderer.sharedMaterials)
                {
                    Assert.IsNotNull(material);
                    StringAssert.StartsWith(original ? "Tool_" : "VillageTool_", material.name);
                    Assert.AreEqual("Universal Render Pipeline/Lit", material.shader.name);
                    Assert.That(material.GetFloat("_Smoothness"), Is.EqualTo(.12f).Within(.001f));
                }
                var bounds = renderer.localBounds;
                Assert.IsFalse(float.IsNaN(bounds.size.sqrMagnitude) || float.IsInfinity(bounds.size.sqrMagnitude));
            }
        }

        [UnityTest]
        public IEnumerator RuntimeCatalog_IncludesSixteenCosmeticModelsWithinBudget()
        {
            var catalog = Resources.Load<ChemistryToolAssets>("ChemistryToolAssets");
            Assert.IsNotNull(catalog);
            Assert.AreEqual(16, catalog.Count);
            foreach (string key in Keys)
            {
                var instance = ChemistryToolAssets.Create(key, _testObjects.transform);
                Assert.AreEqual(Vector3.zero, instance.transform.localPosition, key);
                Assert.Less(Quaternion.Angle(Quaternion.identity, instance.transform.localRotation), .001f, key);
                Assert.AreEqual(Vector3.one, instance.transform.localScale, key);
                AssertCosmetic(instance.transform);
                long triangles = 0;
                foreach (var filter in instance.GetComponentsInChildren<MeshFilter>(true))
                {
                    Assert.IsNotNull(filter.sharedMesh);
                    for (int submesh = 0; submesh < filter.sharedMesh.subMeshCount; submesh++)
                        triangles += (long)filter.sharedMesh.GetIndexCount(submesh) / 3;
                }
                Assert.Greater(triangles, 0, key);
                Assert.LessOrEqual(triangles, 3000, key + " geometry budget");
                Object.Destroy(instance);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator ToolboxIcons_UseNineDedicatedCosmeticPrefabsAndPreserveGuideOrientation()
        {
            var ids = new[] { ToolId.PeriodicTable, ToolId.Cradle, ToolId.MatterMaker, ToolId.ThermalChamber,
                ToolId.WhyLens, ToolId.ComparisonStand, ToolId.DiscoveryCabinet, ToolId.RecoveryTray, ToolId.ReactionStation };
            var catalog = Resources.Load<ToolboxIconAssets>("ToolboxIconAssets");
            Assert.IsNotNull(catalog, "The dedicated toolbox art must be included in the runtime resources.");
            Assert.AreEqual(9, catalog.Count);
            CollectionAssert.AreEquivalent(Enum.GetValues(typeof(ToolId)).Cast<ToolId>().Where(id => id != ToolId.Guide), ids);
            var panel = _ctx.LabRoot.GetComponentsInChildren<ToolkitPanel>(true).Single();
            panel.Open();
            var uniqueMeshes = new HashSet<Mesh>();
            foreach (var id in ids)
            {
                var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/DrMole/Art/ToolboxIcons/Prefabs/ToolboxIcon_" + id + ".prefab");
                Assert.IsNotNull(prefab, id.ToString());
                var created = ToolboxIconAssets.Create(id, _testObjects.transform);
                var model = panel.transform.Find("Card " + id + "/Icon/Model");
                var live = model.Find("Toolbox Icon - " + id);
                Assert.IsNotNull(live, id + " must use dedicated icon art instead of a copy of the functional tool.");
                Assert.Less(Quaternion.Angle(Quaternion.identity, model.localRotation), .001f,
                    id + " authored relief faces the user without an additional three-quarter rotation.");
                var sourceFilters = prefab.GetComponentsInChildren<MeshFilter>(true);
                Assert.AreEqual(1, sourceFilters.Length, id + " should be one combined cosmetic mesh.");
                var sourceMesh = sourceFilters[0].sharedMesh;
                Assert.IsNotNull(sourceMesh);
                Assert.IsTrue(uniqueMeshes.Add(sourceMesh), id + " must have its own representation.");
                long triangles = 0;
                for (int submesh = 0; submesh < sourceMesh.subMeshCount; submesh++)
                    triangles += (long)sourceMesh.GetIndexCount(submesh) / 3;
                Assert.Greater(triangles, 0, id.ToString());
                Assert.LessOrEqual(triangles, 4000, id + " toolbox icon triangle budget");
                foreach (var instance in new[] { created.transform, live })
                {
                    Assert.IsEmpty(instance.GetComponentsInChildren<Collider>(true), id + " art cannot add a second hit target.");
                    Assert.IsEmpty(instance.GetComponentsInChildren<Rigidbody>(true));
                    Assert.IsEmpty(instance.GetComponentsInChildren<MonoBehaviour>(true));
                    Assert.IsEmpty(instance.GetComponentsInChildren<Animation>(true));
                    Assert.AreEqual(Vector3.zero, instance.localPosition);
                    Assert.Less(Quaternion.Angle(Quaternion.identity, instance.localRotation), .001f);
                    Assert.AreEqual(Vector3.one, instance.localScale);
                    var filters = instance.GetComponentsInChildren<MeshFilter>(true);
                    Assert.AreEqual(1, filters.Length, id.ToString());
                    Assert.AreSame(sourceMesh, filters[0].sharedMesh, id + " must retain the catalog prefab's mesh.");
                    var renderer = filters[0].GetComponent<MeshRenderer>();
                    Assert.IsTrue(renderer.enabled);
                    CollectionAssert.AreEqual(sourceFilters[0].GetComponent<MeshRenderer>().sharedMaterials, renderer.sharedMaterials,
                        id + " must retain the catalog prefab's material mapping.");
                    foreach (var material in renderer.sharedMaterials)
                    {
                        Assert.IsNotNull(material);
                        StringAssert.StartsWith("ToolboxIcon_", material.name);
                        Assert.IsNotNull(material.shader);
                        Assert.AreNotEqual("Hidden/InternalErrorShader", material.shader.name);
                    }
                }
                var iconBounds = MeshBoundsIn(model.parent);
                Assert.LessOrEqual(iconBounds.size.x, .0731f, id.ToString());
                Assert.LessOrEqual(iconBounds.size.y, .0661f, id.ToString());
                Assert.LessOrEqual(iconBounds.size.z, .0751f, id.ToString());
                Assert.Greater(Mathf.Max(iconBounds.size.x, iconBounds.size.y), .06f,
                    id + " should fill the inventory slot with its bold silhouette.");
                Object.Destroy(created);
            }
            var guideModel = panel.transform.Find("Card Guide/Icon/Model");
            Assert.Less(Quaternion.Angle(Quaternion.Euler(-20f, -25f, 0), guideModel.localRotation), .001f);
            var guide = guideModel.Find("Dr Mole Icon");
            Assert.IsNotNull(guide);
            Assert.Less(Quaternion.Angle(Quaternion.Euler(0, 180f, 0), guide.localRotation), .001f,
                "Dr. Mole keeps his existing presentation; the dedicated catalog covers only the other nine tools.");
            panel.Close();
            yield return null;
        }

        [UnityTest]
        public IEnumerator LiveFactories_UseArtWithoutReplacingPickUpVolumesWindowsOrBenchSurfaceRules()
        {
            Assert.AreEqual(10, _kit.All.Count);
            foreach (var pair in _toolArt)
            {
                var tool = _kit.Get(pair.Key);
                if (pair.Key == ToolId.Guide)
                {
                    var guide = tool.GetComponent<GuidePanel>();
                    Assert.IsNotNull(guide);
                    Assert.IsNotNull(guide.Character);
                    Assert.IsNotNull(guide.Speech);
                    Assert.IsNull(Art(tool.transform, "Guide"), "The live guide uses Dr. Mole instead of the legacy cosmetic board.");
                    Assert.IsNotEmpty(guide.Character.GetComponentsInChildren<SkinnedMeshRenderer>(true));
                    Assert.IsEmpty(guide.Character.GetComponentsInChildren<Collider>(true), "Character art cannot replace the pick-up volume.");
                    Assert.IsEmpty(guide.Character.GetComponentsInChildren<Rigidbody>(true));
                }
                else AssertCosmetic(Art(tool.transform, pair.Value));
                Assert.AreEqual(1, tool.Grab.colliders.Count, tool.Id + " grabs only its pick-up volume.");
                Assert.AreSame(tool.GrabVolume, tool.Grab.colliders[0]);
                Assert.IsNull(tool.GripPoint.GetComponent<Collider>(), "The grab point is a marker, not a bar.");
            }
            var panel = _ctx.LabRoot.GetComponentsInChildren<ToolkitPanel>(true).Single();
            panel.Open();
            foreach (var tool in _kit.All)
            {
                var icon = panel.transform.Find("Card " + tool.Id + "/Icon");
                Assert.IsNotNull(icon, tool.Id + " toolkit card");
                if (tool.Id == ToolId.Guide)
                    Assert.IsNotNull(icon.Find("Model/Dr Mole Icon"), "The guide card uses the static authored character icon.");
                Assert.IsNotEmpty(icon.GetComponentsInChildren<MeshRenderer>(true));
                Assert.IsEmpty(icon.GetComponentsInChildren<Collider>(true));
                Assert.IsEmpty(icon.GetComponentsInChildren<MonoBehaviour>(true));
                var iconBounds = MeshBoundsIn(icon);
                Assert.LessOrEqual(iconBounds.size.x, .0731f, tool.Id + " inventory icon width");
                Assert.LessOrEqual(iconBounds.size.y, .0661f, tool.Id + " inventory icon height");
                Assert.LessOrEqual(iconBounds.size.z, .0751f, tool.Id + " inventory icon depth");
                Assert.Greater(Mathf.Max(iconBounds.size.x, iconBounds.size.y), .032f,
                    tool.Id + " must use the larger inventory presentation, rather than the old tiny card thumbnail.");
                Assert.LessOrEqual(iconBounds.max.z, .0001f, tool.Id + " card icon stays in front of its card");
                var card = icon.parent;
                var select = card.GetComponentsInChildren<PokeButton>(true).Single(button => button.name == "Select " + tool.Id);
                var visibleBounds = MeshBoundsIn(icon, card);
                Assert.That(select.transform.localPosition.z, Is.EqualTo(visibleBounds.min.z).Within(.0001f),
                    tool.Id + " poke plane must meet the actual front of its miniature, including shallow tools.");
                var cap = select.transform.Find("Cap");
                var collider = cap.GetComponent<BoxCollider>();
                Assert.That(collider.size.z * cap.localScale.z, Is.EqualTo(.006f).Within(.0001f),
                    "The invisible target must not add a deep interaction box in front of the icon.");
                Assert.AreEqual(1, card.GetComponentsInChildren<PokeButton>(true).Length, "Each icon selects one shared action tray.");
            }
            Assert.AreEqual(1, panel.GetComponentsInChildren<PokeButton>(true).Count(button => button.name == "Toolkit Take"));
            Assert.AreEqual(1, panel.GetComponentsInChildren<PokeButton>(true).Count(button => button.name == "Toolkit Away"));
            panel.Close();
            var chamber = Tool<ThermalChamber>(ToolId.ThermalChamber);
            AssertCosmetic(Art(Lens.transform, "WhyLens"));
            _kit.TakeOut(ToolId.WhyLens);
            yield return Frames(2);
            var lens = Lens;
            var lensArt = Art(lens.transform, "WhyLens");
            Assert.GreaterOrEqual(MeshBoundsIn(lensArt, lens.Dock).min.y, -.0001f,
                "The complete docked lens handle must clear the dock's supporting surface.");
            _kit.PutAway(ToolId.WhyLens);
            Assert.IsFalse(lens.gameObject.activeSelf);
            _kit.TakeOut(ToolId.WhyLens);
            yield return Frames(2);
            Assert.IsTrue(lens.gameObject.activeInHierarchy);
            Assert.GreaterOrEqual(MeshBoundsIn(lensArt, lens.Dock).min.y, -.0001f,
                "Restoring a stowed lens must use the same safe docking height.");
            Assert.IsTrue(Lens.transform.Find("Mask").GetComponent<Renderer>().enabled, "The lens retains its stencil aperture.");
            Assert.IsTrue(chamber.transform.Find("Glass").GetComponent<Renderer>().enabled, "The sample window remains transparent and visible.");
            var vials = _kit.Get(ToolId.ComparisonStand).GetComponentsInChildren<ReferenceVial>(true);
            Assert.AreEqual(2, vials.Length);
            foreach (var vial in vials)
            {
                AssertCosmetic(Art(vial.transform, "ReferenceVial"));
                Assert.IsTrue(vial.transform.Find("Glass").GetComponent<Renderer>().enabled);
                Assert.IsNotNull(vial.transform.Find("Glass").GetComponent<Collider>());
            }
            var dial = chamber.GetComponentInChildren<TemperatureDial>(true);
            var knob = dial.transform.Find("Knob");
            AssertCosmetic(Art(knob, "TemperatureDial"));
            Assert.IsNotNull(knob.GetComponent<Collider>());
            Assert.AreSame(knob.GetComponent<Collider>(), dial.GetComponent<XRSimpleInteractable>().colliders.Single());
            var bench = _kit.Bench;
            var benchArt = Art(bench.transform, "Workbench");
            AssertCosmetic(benchArt);
            bench.Show();
            bench.UseDigital();
            Assert.IsTrue(benchArt.gameObject.activeSelf);
            bench.PreviewOnSurface(Vector3.zero);
            Assert.IsFalse(benchArt.gameObject.activeSelf, "A detected real table remains the visible work surface.");
            bench.UseDigital();
            Assert.IsTrue(benchArt.gameObject.activeSelf);
            bench.ConfirmPlacement();
            var tableTool = _kit.Get(ToolId.PeriodicTable);
            tableTool.Show(bench.transform.position + Vector3.up * .12f, bench.transform.rotation);
            var gripLocal = tableTool.GripPoint.localPosition;
            Assert.IsTrue(bench.TryRest(tableTool.BasePoint, out float surfaceY), "The table starts within the bench settling range.");
            _kit.Rest(tableTool);
            for (int i = 0; i < 120 && Mathf.Abs(tableTool.BasePoint.y - surfaceY) > .0005f; i++) yield return null;
            Assert.That(tableTool.BasePoint.y, Is.EqualTo(surfaceY).Within(.001f));
            Assert.Greater(tableTool.transform.position.y, surfaceY + .04f,
                "The tilted table's root must stand above the surface to support its lower frame.");
            Assert.GreaterOrEqual(MeshBoundsIn(Art(tableTool.transform, "PeriodicTable"), bench.transform).min.y, -.001f,
                "The authored periodic-table frame and feet cannot sink into the bench.");
            foreach (var button in tableTool.GetComponentsInChildren<PokeButton>())
                if (button.name.StartsWith("Key ", StringComparison.Ordinal))
                    Assert.GreaterOrEqual(button.GetComponentInChildren<Collider>().bounds.min.y, surfaceY - .001f,
                        button.name + " remains reachable above the work surface.");
            Assert.That(Shapes.TextScale, Is.EqualTo(1f).Within(.001f), "The legibility check uses the default text size.");
            foreach (var family in new[] { "Alkaline earth metal", "Transition metal", "Post-transition metal" })
            {
                var key = tableTool.GetComponentsInChildren<PokeButton>().Single(button => button.name == "Key " + family);
                var label = key.GetComponentInChildren<TextMeshPro>();
                Assert.IsNotNull(label, family + " has a visible family label.");
                label.ForceMeshUpdate();
                Assert.AreEqual(family, label.GetParsedText().Replace("\r", "").Replace("\n", " "),
                    family + " keeps its complete scientific family name.");
                Assert.AreEqual(2, label.textInfo.lineCount, family + " uses two readable lines.");
                Assert.IsFalse(label.isTextOverflowing, family + " fits its key.");
                var visibleCharacters = label.textInfo.characterInfo.Take(label.textInfo.characterCount)
                    .Where(character => character.isVisible).ToArray();
                Assert.IsNotEmpty(visibleCharacters, family + " renders visible glyphs.");
                foreach (var character in visibleCharacters)
                    Assert.GreaterOrEqual(character.pointSize, .085f,
                        family + " cannot silently shrink to an unreadable autosized label.");
            }
            Assert.AreEqual(gripLocal, tableTool.GripPoint.localPosition, "Resting translates the complete tool without moving its grip relative to its controls.");
            bench.Hide();
            yield return null;
        }

        static Bounds MeshBoundsIn(Transform root, Transform reference = null)
        {
            if (reference == null) reference = root;
            var bounds = new Bounds();
            bool found = false;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) continue;
                var meshBounds = filter.sharedMesh.bounds;
                var matrix = reference.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = meshBounds.center + Vector3.Scale(meshBounds.extents, new Vector3((i & 1) == 0 ? -1 : 1,
                        (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var local = matrix.MultiplyPoint3x4(corner);
                    if (!found) { bounds = new Bounds(local, Vector3.zero); found = true; }
                    else bounds.Encapsulate(local);
                }
            }
            Assert.IsTrue(found, root.name + " has measurable mesh geometry");
            return bounds;
        }

        // Pick-up anywhere on the body, but the tool's own controls win under the hand: pinching an element's
        // atom takes the atom, while the lectern's support picks up the whole table.
        [UnityTest]
        public IEnumerator ToolPickUp_YieldsToControlsUnderTheHand()
        {
            _kit.TakeOut(ToolId.PeriodicTable);
            var table = _kit.Get(ToolId.PeriodicTable);
            yield return Frames(2);
            var manager = table.Grab.interactionManager;
            Assert.IsNotNull(manager);
            var handObject = new GameObject("Pick-up test hand");
            handObject.transform.SetParent(_testObjects.transform);
            _hand = handObject.AddComponent<FeedbackTestInteractor>();
            _hand.interactionManager = manager;
            yield return null;

            var dispenser = table.GetComponentsInChildren<XRGrabInteractable>()
                .First(grab => grab != table.Grab && grab.name.StartsWith("Dispenser", StringComparison.Ordinal));
            _hand.transform.position = dispenser.transform.position;
            Physics.SyncTransforms();
            Assert.IsTrue(table.GrabVolume.bounds.Contains(_hand.transform.position), "The atom sits inside the table's pick-up volume.");
            Assert.IsTrue(manager.IsSelectPossible(_hand, dispenser), "The atom stays takeable.");
            Assert.IsFalse(manager.IsHoverPossible(_hand, table.Grab), "A hand on an atom does not pick up the table.");
            Assert.IsFalse(manager.IsSelectPossible(_hand, table.Grab));

            _hand.transform.position = table.transform.TransformPoint(new Vector3(.19f, .04f, .105f));
            Physics.SyncTransforms();
            Assert.IsTrue(table.GrabVolume.bounds.Contains(_hand.transform.position));
            Assert.IsTrue(manager.IsHoverPossible(_hand, table.Grab), "The lectern support picks up the table.");
            Assert.IsTrue(manager.IsSelectPossible(_hand, table.Grab));
        }

        [UnityTest]
        public IEnumerator AllTenTools_StillGrabByBodyMoveCancelStowAndReuseTheSameOwners()
        {
            var manager = _testObjects.AddComponent<XRInteractionManager>();
            var handObject = new GameObject("Art review interaction hand");
            handObject.transform.SetParent(_testObjects.transform);
            _hand = handObject.AddComponent<FeedbackTestInteractor>();
            _hand.interactionManager = manager;
            int revision = _ctx.Editor.Current.Revision;
            foreach (var tool in _kit.All)
            {
                _kit.TakeOut(tool.Id);
                yield return Frames(2);
                var localPosition = tool.GripPoint.localPosition;
                var localScale = tool.GripPoint.localScale;
                var volume = tool.GrabVolume;
                tool.Grab.interactionManager = manager;
                tool.Grab.attachEaseInTime = 0;
                _hand.transform.position = tool.GripPoint.position;
                _hand.Target = tool.Grab;
                _hand.Selecting = true;
                manager.SelectEnter((IXRSelectInteractor)_hand, tool.Grab);
                yield return Frames(2);
                Assert.IsTrue(tool.IsHeld, tool.Id.ToString());
                var start = tool.GripPoint.position;
                _hand.transform.position += Vector3.right * .08f;
                yield return Frames(2);
                Assert.Greater(Vector3.Distance(start, tool.GripPoint.position), .05f, tool.Id.ToString());
                _hand.Selecting = false;
                _hand.Target = null;
                manager.SelectCancel((IXRSelectInteractor)_hand, tool.Grab);
                yield return Frames(2);
                Assert.IsTrue(tool.IsOut, "Canceled release preserves " + tool.Id);
                // The grab point moves to the pinch; here the hand pinched exactly at it.
                Assert.Less(Vector3.Distance(localPosition, tool.GripPoint.localPosition), 1e-4f);
                Assert.AreEqual(localScale, tool.GripPoint.localScale);
                Assert.AreSame(volume, tool.Grab.colliders.Single());
                _kit.PutAway(tool.Id);
                Assert.IsFalse(tool.IsOut);
                _kit.TakeOut(tool.Id);
                Assert.AreSame(tool, _kit.Get(tool.Id));
                Assert.IsTrue(tool.IsOut);
            }
            var lens = Lens;
            var lensGrab = lens.GetComponent<XRGrabInteractable>();
            lensGrab.interactionManager = manager;
            lensGrab.attachEaseInTime = 0;
            _hand.transform.position = lens.transform.Find("Handle").position;
            _hand.Target = lensGrab;
            _hand.Selecting = true;
            manager.SelectEnter((IXRSelectInteractor)_hand, lensGrab);
            yield return Frames(2);
            Assert.IsTrue(lensGrab.isSelected);
            _hand.Selecting = false;
            _hand.Target = null;
            manager.SelectExit((IXRSelectInteractor)_hand, lensGrab);
            yield return Frames(2);
            var resting = lens.Dock.InverseTransformPoint(lens.transform.position);
            lens.Dock.position += Vector3.left * .08f;
            yield return Frames(2);
            Assert.Less(Vector3.Distance(lens.transform.position, lens.Dock.TransformPoint(resting)), .001f,
                "A lens released at its rest pose re-docks and follows its moved dock.");
            Assert.AreEqual(revision, _ctx.Editor.Current.Revision, "Cosmetic tool interactions cannot edit chemistry.");
        }

        [UnityTest]
        public IEnumerator DataDrivenTilesMoleculesSamplesAndDial_RemainLive()
        {
            foreach (var id in new[] { ToolId.PeriodicTable, ToolId.ThermalChamber, ToolId.WhyLens, ToolId.ComparisonStand }) _kit.TakeOut(id);
            yield return Frames(2);
            var table = Tool<PeriodicTable>(ToolId.PeriodicTable);
            Assert.AreEqual(Enum.GetValues(typeof(Element)).Length, table.GetComponentsInChildren<AtomTile>(true).Length);
            Assert.IsTrue(table.Inspect(6));
            StringAssert.Contains("Carbon", table.Panel.Title);
            var water = _ctx.Content.Catalog.Find("water");
            var added = _ctx.Editor.Apply(new GraphCommand.AddModel(water.Graph), _ctx.Editor.Current.Revision);
            Assert.IsTrue(added.Ok);
            yield return Frames(2);
            var component = _ctx.Editor.Current.ComponentOf(added.CreatedIds[0]);
            var model = _ctx.Workspace.Models.Single(m => m.Contains(added.CreatedIds[0]));
            Assert.AreEqual(component.Atoms.Count, model.Atoms.Count);
            Assert.IsFalse(model.GetComponentsInChildren<Transform>(true).Any(t => t.name.StartsWith("Chemistry Art - ", StringComparison.Ordinal)));
            foreach (var atom in model.Atoms)
            {
                Assert.IsNotNull(atom.Collider);
                Assert.AreSame(_ctx.Theme.Atom(atom.Element), atom.GetComponent<Renderer>().sharedMaterial);
            }
            var made = _ctx.Samples.Create(component, "room");
            Assert.IsTrue(made.Ok, made.Detail);
            var chamber = Tool<ThermalChamber>(ToolId.ThermalChamber);
            chamber.Show(made.Sample.Id);
            yield return Frames(2);
            Assert.AreEqual("water", chamber.Field.CompoundId);
            StringAssert.Contains("Water sample", chamber.ReadoutText);
            var dial = chamber.GetComponentInChildren<TemperatureDial>();
            var knob = dial.transform.Find("Knob");
            var dialArt = Art(knob, "TemperatureDial");
            var relative = Quaternion.Inverse(knob.rotation) * dialArt.rotation;
            var initial = dialArt.rotation;
            Assert.IsTrue(_ctx.Samples.SetTemperature(made.Sample.Id, 373.15).Ok);
            yield return Frames(2);
            Assert.Greater(Quaternion.Angle(initial, dialArt.rotation), 10f, "Authored dial geometry follows the real temperature control.");
            Assert.Less(Quaternion.Angle(relative, Quaternion.Inverse(knob.rotation) * dialArt.rotation), .001f);
            var comparison = Tool<ComparisonStand>(ToolId.ComparisonStand);
            comparison.Load();
            yield return Frames(2);
            Assert.AreEqual(2, comparison.SampleIds.Count);
            foreach (var id in comparison.SampleIds) Assert.IsNotNull(_ctx.Samples.Find(id));
            foreach (var vial in comparison.GetComponentsInChildren<ReferenceVial>())
                Assert.IsNotEmpty(vial.transform.Find("Molecules").GetComponentsInChildren<Renderer>());
        }

        [UnityTest]
        public IEnumerator LiveToolAssemblies_RenderCatalogAndInspectionCloseups()
        {
            const int width = 1200, height = 900, columns = 4, rows = 3;
            var sheet = new Texture2D(width / 2 * columns, height / 2 * rows, TextureFormat.RGB24, false);
            string folder = Path.GetFullPath("artifacts/chemistry-tools");
            Directory.CreateDirectory(folder);
            var water = _ctx.Content.Catalog.Find("water").Graph;
            var sample = _ctx.Samples.Create(new ModelSnapshot(water.Atoms, water.Bonds, water.Stereo), "room");
            Assert.IsTrue(sample.Ok, sample.Detail);
            Tool<ThermalChamber>(ToolId.ThermalChamber).Show(sample.Sample.Id);
            Tool<ComparisonStand>(ToolId.ComparisonStand).Load();
            yield return Frames(2);
            var cabinet = Tool<DiscoveryCabinet>(ToolId.DiscoveryCabinet);
            for (int i = 0; i < DiscoveryCabinet.ShelfSize; i++) cabinet.RequestSave();
            yield return Frames(2);
            Assert.AreEqual(DiscoveryCabinet.ShelfSize, cabinet.GetComponentsInChildren<SpecimenCard>(true).Length,
                "The cabinet review includes all six real saved cards.");
            int cell = 0;
            try
            {
                foreach (var pair in _toolArt)
                {
                    _kit.StowAll();
                    _kit.TakeOut(pair.Key);
                    var tool = _kit.Get(pair.Key);
                    tool.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    yield return Frames(2);
                    var roots = pair.Key == ToolId.WhyLens ? new[] { tool.transform, Lens.transform } : new[] { tool.transform };
                    float pitch = pair.Key == ToolId.PeriodicTable ? 48f
                        : pair.Key == ToolId.MatterMaker || pair.Key == ToolId.RecoveryTray ? 36f : 12f;
                    float yaw = pair.Key == ToolId.PeriodicTable || pair.Key == ToolId.Guide || pair.Key == ToolId.ReactionStation ? 0f : -16f;
                    var texture = Capture(roots, tool.Title, pitch, yaw, width, height);
                    File.WriteAllBytes(Path.Combine(folder, pair.Key + ".png"), texture.EncodeToPNG());
                    PutOnSheet(sheet, texture, cell, columns, rows);
                    cell++;
                    Object.Destroy(texture);
                }
                _kit.StowAll();
                _kit.Bench.Show();
                _kit.Bench.UseDigital();
                _kit.Bench.ConfirmPlacement();
                yield return Frames(2);
                var bench = Capture(new[] { _kit.Bench.transform }, "Optional workbench", 26f, -20f, width, height);
                File.WriteAllBytes(Path.Combine(folder, "Workbench.png"), bench.EncodeToPNG());
                PutOnSheet(sheet, bench, cell, columns, rows);
                cell++;
                Object.Destroy(bench);
                _kit.Bench.Hide();
                _kit.TakeOut(ToolId.ThermalChamber);
                yield return Frames(2);
                var dial = Tool<ThermalChamber>(ToolId.ThermalChamber).GetComponentInChildren<TemperatureDial>();
                var detail = Capture(new[] { dial.transform }, "Temperature dial / functional control", 8f, -12f, width, height);
                File.WriteAllBytes(Path.Combine(folder, "TemperatureDial.png"), detail.EncodeToPNG());
                PutOnSheet(sheet, detail, cell, columns, rows);
                Object.Destroy(detail);
                sheet.Apply();
                File.WriteAllBytes(Path.Combine(folder, "tool-catalog.png"), sheet.EncodeToPNG());
                _kit.TakeOut(ToolId.ComparisonStand);
                yield return Frames(2);
                var vial = Tool<ComparisonStand>(ToolId.ComparisonStand).GetComponentsInChildren<ReferenceVial>().First();
                var vialDetail = Capture(new[] { vial.transform }, "Reference vial / live ethanol sample", 10f, -14f, width, height);
                File.WriteAllBytes(Path.Combine(folder, "ReferenceVial.png"), vialDetail.EncodeToPNG());
                Object.Destroy(vialDetail);
                var panel = _ctx.LabRoot.GetComponentsInChildren<ToolkitPanel>(true).Single();
                panel.Open();
                panel.transform.rotation = Quaternion.identity;
                yield return Frames(2);
                var toolkit = Capture(new[] { panel.transform }, "Toolkit / ten matching model icons", 0f, 0f, 1600, 1500);
                File.WriteAllBytes(Path.Combine(folder, "ToolkitPanel.png"), toolkit.EncodeToPNG());
                Object.Destroy(toolkit);
                panel.Close();
            }
            finally { Object.Destroy(sheet); }
        }

        static void PutOnSheet(Texture2D sheet, Texture2D source, int cell, int columns, int rows)
        {
            int width = sheet.width / columns, height = sheet.height / rows;
            var pixels = source.GetPixels32();
            var reduced = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    reduced[y * width + x] = pixels[y * source.height / height * source.width + x * source.width / width];
            sheet.SetPixels32(cell % columns * width, (rows - 1 - cell / columns) * height, width, height, reduced);
        }

        Texture2D Capture(Transform[] roots, string title, float pitch, float yaw, int width, int height)
        {
            const int layer = 29;
            var renderers = roots.SelectMany(root => root.GetComponentsInChildren<Renderer>())
                .Where(renderer => renderer.enabled && renderer.gameObject.activeInHierarchy).Distinct().ToArray();
            Assert.IsNotEmpty(renderers, title);
            var layers = new Dictionary<GameObject, int>();
            foreach (var renderer in renderers)
                if (!layers.ContainsKey(renderer.gameObject)) { layers.Add(renderer.gameObject, renderer.gameObject.layer); renderer.gameObject.layer = layer; }
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            var rotation = Quaternion.Euler(pitch, yaw, 0);
            var cameraBounds = new Bounds(Vector3.zero, Vector3.zero);
            for (int corner = 0; corner < 8; corner++)
            {
                var offset = Vector3.Scale(bounds.extents, new Vector3((corner & 1) == 0 ? -1 : 1,
                    (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                cameraBounds.Encapsulate(Quaternion.Inverse(rotation) * offset);
            }
            var go = new GameObject("Chemistry tool review camera");
            go.transform.SetParent(_testObjects.transform);
            var camera = go.AddComponent<Camera>();
            camera.enabled = false;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            camera.cullingMask = 1 << layer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.035f, .055f, .07f);
            camera.orthographic = true;
            camera.aspect = (float)width / height;
            camera.orthographicSize = Mathf.Max(cameraBounds.extents.y, cameraBounds.extents.x / camera.aspect) * 1.28f + .012f;
            camera.nearClipPlane = .01f;
            camera.farClipPlane = 20f;
            camera.transform.SetPositionAndRotation(bounds.center - rotation * Vector3.forward * 5f, rotation);
            var label = Shapes.Label("Review title", go.transform, new Vector3(0, camera.orthographicSize * .9f, 1),
                title, camera.orthographicSize * .36f, camera.orthographicSize * camera.aspect * 1.8f);
            label.color = new Color(.78f, .91f, .86f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.ForceMeshUpdate();
            Shapes.SetLayerRecursive(label.gameObject, layer);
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
                Assert.Greater(visible, 50, title + " must be visibly centered in the capture.");
                return texture;
            }
            catch { Object.Destroy(texture); throw; }
            finally
            {
                foreach (var pair in layers) if (pair.Key != null) pair.Key.layer = pair.Value;
                RenderTexture.active = previous;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(go);
            }
        }
    }
}
#endif
