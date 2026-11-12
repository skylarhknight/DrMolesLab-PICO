using System;
using System.Collections;
using DrMole.Application;
using TMPro;
using UnityEngine;

namespace DrMole.Presentation
{
    // F01 placement chooser for the optional workbench. Turning the bench on looks for a reachable real
    // table; the user confirms it or overrides to the digital bench at any time. No table, unsupported or denied detection falls back to the digital
    // bench without asking again (EXPERIENCE <failure_and_comfort>). Without passthrough the user cannot
    // see the table, so the search waits; a recenter invalidates any placement made in the old space.
    public sealed class BenchPlacement : MonoBehaviour
    {
        const float ScanTimeout = 6f;
        const float PollInterval = 0.25f;
        const float OutlineThickness = 0.006f;

        LabContext _ctx;
        BenchController _bench;
        ISurfaceSource _source;
        Transform _head;
        GameObject _panel;
        TextMeshPro _message;
        PokeButton _useTable;
        PokeButton _useDigital;
        PokeButton _scan;
        GameObject _outline;
        Transform[] _edges;
        Coroutine _scanning;
        bool _hasCandidate;
        SurfacePlane _candidate;
        bool _paused;
        bool _resumeScan;
        int _spaceRevision;

        public static BenchPlacement Create(LabContext ctx, BenchController bench, ISurfaceSource source, Transform head)
        {
            // On its own object so recenters are noticed while the bench is off.
            var placement = Shapes.Empty("Bench Placement", ctx.LabRoot).AddComponent<BenchPlacement>();
            placement._ctx = ctx;
            placement._bench = bench;
            placement._source = source;
            placement._head = head;
            placement._spaceRevision = source != null ? source.SpaceRevision : 0;
            placement.BuildPanel();
            placement.BuildOutline();
            bench.MoveRequested += placement.OnMoveRequested;
            bench.Confirmed += placement.OnConfirmed;
            return placement;
        }

        void BuildPanel()
        {
            _panel = Shapes.Empty("Placement Panel", _bench.transform, new Vector3(0.2f, 0.2f, -BenchController.Depth / 2f + 0.04f));
            _panel.transform.localRotation = Quaternion.Euler(-20f, 0, 0);
            Shapes.Primitive(PrimitiveType.Cube, "Board", _panel.transform, new Vector3(0, 0.01f, 0.006f), new Vector3(0.34f, 0.12f, 0.01f), _ctx.Theme.enamel);
            _message = Shapes.Fit(Shapes.Label("Message", _panel.transform, new Vector3(0, 0.035f, 0), "", 0.09f, 0.32f), new Vector2(0.32f, 0.04f));
            _useTable = PokeButton.Create("Use Table", _panel.transform, new Vector3(-0.08f, -0.025f, -0.01f), new Vector2(0.14f, 0.04f), "Use this table", _ctx.Theme);
            _useTable.Pressed += UseTable;
            _useDigital = PokeButton.Create("Use Digital", _panel.transform, new Vector3(0.08f, -0.025f, -0.01f), new Vector2(0.14f, 0.04f), "Use digital bench", _ctx.Theme);
            _useDigital.Pressed += UseDigital;
            _scan = PokeButton.Create("Scan Again", _panel.transform, new Vector3(-0.08f, -0.025f, -0.01f), new Vector2(0.14f, 0.04f), "Find my table", _ctx.Theme);
            _scan.Pressed += Begin;
            // Confirm only shows on the digital bench, when the Use buttons are hidden, so it takes the right slot.
            _bench.DockConfirm(_panel.transform, new Vector3(0.08f, -0.025f, -0.01f));
        }

        void BuildOutline()
        {
            _outline = Shapes.Empty("Surface Outline", _ctx.LabRoot);
            _edges = new Transform[4];
            for (int i = 0; i < 4; i++)
                _edges[i] = Shapes.Primitive(PrimitiveType.Cube, "Edge", _outline.transform, Vector3.zero, Vector3.one, _ctx.Theme.hover).transform;
            _outline.SetActive(false);
        }

        // The reference space changed (recenter); raised whether or not the bench is on.
        public event Action SpaceChanged;

        // Workbench on: show the bench and look for a table. Off: stop looking and hide it.
        public void SetEnabled(bool on)
        {
            if (on == _bench.IsOn) return;
            if (on)
            {
                _bench.Show();
                Begin();
                return;
            }
            StopScan();
            _resumeScan = false;
            _panel.SetActive(false);
            _bench.Hide();
        }

        // Starts (or restarts) the table search with the bench previewed in front of the user.
        // F17 Load Lab: the saved digital bench pose; no table search.
        public void RestoreDigital(Vector3 position, Quaternion rotation)
        {
            if (!_bench.IsOn) _bench.Show();
            StopScan();
            _resumeScan = false;
            _bench.RestoreDigital(position, rotation);
            _panel.SetActive(false);
        }

        // F01 virtual lab: real tables cannot be seen, so the bench is always the digital one there.
        public bool Virtual { get; private set; }

        public void SetVirtual(bool on)
        {
            if (on == Virtual) return;
            Virtual = on;
            if (!_bench.IsOn) return;
            if (on) Fallback("In the virtual lab the bench is digital.");
            else Begin();
        }

        public void Begin()
        {
            if (!_bench.IsOn) return;
            if (Virtual)
            {
                Fallback("In the virtual lab the bench is digital.");
                return;
            }
            if (_paused)
            {
                _resumeScan = true;
                ShowWaitingForPassthrough();
                return;
            }
            _bench.EnterScanning();
            _hasCandidate = false;
            _outline.SetActive(false);
            _source?.Start();
            ShowPanel("Looking for a table in front of you...", table: false, digital: true, scan: false);
            if (_scanning != null) StopCoroutine(_scanning);
            _scanning = StartCoroutine(Scan());
        }

        IEnumerator Scan()
        {
            var wait = new WaitForSeconds(PollInterval);
            float start = Time.realtimeSinceStartup;
            while (true)
            {
                var state = _source != null ? _source.State : new CapabilityState(Availability.Unavailable, "Surface detection is not available.");
                if (state.Availability == Availability.Unavailable || state.Availability == Availability.Denied)
                {
                    Fallback(state.Reason);
                    yield break;
                }

                // The timeout counts only while detection runs with no table in view: a pending permission
                // prompt can take a while, and a table that drops out gets a full window to come back.
                if (state.Availability != Availability.Available) start = Time.realtimeSinceStartup;

                if (TryPick(out var pick))
                {
                    ShowCandidate(pick);
                    start = Time.realtimeSinceStartup;
                }
                else if (_hasCandidate) LoseCandidate();
                else if (Time.realtimeSinceStartup - start > ScanTimeout)
                {
                    Fallback("No table found within reach.");
                    yield break;
                }
                yield return wait;
            }
        }

        bool TryPick(out SurfacePick pick)
        {
            pick = default;
            if (_head == null || _source == null || _source.State.Availability != Availability.Available) return false;
            var h = _head.position;
            var f = _head.forward;
            return SurfacePicker.TryPick(_source.Planes, h.x, h.y, h.z, f.x, f.z, out pick);
        }

        void ShowCandidate(SurfacePick pick)
        {
            var plane = pick.Plane;
            _candidate = plane;
            _bench.PreviewOnSurface(new Vector3(pick.BenchX, plane.CenterY, pick.BenchZ));
            ShowOutline(plane);
            if (!_hasCandidate)
            {
                _hasCandidate = true;
                Debug.Log($"[DrMole] Surface: planes={_source.Planes.Count} picked={plane.Id} kind={plane.Kind} " +
                          $"size={plane.HalfWidth * 2f:0.00}x{plane.HalfDepth * 2f:0.00} y={plane.CenterY:0.00}");
            }
            ShowPanel("Found a table. Build the lab on it?", table: true, digital: true, scan: false);
        }

        void LoseCandidate()
        {
            _hasCandidate = false;
            _outline.SetActive(false);
            _bench.EnterScanning();
            ShowPanel("Looking for a table in front of you...", table: false, digital: true, scan: false);
        }

        void ShowOutline(SurfacePlane plane)
        {
            var center = new Vector3(plane.CenterX, plane.CenterY + 0.002f, plane.CenterZ);
            var axis = new Vector3(plane.AxisX, 0, plane.AxisZ);
            var perp = new Vector3(-plane.AxisZ, 0, plane.AxisX);
            var rotation = Quaternion.LookRotation(perp, Vector3.up);
            float w = plane.HalfWidth, d = plane.HalfDepth;
            Edge(0, center + perp * d, rotation, w * 2f, OutlineThickness);
            Edge(1, center - perp * d, rotation, w * 2f, OutlineThickness);
            Edge(2, center + axis * w, rotation, OutlineThickness, d * 2f);
            Edge(3, center - axis * w, rotation, OutlineThickness, d * 2f);
            _outline.SetActive(true);
        }

        void Edge(int i, Vector3 position, Quaternion rotation, float sizeX, float sizeZ)
        {
            _edges[i].SetPositionAndRotation(position, rotation);
            _edges[i].localScale = new Vector3(sizeX, 0.002f, sizeZ);
        }

        void UseTable()
        {
            if (!_hasCandidate || _paused) return;
            StopScan();
            _bench.CommitTable(_candidate);
            Debug.Log($"[DrMole] Surface: bench on table at {_bench.transform.position}");
        }

        void UseDigital()
        {
            StopScan();
            _bench.UseDigital();
            ShowPanel("Digital bench. Move it by its handle, then poke Confirm.", table: false, digital: false, scan: CanScan());
        }

        void Fallback(string reason)
        {
            StopScan();
            _bench.UseDigital();
            string text = (string.IsNullOrEmpty(reason) ? "" : reason + " ") + "Move the digital bench by its handle, then Confirm.";
            ShowPanel(text, table: false, digital: false, scan: CanScan());
            Debug.Log("[DrMole] Surface: fallback to digital bench. " + reason);
        }

        void OnMoveRequested()
        {
            if (_bench.Mode == BenchMode.OnTable)
            {
                Begin();
                return;
            }
            _bench.BeginMove();
            ShowPanel("Move the bench by its handle, then poke Confirm.", table: false, digital: false, scan: CanScan());
        }

        void OnConfirmed() => _panel.SetActive(false);

        // Passthrough lost: never offer a table the user cannot see. A bench already on a table stays,
        // since passthrough loss does not move the reference space; an interrupted search resumes.
        public void SetPaused(bool paused)
        {
            if (paused == _paused) return;
            _paused = paused;
            if (paused)
            {
                if (_scanning == null) return;
                _resumeScan = true;
                StopScan();
                _bench.EnterScanning();
                ShowWaitingForPassthrough();
            }
            else if (_resumeScan)
            {
                _resumeScan = false;
                Begin();
            }
        }

        void ShowWaitingForPassthrough() =>
            ShowPanel("Passthrough is off, so your table can't be checked. The search resumes when it returns.",
                table: false, digital: false, scan: false);

        void Update()
        {
            if (_source == null) return;
            int revision = _source.SpaceRevision;
            if (revision == _spaceRevision) return;
            _spaceRevision = revision;
            OnSpaceChanged();
        }

        // Recenter moved the reference space: the table pose and any spatial preview are stale.
        void OnSpaceChanged()
        {
            _ctx.Gate.InvalidateSpace();
            Debug.Log($"[DrMole] Surface: reference space changed (revision {_spaceRevision}); bench on={_bench.IsOn} mode={_bench.Mode}");
            SpaceChanged?.Invoke();
            if (!_bench.IsOn) return;
            if (_bench.Mode == BenchMode.Digital)
            {
                _bench.UseDigital();
                ShowPanel("View recentered. Move the bench by its handle, then poke Confirm.", table: false, digital: false, scan: CanScan());
                return;
            }
            StopScan();
            Begin();
        }

        // A denied or unsupported source is never retried, so the user is not prompted again.
        bool CanScan() => !Virtual && _source != null && _source.State.Availability != Availability.Denied
                                          && _source.State.Availability != Availability.Unavailable;

        void StopScan()
        {
            if (_scanning != null) StopCoroutine(_scanning);
            _scanning = null;
            _hasCandidate = false;
            _outline.SetActive(false);
            _source?.Stop();
        }

        void ShowPanel(string message, bool table, bool digital, bool scan)
        {
            _panel.SetActive(true);
            _message.text = message;
            _useTable.gameObject.SetActive(table);
            _useDigital.gameObject.SetActive(digital);
            _scan.gameObject.SetActive(scan);
        }

        void OnDestroy() => _source?.Stop();
    }
}
