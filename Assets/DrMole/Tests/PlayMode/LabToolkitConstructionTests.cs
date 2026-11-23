#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using DrMole.Application;
using DrMole.App;
using DrMole.Domain;
using DrMole.Interaction;
using DrMole.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace DrMole.Tests
{
    public partial class LabToolkitTests
    {
        [UnityTest]
        public IEnumerator Construction_FreshDockHasSelectableBonds_AndUndockCancelsThem()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            _kit.Ensure(ToolId.Cradle);
            var a = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.O), ctx.Editor.Current.Revision).CreatedIds[0];
            var b = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.O), ctx.Editor.Current.Revision).CreatedIds[0];
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddBond(a, b), ctx.Editor.Current.Revision).Ok);
            yield return Frames(3);
            var bondId = ctx.Editor.Current.FindBondBetween(a, b).Id;
            ctx.Workspace.DockModelOf(a);
            yield return Frames(2);
            var target = ctx.Workspace.Models.Single(m => m.Contains(a))
                .GetComponentsInChildren<XRSimpleInteractable>().Single(t => t.name == "Bond Target");
            var manager = Object.FindFirstObjectByType<XRInteractionManager>();
            var handObject = new GameObject("Construction test hand");
            handObject.transform.SetParent(ctx.LabRoot);
            var hand = handObject.AddComponent<FeedbackTestInteractor>();
            hand.interactionManager = manager;
            hand.transform.position = target.transform.position;
            hand.Target = target;
            hand.Selecting = true;
            Assert.IsTrue(manager.IsSelectPossible(hand, target), "The newly docked bond is reachable through XRI.");
            manager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)target);
            yield return null;
            hand.Selecting = false;
            hand.Target = null;
            manager.SelectExit((IXRSelectInteractor)hand, (IXRSelectInteractable)target);
            yield return Frames(3);
            Assert.AreEqual(2, ctx.Editor.Current.FindBond(bondId).Order, "A real first pinch changes the bond.");

            target = ctx.Workspace.Models.Single(m => m.Contains(a))
                .GetComponentsInChildren<XRSimpleInteractable>().Single(t => t.name == "Bond Target");
            hand.Target = target;
            hand.Selecting = true;
            manager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)target);
            yield return null;
            ctx.Workspace.Undock();
            hand.Selecting = false;
            hand.Target = null;
            yield return Frames(3);
            Assert.AreEqual(2, ctx.Editor.Current.FindBond(bondId).Order, "Undocking cancels a pending bond edit.");
            Assert.IsFalse(target.gameObject.activeInHierarchy);
            // IsSelectPossible checks layer/filter compatibility even for an inactive target.
            // Registration, selection cancellation and collider routing determine physical availability.
            Assert.IsFalse(manager.IsRegistered((IXRInteractable)target));
            Assert.IsFalse(target.isSelected);
            Assert.IsFalse(hand.interactablesSelected.Contains(target));
            foreach (var collider in target.colliders)
                Assert.IsFalse(manager.TryGetInteractableForCollider(collider, out _),
                    "An undocked bond collider must not receive hand or ray selection.");
            Assert.IsTrue(ctx.Workspace.Models.Single(m => m.Contains(a)).Grab.enabled);
        }

        [UnityTest]
        public IEnumerator Construction_DockedModelFollowsCradleAndWorkspacePose()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            _kit.Ensure(ToolId.Cradle);
            var added = ctx.Editor.Apply(new GraphCommand.AddModel(ctx.Content.Catalog.Find("water").Graph), ctx.Editor.Current.Revision);
            Assert.IsTrue(added.Ok);
            yield return Frames(3);
            var model = ctx.Workspace.Models.First();
            ctx.Workspace.DockModelOf(model.Atoms[0].AtomId);
            var cradle = _kit.Get(ToolId.Cradle).transform;
            var position = cradle.InverseTransformPoint(model.transform.position);
            var rotation = Quaternion.Inverse(cradle.rotation) * model.transform.rotation;
            _kit.Place(ToolId.Cradle, _kit.Frame.InverseTransformPoint(cradle.position) + new Vector3(.2f, .1f, .15f), 65f);
            yield return Frames(3);
            Assert.Less(Vector3.Distance(position, cradle.InverseTransformPoint(model.transform.position)), .001f);
            Assert.Less(Quaternion.Angle(rotation, Quaternion.Inverse(cradle.rotation) * model.transform.rotation), .01f);
            _kit.Move(_kit.Frame.position + new Vector3(.3f, 0, .1f), Quaternion.Euler(0, 25f, 0) * _kit.Frame.rotation);
            yield return Frames(3);
            Assert.Less(Vector3.Distance(position, cradle.InverseTransformPoint(model.transform.position)), .001f,
                "Moving the whole workspace must not apply the cradle movement twice.");
            Assert.Less(Quaternion.Angle(rotation, Quaternion.Inverse(cradle.rotation) * model.transform.rotation), .01f);
        }

        [UnityTest]
        public IEnumerator Construction_RecoverySeparatesEightModelsAndRemainsStableAwayFromFrame()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            for (int i = 0; i < 8; i++)
                Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddAtom(Element.Ne), ctx.Editor.Current.Revision).Ok);
            yield return Frames(3);
            var models = ctx.Workspace.Models.ToArray();
            Assert.AreEqual(8, models.Length);
            _kit.Place(ToolId.RecoveryTray, Vector3.right * 2.2f, 0);
            foreach (var model in models)
                model.transform.position += _kit.Frame.TransformPoint(Vector3.left * 2.2f) - model.Centroid();
            yield return Frames(3);
            var returned = models.Select(m => m.Centroid()).ToArray();
            for (int i = 0; i < returned.Length; i++)
            {
                Assert.IsFalse(ctx.Tray.IsLost(returned[i]));
                for (int j = 0; j < i; j++)
                    Assert.Greater(Vector3.Distance(returned[i], returned[j]), .065f, "Each atom gets its own clear place.");
            }
            yield return Frames(5);
            for (int i = 0; i < models.Length; i++)
                Assert.Less(Vector3.Distance(returned[i], models[i].Centroid()), .001f, "Recovery does not cycle positions.");

            _kit.PutAway(ToolId.RecoveryTray);
            var camera = Camera.main.transform;
            camera.position += Vector3.right * 3f;
            Assert.AreEqual(8, ctx.Workspace.BringBackModels());
            returned = models.Select(m => m.Centroid()).ToArray();
            foreach (var point in returned)
            {
                Assert.IsFalse(ctx.Tray.IsLost(point));
                Assert.Less(Vector3.Distance(point, camera.position), 1f, "Recovery follows the user's reachable area.");
            }
            yield return Frames(5);
            for (int i = 0; i < models.Length; i++)
                Assert.Less(Vector3.Distance(returned[i], models[i].Centroid()), .001f);
        }

        [UnityTest]
        public IEnumerator Construction_SelectedIonFactsAndLocalizedElementLookup()
        {
            yield return Boot(SimulatedSurface.Denied);
            _kit.Ensure(ToolId.PeriodicTable);
            var table = _kit.Get(ToolId.PeriodicTable).GetComponent<PeriodicTable>();
            Assert.IsTrue(table.Inspect(17));
            var panel = table.Panel;
            panel.StateButtons.Single(b => b.gameObject.activeSelf && b.Text.EndsWith("Cl<sup>-</sup>")).Press();
            yield return null;
            Assert.AreEqual(-1, table.DispenseCharge(Element.Cl));
            var facts = panel.transform.Find("Facts").GetComponent<TMPro.TextMeshPro>().text;
            StringAssert.Contains("Take as Cl<sup>-</sup>:</b> 18 electrons", facts);
            StringAssert.Contains("charge -1", facts);
            StringAssert.Contains("Neutral element reference", facts);
            StringAssert.Contains("Neutral atom", panel.transform.Find("Caption").GetComponent<TMPro.TextMeshPro>().text);
            Assert.AreEqual(17, panel.Model.ElectronCount, "The labeled reference model retains sourced neutral shells.");
            var previousLanguage = LabText.Current;
            try
            {
                LabText.Use(LabText.ChineseSimplified);
                table.Search("氯");
                Assert.AreEqual("Cl", table.Matches[0].Symbol);
                Assert.AreEqual(17, table.Panel.Current.AtomicNumber);
            }
            finally { LabText.Use(previousLanguage); }
            bool reduced = LabMotion.Reduced;
            try
            {
                LabMotion.Reduced = true;
                var rotation = panel.Model.Shell(0).rotation;
                yield return Frames(4);
                Assert.Less(Quaternion.Angle(rotation, panel.Model.Shell(0).rotation), .001f);
            }
            finally { LabMotion.Reduced = reduced; }
        }

        [UnityTest]
        public IEnumerator Construction_CanceledAtomTakeDoesNotDispense()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            _kit.Ensure(ToolId.PeriodicTable);
            var table = _kit.Get(ToolId.PeriodicTable);
            var dispenser = table.GetComponentsInChildren<XRGrabInteractable>().Single(g => g.name == "Dispenser Cl");
            var manager = Object.FindFirstObjectByType<XRInteractionManager>();
            var handObject = new GameObject("Canceled take test hand");
            handObject.transform.SetParent(ctx.LabRoot);
            var hand = handObject.AddComponent<FeedbackTestInteractor>();
            hand.interactionManager = manager;
            hand.Target = dispenser;
            hand.Selecting = true;
            hand.transform.position = dispenser.transform.position;
            dispenser.attachEaseInTime = 0;
            manager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)dispenser);
            yield return Frames(2);
            hand.transform.position += Vector3.back * .2f;
            yield return Frames(3);
            var count = ctx.Editor.Current.Atoms.Count;
            hand.Selecting = false;
            hand.Target = null;
            manager.SelectCancel((IXRSelectInteractor)hand, (IXRSelectInteractable)dispenser);
            yield return Frames(3);
            Assert.AreEqual(count, ctx.Editor.Current.Atoms.Count);
        }
    }
}
#endif
