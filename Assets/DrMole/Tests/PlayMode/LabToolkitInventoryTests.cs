#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using DrMole.Application;
using DrMole.App;
using DrMole.Domain;
using DrMole.Platform.Common;
using DrMole.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace DrMole.Tests
{
    public partial class LabToolkitTests
    {
        [UnityTest]
        public IEnumerator Instruments_SixNamedChoicesAndOneSampleOwner()
        {
            yield return Boot(SimulatedSurface.Denied);
            _lab.Context.Guide.Skip();
            var panel = _toolkitPanel();
            panel.Open();
            yield return Frames(2);
            CollectionAssert.AreEquivalent(new[] { "Select PeriodicTable", "Select Cradle", "Select WhyLens",
                "Select ThermalChamber", "Select ComparisonStand", "Select ReactionStation" },
                panel.GetComponentsInChildren<PokeButton>().Where(b => b.name.StartsWith("Select ")).Select(b => b.name));
            foreach (var id in Toolkit.InstrumentIds)
                Assert.IsFalse(string.IsNullOrWhiteSpace(panel.transform.Find("Card " + id + "/Instrument Name")
                    .GetComponent<TMPro.TextMeshPro>().text));
            Button("Select ThermalChamber").Press();
            StringAssert.Contains("supported conditions", panel.transform.Find("Selected Action").GetComponent<TMPro.TextMeshPro>().text);
            Button("Toolkit Take").Press();
            yield return Frames(2);
            var owner = _kit.Get(ToolId.ThermalChamber);
            var pad = _kit.Get(ToolId.MatterMaker);
            Assert.AreSame(owner, pad.Owner);
            Assert.IsTrue(pad.gameObject.activeInHierarchy);
            Assert.IsFalse(pad.Grab.enabled, "The sample pad must never detach from its owning instrument.");
            var padPose = pad.transform.localPosition;
            owner.transform.position += new Vector3(.12f, .06f, .08f);
            owner.transform.rotation *= Quaternion.Euler(0, 35f, 0);
            Assert.AreEqual(padPose, pad.transform.localPosition);
            var handObject = new GameObject("Sample instrument hand");
            handObject.transform.SetParent(_lab.Context.LabRoot);
            var hand = handObject.AddComponent<FeedbackTestInteractor>();
            hand.interactionManager = owner.Grab.interactionManager;
            hand.transform.position = owner.GripPoint.position;
            hand.Target = owner.Grab;
            hand.Selecting = true;
            hand.interactionManager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)owner.Grab);
            Assert.IsTrue(pad.IsHeld, "Sampling must suspend while the combined instrument is carried.");
            hand.transform.position += Vector3.right * .12f;
            yield return Frames(3);
            Assert.Less(Vector3.Distance(padPose, pad.transform.localPosition), .001f);
            hand.Selecting = false;
            hand.Target = null;
            hand.interactionManager.SelectExit((IXRSelectInteractor)hand, (IXRSelectInteractable)owner.Grab);
            yield return Frames(3);
            Assert.IsFalse(pad.IsHeld);
            Object.Destroy(handObject);
            _kit.PutAway(ToolId.MatterMaker);
            Assert.IsFalse(owner.IsOut);
            Assert.IsFalse(pad.IsOut);
            Assert.IsFalse(pad.gameObject.activeInHierarchy);
            _kit.Ensure(ToolId.MatterMaker);
            Assert.IsTrue(owner.IsOut);
            Assert.AreEqual(padPose, pad.transform.localPosition);
            _lab.SaveSession();
            Assert.AreEqual(StoreStatus.Ok, new FileLabSessionStore(_sessionDir).Read(out var session, out var error), error);
            Assert.AreEqual(1, session.Tools.Count(t => t.Tool == ToolId.ThermalChamber.ToString()));
            Assert.IsFalse(session.Tools.Any(t => t.Tool == ToolId.MatterMaker.ToString()));
            CaptureView("artifacts/toolkit-implementation-2026-11-17/toolbox.png", panel.transform.TransformPoint(new Vector3(0, -.20f, 0)),
                panel.transform.forward, .29f, panel.transform);
            panel.Close();
            CaptureView("artifacts/toolkit-implementation-2026-11-17/sample-chamber.png", owner.transform.TransformPoint(new Vector3(-.04f, .12f, -.04f)),
                owner.transform.rotation * new Vector3(.08f, -.42f, 1).normalized, .34f, owner.transform);
        }

        [UnityTest]
        public IEnumerator Instruments_LegacyMakerAndChamberPlacementsMigrateWithoutDuplicateTools()
        {
            yield return BootToTitle(SimulatedSurface.Denied);
            var store = new FileLabSessionStore(_sessionDir);
            var oldPadPosition = new Vector3(-.25f, .12f, .27f);
            var chamberPosition = new Vector3(.2f, .15f, .18f);
            foreach (bool hasChamber in new[] { false, true })
            {
                var record = new LabSessionRecord { Name = "Old lab", GuideCheckpoint = GuideStep.Sandbox.ToString() };
                record.Tools.Add(new ToolPlacementRecord { Tool = ToolId.MatterMaker.ToString(), X = oldPadPosition.x,
                    Y = oldPadPosition.y, Z = oldPadPosition.z, Yaw = 25 });
                if (hasChamber) record.Tools.Add(new ToolPlacementRecord { Tool = ToolId.ThermalChamber.ToString(),
                    X = chamberPosition.x, Y = chamberPosition.y, Z = chamberPosition.z, Yaw = 40 });
                Assert.IsTrue(store.Write(record, out var error), error);
                Assert.IsTrue(_lab.LoadLab());
                yield return Frames(3);
                var owner = _kit.Get(ToolId.ThermalChamber);
                var target = hasChamber ? owner.transform : _kit.Get(ToolId.MatterMaker).transform;
                Assert.IsTrue(owner.IsOut);
                Assert.Less(Vector3.Distance(hasChamber ? chamberPosition : oldPadPosition,
                    _kit.Frame.InverseTransformPoint(target.position)), .002f, "The older saved placement remains recognizable.");
                Assert.AreEqual(1, _lab.Context.LabRoot.GetComponentsInChildren<ThermalChamber>(true).Length);
                _lab.ReturnToTitle();
                yield return Frames(2);
            }
        }

        [UnityTest]
        public IEnumerator Instruments_HelpCollectionAndRecoveryOpenFromTheMenu()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            var guide = _kit.Get(ToolId.Guide).GetComponent<GuidePanel>();
            Assert.IsFalse(guide.Speech.IsOpen);
            yield return Menu("Ask Dr. Mole");
            Assert.IsTrue(guide.Speech.IsOpen);
            StringAssert.Contains("Pinch a tile", guide.Caption);
            Assert.IsNotNull(Button("Help BreakBond"));
            Button("Help BreakBond").Press();
            StringAssert.Contains("Undo", guide.Caption);
            Assert.IsTrue(_kit.IsOut(ToolId.Cradle));
            guide.Speech.FinishSpeech();
            yield return Frames(3);
            CaptureView("artifacts/toolkit-implementation-2026-11-17/help.png", guide.transform.position + Vector3.up * .14f,
                guide.transform.forward, .5f, guide.transform);
            guide.Speech.CloseButton.Press();
            Assert.IsNull(Button("Help BreakBond"));
            _kit.Ensure(ToolId.DiscoveryCabinet);
            var cabinetTool = _kit.Get(ToolId.DiscoveryCabinet);
            cabinetTool.transform.position = Camera.main.transform.position + Vector3.right * 2f;
            yield return Menu("Browse discoveries");
            Assert.IsTrue(_kit.IsOut(ToolId.DiscoveryCabinet));
            Assert.Less(Vector3.Distance(cabinetTool.transform.position, Camera.main.transform.position), 1f,
                "The direct action brings a previously placed collection back into reach.");
            _kit.PutAway(ToolId.DiscoveryCabinet);
            var added = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.C), ctx.Editor.Current.Revision);
            Assert.IsTrue(added.Ok);
            yield return Frames(2);
            var model = ctx.Workspace.Models.Single();
            model.transform.position = Camera.main.transform.position + Vector3.right * 1.1f;
            yield return Menu("Bring back models");
            Assert.Less(Vector3.Distance(model.Centroid(), Camera.main.transform.position), .9f);
            Assert.IsFalse(_kit.IsOut(ToolId.RecoveryTray), "Recovery does not need a separate instrument to be deployed.");
            yield return Menu("Save discovery");
            Assert.IsTrue(_kit.IsOut(ToolId.DiscoveryCabinet));
        }
    }
}
#endif
