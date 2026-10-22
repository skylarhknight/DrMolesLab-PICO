using System.Collections.Generic;
using DrMole.Application;
using UnityEngine;

namespace DrMole.App
{
    public enum SimulatedSurface { Off, Table, NoTable, Denied }

    // Editor-only stand-in for plane detection so the placement flow can be exercised in play mode
    // (DrMole > Simulate Surface). The bootstrap creates it only in the Editor with no XR runtime.
    public sealed class SimulatedSurfaceSource : ISurfaceSource
    {
        const float StartDelay = 1f;
        const string PrefKey = "DrMole.SimulatedSurface";

        readonly SimulatedSurface _mode;
        readonly Transform _head;
        readonly List<SurfacePlane> _table = new List<SurfacePlane>();
        static readonly SurfacePlane[] None = new SurfacePlane[0];
        float _startedAt = -1f;
        int _spaceRevision;

        public static SimulatedSurfaceSource Active { get; private set; }

        public static SimulatedSurface EditorMode
        {
#if UNITY_EDITOR
            get => (SimulatedSurface)UnityEditor.EditorPrefs.GetInt(PrefKey, 0);
            set => UnityEditor.EditorPrefs.SetInt(PrefKey, (int)value);
#else
            get => SimulatedSurface.Off;
            set { }
#endif
        }

        // Play-mode toggle: remove the table to exercise "candidate lost".
        public bool TablePresent { get; set; } = true;

        public SimulatedSurfaceSource(SimulatedSurface mode, Transform head)
        {
            _mode = mode;
            _head = head;
            Active = this;
        }

        public CapabilityState State
        {
            get
            {
                if (_mode == SimulatedSurface.Denied) return new CapabilityState(Availability.Denied, "Simulated: spatial data permission denied.");
                if (_startedAt < 0f) return new CapabilityState(Availability.Unknown, "Simulated: not started.");
                if (Time.realtimeSinceStartup - _startedAt < StartDelay) return new CapabilityState(Availability.NotReady, "Simulated: starting.");
                return new CapabilityState(Availability.Available);
            }
        }

        public IReadOnlyList<SurfacePlane> Planes =>
            _mode == SimulatedSurface.Table && TablePresent && State.IsAvailable ? (IReadOnlyList<SurfacePlane>)_table : None;

        public int SpaceRevision => _spaceRevision;

        public void Start()
        {
            if (_startedAt >= 0f) return;
            _startedAt = Time.realtimeSinceStartup;
            if (_table.Count > 0 || _head == null) return;
            // A 1.2 x 0.7 m desk 0.8 m below the eyes, its near edge 0.3 m in front of the user.
            var forward = Vector3.ProjectOnPlane(_head.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            forward.Normalize();
            var center = _head.position + forward * 0.65f + Vector3.down * 0.8f;
            _table.Add(new SurfacePlane("simulated-desk", center.x, center.y, center.z, forward.z, -forward.x, 0.6f, 0.35f, true, SurfaceKind.Table));
        }

        public void Stop() => _startedAt = -1f;

        public void Recenter() => _spaceRevision++;
    }
}
