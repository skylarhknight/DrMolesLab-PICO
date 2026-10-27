using System;
using System.Collections.Generic;

namespace DrMole.Application
{
    public enum SurfaceKind { Other, Table }

    // A detected flat rectangle in world coordinates (meters). Axis is the unit width direction in
    // the XZ plane; the depth direction is perpendicular to it. Vendor types never leave the adapter.
    public readonly struct SurfacePlane
    {
        public readonly string Id;
        public readonly float CenterX, CenterY, CenterZ;
        public readonly float AxisX, AxisZ;
        public readonly float HalfWidth, HalfDepth;
        public readonly bool FacesUp;
        public readonly SurfaceKind Kind;

        public SurfacePlane(string id, float centerX, float centerY, float centerZ, float axisX, float axisZ,
            float halfWidth, float halfDepth, bool facesUp, SurfaceKind kind)
        {
            Id = id;
            CenterX = centerX;
            CenterY = centerY;
            CenterZ = centerZ;
            float len = (float)Math.Sqrt(axisX * axisX + axisZ * axisZ);
            AxisX = len > 1e-5f ? axisX / len : 1f;
            AxisZ = len > 1e-5f ? axisZ / len : 0f;
            HalfWidth = halfWidth;
            HalfDepth = halfDepth;
            FacesUp = facesUp;
            Kind = kind;
        }
    }

    // PlacementAdapter (docs/CONTRACTS): reports detected surfaces. Unsupported or denied resolves
    // to the digital bench; Start after Denied must not prompt again. SpaceRevision increments when
    // the reference space changes (recenter); placements made in the old space are no longer valid.
    public interface ISurfaceSource
    {
        CapabilityState State { get; }
        IReadOnlyList<SurfacePlane> Planes { get; }
        int SpaceRevision { get; }
        void Start();
        void Stop();
    }

    public readonly struct SurfacePick
    {
        public readonly SurfacePlane Plane;
        // Where the bench center goes on the plane (world XZ; height is Plane.CenterY).
        public readonly float BenchX, BenchZ;

        public SurfacePick(SurfacePlane plane, float benchX, float benchZ)
        {
            Plane = plane;
            BenchX = benchX;
            BenchZ = benchZ;
        }
    }

    // Chooses the table the user can reach in front of them. Thresholds are tuning values (D04).
    public static class SurfacePicker
    {
        public const float MinDropBelowHead = 0.2f;
        public const float MaxDropBelowHead = 0.9f;
        public const float MaxReach = 0.9f;
        public const float MaxAngleDegrees = 60f;
        public const float MinHalfWidth = 0.225f;
        public const float MinHalfDepth = 0.15f;
        // Bench center is kept this far inside the plane edge (or at the plane center if smaller).
        public const float EdgeInset = 0.25f;

        public static bool TryPick(IReadOnlyList<SurfacePlane> planes, float headX, float headY, float headZ,
            float forwardX, float forwardZ, out SurfacePick pick)
        {
            pick = default;
            if (planes == null) return false;
            float fLen = (float)Math.Sqrt(forwardX * forwardX + forwardZ * forwardZ);
            if (fLen < 1e-5f) return false;
            forwardX /= fLen;
            forwardZ /= fLen;
            float minCos = (float)Math.Cos(MaxAngleDegrees * Math.PI / 180.0);

            bool found = false;
            float bestDistance = 0f, bestArea = 0f;
            foreach (var plane in planes)
            {
                if (!plane.FacesUp) continue;
                float drop = headY - plane.CenterY;
                if (drop < MinDropBelowHead || drop > MaxDropBelowHead) continue;
                if (plane.HalfWidth < MinHalfWidth || plane.HalfDepth < MinHalfDepth) continue;

                // Point on the plane nearest the user, pulled inward so the bench sits on the table.
                float dx = headX - plane.CenterX, dz = headZ - plane.CenterZ;
                float u = dx * plane.AxisX + dz * plane.AxisZ;
                float v = dx * -plane.AxisZ + dz * plane.AxisX;
                u = Clamp(u, plane.HalfWidth - Math.Min(EdgeInset, plane.HalfWidth));
                v = Clamp(v, plane.HalfDepth - Math.Min(EdgeInset, plane.HalfDepth));
                float bx = plane.CenterX + u * plane.AxisX - v * plane.AxisZ;
                float bz = plane.CenterZ + u * plane.AxisZ + v * plane.AxisX;

                float tx = bx - headX, tz = bz - headZ;
                float distance = (float)Math.Sqrt(tx * tx + tz * tz);
                if (distance > MaxReach) continue;
                if (distance > 1e-3f && (tx * forwardX + tz * forwardZ) / distance < minCos) continue;

                float area = plane.HalfWidth * plane.HalfDepth;
                if (found && !Better(plane, distance, area, pick.Plane, bestDistance, bestArea)) continue;
                found = true;
                bestDistance = distance;
                bestArea = area;
                pick = new SurfacePick(plane, bx, bz);
            }
            return found;
        }

        // Table label first, then nearest (5 cm ties), then largest.
        static bool Better(SurfacePlane a, float distA, float areaA, SurfacePlane b, float distB, float areaB)
        {
            if (a.Kind != b.Kind) return a.Kind == SurfaceKind.Table;
            if (Math.Abs(distA - distB) > 0.05f) return distA < distB;
            return areaA > areaB;
        }

        static float Clamp(float value, float limit) => value < -limit ? -limit : value > limit ? limit : value;
    }

    // Decides whether a released tool comes to rest on a work surface (bench top or detected table).
    // The tool's base point must lie over the rectangle, Inset inside its edges, and within the
    // height band around the surface; otherwise the tool keeps floating where it was let go.
    public static class SurfaceSnap
    {
        public const float Inset = 0.03f;
        public const float MaxBelow = 0.05f;
        public const float MaxAbove = 0.25f;

        public static bool TryRest(SurfacePlane surface, float baseX, float baseY, float baseZ, out float restY)
        {
            restY = surface.CenterY;
            if (!surface.FacesUp) return false;
            float dy = baseY - surface.CenterY;
            if (dy < -MaxBelow || dy > MaxAbove) return false;
            float dx = baseX - surface.CenterX, dz = baseZ - surface.CenterZ;
            float u = dx * surface.AxisX + dz * surface.AxisZ;
            float v = dx * -surface.AxisZ + dz * surface.AxisX;
            float limitU = Math.Max(0f, surface.HalfWidth - Inset);
            float limitV = Math.Max(0f, surface.HalfDepth - Inset);
            return Math.Abs(u) <= limitU && Math.Abs(v) <= limitV;
        }
    }
}
