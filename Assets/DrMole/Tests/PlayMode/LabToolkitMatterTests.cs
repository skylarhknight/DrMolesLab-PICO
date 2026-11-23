#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using DrMole.App;
using DrMole.Domain;
using DrMole.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace DrMole.Tests
{
    public partial class LabToolkitTests
    {
        [UnityTest]
        public IEnumerator SamplePad_PreservesConditionsAcrossUnrelatedEdits_AndResamplesOnRequest()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            _kit.Ensure(ToolId.MatterMaker);
            _kit.Ensure(ToolId.ThermalChamber);
            var maker = _kit.Get(ToolId.MatterMaker).GetComponent<MatterMaker>();
            var chamber = _kit.Get(ToolId.ThermalChamber).GetComponent<ThermalChamber>();
            var water = ctx.Editor.Apply(new GraphCommand.AddModel(ctx.Content.Catalog.Find("water").Graph), ctx.Editor.Current.Revision);
            Assert.IsTrue(water.Ok, water.Detail);
            yield return Frames(3);
            for (int i = 0; i < 240 && ctx.Workspace.Relaxing; i++) yield return null;
            var model = ctx.Workspace.Models.First(m => m.Contains(water.CreatedIds[0]));
            var pad = maker.transform.Find("Pad Top");
            model.transform.position += pad.position - model.Centroid();
            float deadline = Time.unscaledTime + 4f;
            while (maker.SampleId == null && Time.unscaledTime < deadline) yield return null;
            Assert.IsNotNull(chamber.Sample, maker.Status);
            string original = chamber.Sample.Id;
            Assert.IsTrue(ctx.Samples.SetTemperature(original, 343.15).Ok);
            Assert.IsTrue(ctx.Samples.SetPressure(original, 40000).Ok);

            var carbon = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.C), ctx.Editor.Current.Revision);
            Assert.IsTrue(carbon.Ok, carbon.Detail);
            ctx.Workspace.SetPose(carbon.CreatedIds[0], pad.position + Vector3.up * .35f);
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.AreEqual(original, chamber.Sample.Id);
            Assert.AreEqual(343.15, chamber.Sample.Conditions.TemperatureK, .001);
            Assert.AreEqual(40000, chamber.Sample.Conditions.PressurePa, .001);
            StringAssert.Contains("sample ready", maker.ReadinessText);

            Button("Make New Sample").Press();
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.AreNotEqual(original, chamber.Sample.Id);
            Assert.IsNull(ctx.Samples.Find(original));
            Assert.AreEqual(298.15, chamber.Sample.Conditions.TemperatureK, .001);
            Assert.AreEqual(101325, chamber.Sample.Conditions.PressurePa, .001);
            string deliberateSample = chamber.Sample.Id;
            Assert.IsTrue(ctx.Samples.SetTemperature(deliberateSample, 343.15).Ok);
            var tool = _kit.Get(ToolId.ThermalChamber);
            var position = tool.transform.position;
            var rotation = tool.transform.rotation;
            tool.Show(position + Vector3.up * .3f, rotation);
            yield return Frames(3);
            tool.Show(position, rotation);
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.AreEqual(deliberateSample, chamber.Sample.Id, "Relocating the instrument around a resting model preserves its sample.");
            Assert.AreEqual(343.15, chamber.Sample.Conditions.TemperatureK, .001);
        }

        [UnityTest]
        public IEnumerator SampleChamber_DialSweepsContinuously_ReversesAtLimit_AndCancelsOnRecenter()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            _kit.Ensure(ToolId.ThermalChamber);
            var chamber = _kit.Get(ToolId.ThermalChamber).GetComponent<ThermalChamber>();
            var water = ctx.Content.Catalog.Find("water").Graph;
            var sample = ctx.Samples.Create(new ModelSnapshot(water.Atoms, water.Bonds, water.Stereo), "room");
            Assert.IsTrue(sample.Ok, sample.Detail);
            chamber.Show(sample.Sample.Id);
            yield return Frames(3);
            var dial = chamber.transform.Find("Dial Mount/Temperature Dial").GetComponent<XRSimpleInteractable>();
            var handObject = new GameObject("Sample chamber test controller");
            handObject.transform.SetParent(ctx.LabRoot);
            var hand = handObject.AddComponent<FeedbackTestInteractor>();
            var manager = dial.interactionManager;
            hand.interactionManager = manager;
            hand.transform.position = dial.transform.TransformPoint(Vector3.right * .035f);
            hand.Target = dial;
            hand.Selecting = true;
            manager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)dial);
            yield return Frames(2);
            Assert.AreEqual(298.15, chamber.Sample.Conditions.TemperatureK, .001, "Grabbing without turning keeps the preset unchanged.");
            double previous = chamber.Sample.Conditions.TemperatureK;
            foreach (float angle in new[] { 45f, 90f, 135f, 179f, 181f, 225f, 270f, 315f })
            {
                hand.transform.position = dial.transform.TransformPoint(Quaternion.AngleAxis(-angle, Vector3.forward) * Vector3.right * .035f);
                yield return Frames(2);
                Assert.GreaterOrEqual(chamber.Sample.Conditions.TemperatureK, previous, "Clockwise movement stays monotonic.");
                previous = chamber.Sample.Conditions.TemperatureK;
            }
            Assert.AreEqual(383.15, previous, .001);
            hand.transform.position = dial.transform.TransformPoint(Quaternion.AngleAxis(-300f, Vector3.forward) * Vector3.right * .035f);
            yield return Frames(2);
            Assert.Less(chamber.Sample.Conditions.TemperatureK, previous, "Reversing at the limit responds immediately.");
            previous = chamber.Sample.Conditions.TemperatureK;
            ctx.Gate.InvalidateSpace();
            hand.transform.position = dial.transform.TransformPoint(Vector3.right * .035f);
            yield return Frames(3);
            Assert.AreEqual(previous, chamber.Sample.Conditions.TemperatureK, .001, "A recentered gesture stays canceled.");
            hand.Target = null;
            hand.Selecting = false;
            manager.SelectExit((IXRSelectInteractor)hand, (IXRSelectInteractable)dial);
        }

        [UnityTest]
        public IEnumerator IonicSample_ShowsChargedIonsAndIllustrationProvenance()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            _kit.Ensure(ToolId.ThermalChamber);
            var chamber = _kit.Get(ToolId.ThermalChamber).GetComponent<ThermalChamber>();
            var salt = ctx.Content.Catalog.Find("sodium-chloride");
            var sample = ctx.Samples.Create(new ModelSnapshot(salt.Graph.Atoms, salt.Graph.Bonds), "room");
            Assert.IsTrue(sample.Ok, sample.Detail);
            chamber.Show(sample.Sample.Id);
            yield return Frames(2);
            StringAssert.Contains("charged ions", chamber.ReadoutText);
            StringAssert.DoesNotContain("Molecules stay intact", chamber.ReadoutText);
            Assert.IsNotNull(chamber.Field.Representative.Find("Ionic association"));
            Assert.IsNull(chamber.Field.Representative.Find("Bond"));

            var copy = InspectionCopy.Create(ctx, salt, chamber.Center + Vector3.up * .3f, Quaternion.identity);
            var info = copy.transform.Find("Info").GetComponent<TMPro.TextMeshPro>();
            StringAssert.Contains("ion ratio", info.text);
            copy.GetComponentInChildren<PokeButton>().Press();
            StringAssert.Contains("Composition and property sources", info.text);
            StringAssert.Contains("illustration", info.text);
            StringAssert.DoesNotContain("measured reference geometry", info.text);
            StringAssert.DoesNotContain("One representative molecule", info.text);
            Assert.IsNotNull(copy.transform.Find("Ionic association"));
            Assert.IsNull(copy.transform.Find("Bond"));
            StringAssert.Contains("<sup>+</sup>", copy.transform.Find("Label " + salt.Graph.Atoms[0].Id).GetComponent<TMPro.TextMeshPro>().text);
        }

        [UnityTest]
        public IEnumerator Lens_HydrogenBondHintsFollowEitherModel_AndDetailsAreOptional()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            var graph = ctx.Content.Catalog.Find("methanol").Graph;
            var first = ctx.Editor.Apply(new GraphCommand.AddModel(graph), ctx.Editor.Current.Revision);
            var second = ctx.Editor.Apply(new GraphCommand.AddModel(graph), ctx.Editor.Current.Revision);
            Assert.IsTrue(first.Ok && second.Ok);
            yield return Frames(2);
            for (int i = 0; i < 240 && ctx.Workspace.Relaxing; i++) yield return null;
            Assert.IsFalse(ctx.Workspace.Relaxing);
            _kit.Ensure(ToolId.WhyLens);
            var lens = ctx.LabRoot.GetComponentInChildren<WhyLens>();
            lens.enabled = false;
            var a = ctx.Workspace.Models.First(m => m.Contains(first.CreatedIds[0]));
            var b = ctx.Workspace.Models.First(m => m.Contains(second.CreatedIds[0]));
            var workspace = ctx.Editor.Current;
            var oxygen = a.Atoms.First(v => workspace.FindAtom(v.AtomId).Element == Element.O);
            var hydrogen = a.Atoms.First(v => workspace.FindAtom(v.AtomId).Element == Element.H && workspace.FindBondBetween(v.AtomId, oxygen.AtomId) != null);
            var acceptor = b.Atoms.First(v => workspace.FindAtom(v.AtomId).Element == Element.O);
            var frame = a.transform.parent;
            var h = frame.InverseTransformPoint(hydrogen.transform.position);
            var outward = (h - frame.InverseTransformPoint(oxygen.transform.position)).normalized;
            b.transform.position += frame.TransformPoint(h + outward * (1.9f * LabMetrics.MetersPerAngstrom)) - acceptor.transform.position;
            lens.Inspector.Show(a);
            Assert.Greater(lens.Inspector.HydrogenBondHints, 0);
            Assert.IsFalse(lens.Inspector.ShowingDetails);
            StringAssert.DoesNotContain("measured reference geometry", lens.Inspector.CardText);
            Button("Lens Details").Press();
            Assert.IsTrue(lens.Inspector.ShowingDetails);
            StringAssert.Contains("measured reference geometry", lens.Inspector.CardText);

            a.transform.position -= frame.TransformVector(outward * (4f * LabMetrics.MetersPerAngstrom));
            lens.Inspector.Show(a);
            Assert.AreEqual(0, lens.Inspector.HydrogenBondHints);
            StringAssert.DoesNotContain("est. H···O 1.9", lens.Inspector.CardText);
            a.transform.position += frame.TransformVector(outward * (4f * LabMetrics.MetersPerAngstrom));
            lens.Inspector.Show(a);
            Assert.Greater(lens.Inspector.HydrogenBondHints, 0);
            b.transform.Rotate(Vector3.up, 180f, Space.World);
            lens.Inspector.Show(a);
            int afterRotation = lens.Inspector.HydrogenBondHints;
            string detailsAfterRotation = lens.Inspector.DetailsText;
            lens.Inspector.Show(null);
            lens.Inspector.Show(a);
            Assert.AreEqual(afterRotation, lens.Inspector.HydrogenBondHints, "Rotation refreshes the same way reacquiring the model does.");
            Assert.AreEqual(detailsAfterRotation, lens.Inspector.DetailsText);
        }

        [UnityTest]
        public IEnumerator Lens_ChoosesNearestModelOrSample_AndMarksTheTarget()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            _kit.Ensure(ToolId.WhyLens);
            _kit.Ensure(ToolId.ThermalChamber);
            var chamberTool = _kit.Get(ToolId.ThermalChamber);
            var chamber = chamberTool.GetComponent<ThermalChamber>();
            var water = ctx.Content.Catalog.Find("water").Graph;
            var sample = ctx.Samples.Create(new ModelSnapshot(water.Atoms, water.Bonds), "room");
            Assert.IsTrue(sample.Ok, sample.Detail);
            chamber.Show(sample.Sample.Id);
            var added = ctx.Editor.Apply(new GraphCommand.AddModel(ctx.Content.Catalog.Find("methane").Graph), ctx.Editor.Current.Revision);
            Assert.IsTrue(added.Ok, added.Detail);
            yield return Frames(3);
            for (int i = 0; i < 240 && ctx.Workspace.Relaxing; i++) yield return null;
            var model = ctx.Workspace.Models.First(m => m.Contains(added.CreatedIds[0]));
            var lens = ctx.LabRoot.GetComponentInChildren<WhyLens>();
            var grab = lens.GetComponent<XRGrabInteractable>();
            var handObject = new GameObject("Nearest lens target test controller");
            handObject.transform.SetParent(ctx.LabRoot);
            var hand = handObject.AddComponent<FeedbackTestInteractor>();
            hand.interactionManager = grab.interactionManager;
            hand.transform.position = lens.transform.Find("Handle").position;
            hand.Target = grab;
            hand.Selecting = true;
            grab.attachEaseInTime = 0;
            grab.interactionManager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)grab);
            yield return Frames(3);
            var point = lens.transform.position;
            chamberTool.Show(point + Vector3.up * (.22f - ThermalChamber.Height / 2f), Quaternion.identity);
            model.transform.position += point + Vector3.right * .1f - model.Centroid();
            yield return Frames(2);
            Assert.AreSame(model, lens.Inspector.Target);
            Assert.IsFalse(lens.InspectingSample);
            Assert.IsTrue(lens.transform.Find("Inspection Target Ring").GetComponent<LineRenderer>().enabled);
            var targetLabel = lens.transform.Find("Inspection Target").GetComponent<TMPro.TextMeshPro>();
            var paper = lens.transform.Find("Lens Card/Inspection Paper");
            float paperLeft = lens.transform.InverseTransformPoint(paper.TransformPoint(Vector3.left * .5f)).x;
            float targetRight = targetLabel.transform.localPosition.x + targetLabel.rectTransform.rect.xMax;
            Assert.Greater(paperLeft - targetRight, .005f, "The live target label has space beside the explanation card.");
            chamberTool.Show(point + Vector3.up * (.08f - ThermalChamber.Height / 2f), Quaternion.identity);
            yield return Frames(2);
            Assert.IsTrue(lens.InspectingSample);
            Assert.IsNull(lens.Inspector.Target);
            Assert.IsTrue(chamber.Field.RepresentativeHandle.enabled);
            hand.Target = null;
            hand.Selecting = false;
            grab.interactionManager.SelectExit((IXRSelectInteractor)hand, (IXRSelectInteractable)grab);
        }

        [UnityTest]
        public IEnumerator Lens_DetailPagesRemainReadableAndBounded_InBothLanguagesAndSizes()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            var compound = ctx.Content.Catalog.Find("methanol");
            var added = ctx.Editor.Apply(new GraphCommand.AddModel(compound.Graph), ctx.Editor.Current.Revision);
            Assert.IsTrue(added.Ok, added.Detail);
            yield return Frames(3);
            for (int i = 0; i < 240 && ctx.Workspace.Relaxing; i++) yield return null;
            _kit.Ensure(ToolId.WhyLens);
            var lens = ctx.LabRoot.GetComponentInChildren<WhyLens>();
            lens.enabled = false;
            lens.Inspector.Show(ctx.Workspace.Models.First(m => m.Contains(added.CreatedIds[0])));
            lens.Inspector.ShowDetails(true);
            var copy = InspectionCopy.Create(ctx, compound, lens.transform.position + Vector3.right * .6f, Quaternion.identity);
            copy.GetComponentInChildren<InspectionPages>().ToggleButton.Press();
            var labels = new[] { lens.transform.Find("Lens Card").GetComponent<TMPro.TextMeshPro>(),
                copy.transform.Find("Info").GetComponent<TMPro.TextMeshPro>() };
            string originalLanguage = LabText.Current;
            float originalScale = Shapes.TextScale;
            try
            {
                foreach (var language in new[] { LabText.English, LabText.ChineseSimplified })
                foreach (float scale in new[] { 1f, 1.5f })
                {
                    LabText.Use(language);
                    Shapes.TextScale = scale;
                    yield return Frames(3);
                    foreach (var label in labels)
                    {
                        var pages = label.GetComponent<InspectionPages>();
                        Assert.GreaterOrEqual(pages.PageCount, 1);
                        Assert.IsFalse(label.enableAutoSizing);
                        Assert.AreEqual(.085f * scale, label.fontSize, .0001f, "Pagination preserves the selected text size.");
                        var box = label.rectTransform.rect;
                        foreach (var button in label.GetComponentsInChildren<PokeButton>(true))
                        {
                            var cap = button.transform.Find("Cap");
                            float buttonTop = button.transform.localPosition.y + cap.localScale.y / 2f;
                            Assert.Less(buttonTop, box.yMin - .005f, "Navigation stays below the text box.");
                        }
                        for (int page = 1; page <= pages.PageCount; page++)
                        {
                            pages.ShowPage(page);
                            label.ForceMeshUpdate();
                            int visible = 0;
                            for (int i = 0; i < label.textInfo.characterCount; i++)
                            {
                                var character = label.textInfo.characterInfo[i];
                                if (!character.isVisible || character.pageNumber != page - 1) continue;
                                visible++;
                                Assert.GreaterOrEqual(character.bottomLeft.x, box.xMin - .002f);
                                Assert.GreaterOrEqual(character.bottomLeft.y, box.yMin - .002f);
                                Assert.LessOrEqual(character.topRight.x, box.xMax + .002f);
                                Assert.LessOrEqual(character.topRight.y, box.yMax + .002f);
                            }
                            Assert.Greater(visible, 0, "Every navigable page has visible content.");
                            bool capture = language == LabText.English && scale == 1f || language == LabText.ChineseSimplified && scale == 1.5f;
                            if (capture && (page == 1 || page == pages.PageCount))
                                CaptureView($"artifacts/toolkit-polish/{label.name.Replace(' ', '-')}-{language}-{scale:0.0}-page-{page}.png",
                                    label.transform.TransformPoint(new Vector3(0, -.037f, 0)), label.transform.forward, .19f, label.transform);
                        }
                        pages.ShowPage(1);
                        var next = label.transform.Find(pages.ToggleButton.name + " Next Page").GetComponent<PokeButton>();
                        if (language == LabText.English && scale == 1f && pages.PageCount > 1)
                        {
                            next.Press();
                            Assert.AreEqual(2, pages.Page);
                            label.transform.Find(pages.ToggleButton.name + " Previous Page").GetComponent<PokeButton>().Press();
                            Assert.AreEqual(1, pages.Page);
                        }
                    }
                }
            }
            finally
            {
                LabText.Use(originalLanguage);
                Shapes.TextScale = originalScale;
            }
        }

        [UnityTest]
        public IEnumerator SampleChamber_ShowsSolidMaterial_AndClearsItForLensOtherPhaseOrEmpty()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            _kit.Ensure(ToolId.ThermalChamber);
            var chamber = _kit.Get(ToolId.ThermalChamber).GetComponent<ThermalChamber>();
            var salt = ctx.Content.Catalog.Find("sodium-chloride").Graph;
            var solid = ctx.Samples.Create(new ModelSnapshot(salt.Atoms, salt.Bonds), "room");
            Assert.IsTrue(solid.Ok, solid.Detail);
            chamber.Show(solid.Sample.Id);
            yield return Frames(3);
            Assert.IsTrue(chamber.SolidSampleVisible, "A solid sample has visible material before using the lens.");
            StringAssert.Contains("Solid appearance is illustrative.", chamber.ReadoutText);
            var material = chamber.transform.Find("Solid Sample");
            Assert.Greater(material.GetComponentsInChildren<MeshRenderer>().Length, 0);
            Assert.IsEmpty(material.GetComponentsInChildren<Collider>(), "The visual sample does not add competing grabs.");
            CaptureView("artifacts/toolkit-polish/solid-sample-visible.png", chamber.transform.TransformPoint(new Vector3(0, .12f, 0)),
                chamber.transform.TransformDirection(new Vector3(0, -.2f, 1f).normalized), .23f, chamber.transform);
            const string filledWindowPath = "artifacts/toolkit-polish/solid-sample-window-filled.png";
            const string revealedWindowPath = "artifacts/toolkit-polish/solid-sample-window-revealed.png";
            var windowCenter = chamber.transform.TransformPoint(new Vector3(0, .155f, 0));
            CaptureView(filledWindowPath, windowCenter, chamber.transform.forward, .045f, chamber.transform);

            chamber.Field.Revealing = true;
            yield return Frames(2);
            Assert.IsFalse(chamber.SolidSampleVisible, "The lens reveals ions without the material obscuring them.");
            CaptureView(revealedWindowPath, windowCenter, chamber.transform.forward, .045f, chamber.transform);
            var filledWindow = new Texture2D(2, 2);
            var revealedWindow = new Texture2D(2, 2);
            try
            {
                filledWindow.LoadImage(System.IO.File.ReadAllBytes(filledWindowPath));
                revealedWindow.LoadImage(System.IO.File.ReadAllBytes(revealedWindowPath));
                var filledPixels = filledWindow.GetPixels32();
                var revealedPixels = revealedWindow.GetPixels32();
                Assert.AreEqual(filledPixels.Length, revealedPixels.Length);
                int changed = 0;
                for (int i = 0; i < filledPixels.Length; i++)
                {
                    var a = filledPixels[i];
                    var b = revealedPixels[i];
                    if (System.Math.Abs(a.r - b.r) + System.Math.Abs(a.g - b.g) + System.Math.Abs(a.b - b.b) > 30) changed++;
                }
                Assert.Greater(changed, 500, "The solid amount must be visibly present through the exposed vessel window.");
            }
            finally
            {
                Object.DestroyImmediate(filledWindow);
                Object.DestroyImmediate(revealedWindow);
            }
            chamber.Field.Revealing = false;
            yield return Frames(2);
            Assert.IsTrue(chamber.SolidSampleVisible);

            var water = ctx.Content.Catalog.Find("water").Graph;
            var liquid = ctx.Samples.Create(new ModelSnapshot(water.Atoms, water.Bonds), "room");
            Assert.IsTrue(liquid.Ok, liquid.Detail);
            chamber.Show(liquid.Sample.Id);
            yield return Frames(2);
            Assert.IsFalse(chamber.SolidSampleVisible, "A liquid sample replaces the solid material.");
            chamber.Show(solid.Sample.Id);
            yield return Frames(2);
            Assert.IsTrue(chamber.SolidSampleVisible);
            ctx.Samples.Remove(solid.Sample.Id);
            yield return Frames(2);
            Assert.IsFalse(chamber.SolidSampleVisible, "Empty chamber clears the solid material.");
        }
    }
}
#endif
