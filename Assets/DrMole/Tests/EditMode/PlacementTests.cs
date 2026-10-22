using System.Collections.Generic;
using DrMole.Application;
using NUnit.Framework;

namespace DrMole.Tests
{
    // F01: the bench uses a real table only when one is reachable in front of the user.
    // User stands at the origin with eyes at 1.6 m, looking along +Z.
    public class SurfacePickerTests
    {
        const float HeadY = 1.6f;

        static SurfacePlane Plane(string id, float x = 0f, float y = 0.75f, float z = 0.6f, float halfWidth = 0.6f,
            float halfDepth = 0.4f, bool facesUp = true, SurfaceKind kind = SurfaceKind.Table) =>
            new SurfacePlane(id, x, y, z, 1f, 0f, halfWidth, halfDepth, facesUp, kind);

        static bool Pick(IReadOnlyList<SurfacePlane> planes, out SurfacePick pick) =>
            SurfacePicker.TryPick(planes, 0f, HeadY, 0f, 0f, 1f, out pick);

        [Test]
        public void Empty_NoPick()
        {
            Assert.IsFalse(Pick(new List<SurfacePlane>(), out _));
            Assert.IsFalse(Pick(null, out _));
        }

        [Test]
        public void TableInFront_Picked_BenchKeptInsideEdge()
        {
            Assert.IsTrue(Pick(new[] { Plane("desk") }, out var pick));
            Assert.AreEqual("desk", pick.Plane.Id);
            // Nearest point is the front edge (z 0.2); the bench center is inset toward the plane center.
            Assert.AreEqual(0f, pick.BenchX, 1e-4f);
            Assert.AreEqual(0.6f - (0.4f - SurfacePicker.EdgeInset), pick.BenchZ, 1e-4f);
        }

        [Test]
        public void DownwardOrVertical_Rejected()
        {
            Assert.IsFalse(Pick(new[] { Plane("ceiling", facesUp: false) }, out _));
        }

        [Test]
        public void TooHighOrTooLow_Rejected()
        {
            Assert.IsFalse(Pick(new[] { Plane("floor", y: 0f) }, out _));
            Assert.IsFalse(Pick(new[] { Plane("shelf", y: HeadY - 0.1f) }, out _));
        }

        [Test]
        public void Behind_Rejected()
        {
            Assert.IsFalse(Pick(new[] { Plane("behind", z: -0.8f) }, out _));
        }

        [Test]
        public void TooFar_Rejected()
        {
            Assert.IsFalse(Pick(new[] { Plane("far", z: 2.0f) }, out _));
        }

        [Test]
        public void TooSmall_Rejected()
        {
            Assert.IsFalse(Pick(new[] { Plane("stool", halfWidth: 0.15f, halfDepth: 0.15f) }, out _));
        }

        [Test]
        public void PrefersTableLabelOverNearerSurface()
        {
            var planes = new[] { Plane("counter", z: 0.5f, kind: SurfaceKind.Other), Plane("desk", z: 0.7f) };
            Assert.IsTrue(Pick(planes, out var pick));
            Assert.AreEqual("desk", pick.Plane.Id);
        }

        [Test]
        public void SameKind_PrefersNearer()
        {
            var planes = new[] { Plane("far", z: 0.95f), Plane("near", z: 0.6f) };
            Assert.IsTrue(Pick(planes, out var pick));
            Assert.AreEqual("near", pick.Plane.Id);
        }
    }
}
