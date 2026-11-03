using System.Collections.Generic;
using System.Text;
using DrMole.Application;
using DrMole.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace DrMole.Presentation
{
    // F02: the full periodic table is the atom source. Tiles of buildable elements (CHEM01/CHEM06) are grabbable
    // (grab and pull to take an atom); every other element is dimmed and reference-only. Hovering any tile shows its card;
    // tapping it (fingertip poke or ray trigger) opens the element panel beside the table.
    public sealed class PeriodicTable : MonoBehaviour
    {
        public const float Pitch = 0.025f;
        const float TileGap = 0.003f;
        const float FBlockGap = 0.008f;
        const float Tilt = 55f;
        const int Columns = 18;
        const int MainRows = 7;
        const float HighlightBorder = 0.0025f;

        LabContext _ctx;
        Transform _board;
        readonly Dictionary<int, ReferenceElement> _cells = new Dictionary<int, ReferenceElement>();
        XRSimpleInteractable _select;
        Transform _highlight;
        readonly Dictionary<Element, int> _dispenseCharges = new Dictionary<Element, int>();

        public ElementPanel Panel { get; private set; }

        public static PeriodicTable Create(LabContext ctx, Transform parent)
        {
            var go = Shapes.Empty("Periodic Table", parent);
            var table = go.AddComponent<PeriodicTable>();
            table._ctx = ctx;
            // The board leans back like a lectern; local +Y runs up the table, -Z faces the user.
            table._board = Shapes.Empty("Board", go.transform).transform;
            table._board.localRotation = Quaternion.Euler(Tilt, 0, 0);
            table.Build();
            // Upright beside the board's right edge, turned toward the user; its top sits above the board.
            float right = Columns * Pitch / 2f + 0.015f + ElementPanel.Width / 2f;
            table.Panel = ElementPanel.Create(ctx, table, go.transform, new Vector3(right, 0.36f, 0.12f), Quaternion.Euler(10f, 20f, 0f));
            return table;
        }

        static float Height => MainRows * Pitch + FBlockGap + 2 * Pitch;

        // CHEM11: the local state a tile's atom is taken in (Na+, Cl or Cl-), chosen explicitly on the element panel.
        public int DispenseCharge(Element element) =>
            _dispenseCharges.TryGetValue(element, out var charge) ? charge : LocalStates.DefaultCharge(element);

        public void SetDispenseCharge(Element element, int charge)
        {
            if (LocalStates.Find(element, charge) != null) _dispenseCharges[element] = charge;
        }

        // Board-local center of a display cell (row 1-7 main grid, 9-10 f-block rows).
        static Vector3 CellCenter(int row, int column)
        {
            float x = (column - (Columns + 1) / 2f) * Pitch;
            float fromTop = row <= MainRows ? row - 0.5f : MainRows + FBlockGap / Pitch + (row - 9) + 0.5f;
            return new Vector3(x, Height - fromTop * Pitch, 0f);
        }

        void Build()
        {
            var backing = new List<CombineInstance>();
            var buildable = new List<CombineInstance>();
            var cube = CubeMesh();
            var rows = new Dictionary<int, StringBuilder>();
            var tile = new Vector3(Pitch - TileGap, Pitch - TileGap, 0.004f);

            foreach (var e in _ctx.Content.PeriodicTable)
            {
                _cells[e.Row * 100 + e.Column] = e;
                bool canBuild = e.TryGetBuildable(out var element);
                var center = CellCenter(e.Row, e.Column) + new Vector3(0, 0, canBuild ? -0.003f : 0f);
                var instance = new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(center, Quaternion.identity, tile) };
                (canBuild ? buildable : backing).Add(instance);

                if (!rows.TryGetValue(e.Row, out var line)) rows[e.Row] = line = new StringBuilder();
                float left = (e.Column - 1) / (float)Columns * 100f;
                line.Append($"<pos={left + 0.9f:0.##}%>");
                line.Append(canBuild ? $"<b><color=#FFFFFF>{e.Symbol}</color></b>" : $"<color=#9AA3AD>{e.Symbol}</color>");

                if (canBuild) AtomTile.Create(_ctx, this, _board, center + new Vector3(0, 0, -0.008f), element);
            }

            Combined("Reference Tiles", backing, _ctx.Theme.enamel);
            Combined("Buildable Tiles", buildable, _ctx.Theme.button);

            // One symbol label per row keeps the table to a handful of text meshes.
            foreach (var pair in rows)
            {
                var y = CellCenter(pair.Key, 1).y;
                var label = Shapes.Label("Row " + pair.Key, _board, new Vector3(0, y, -0.0055f), pair.Value.ToString(), 0.085f,
                    Columns * Pitch, TextAlignmentOptions.MidlineLeft);
                label.rectTransform.sizeDelta = new Vector2(Columns * Pitch, Pitch);
            }

            var hover = Shapes.Primitive(PrimitiveType.Cube, "Hover", _board, new Vector3(0, Height / 2f, 0.001f),
                new Vector3(Columns * Pitch, Height, 0.006f), null, keepCollider: true);
            hover.GetComponent<Renderer>().enabled = false;
            CreateSelect(hover);
            Tooltip.AddAt(hover, Describe);

            _highlight = Shapes.Primitive(PrimitiveType.Cube, "Selected Tile", _board, Vector3.zero,
                new Vector3(Pitch - TileGap + 2 * HighlightBorder, Pitch - TileGap + 2 * HighlightBorder, 0.003f), _ctx.Theme.hover).transform;
            _highlight.gameObject.SetActive(false);

            var title = Shapes.Label("Title", _board, new Vector3(0, Height + 0.012f, -0.002f), "Periodic table", 0.08f, 0.2f);
            title.alignment = TextAlignmentOptions.Center;
        }

        void Combined(string name, List<CombineInstance> parts, Material material)
        {
            if (parts.Count == 0) return;
            var go = Shapes.Empty(name, _board);
            var mesh = new Mesh { name = name };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        static Mesh CubeMesh()
        {
            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(temp);
            return mesh;
        }

        // The board's own interactable: fingertip pokes select it; it never grabs, so tiles and the tool handle keep theirs.
        void CreateSelect(GameObject hover)
        {
            hover.SetActive(false);
            var collider = hover.GetComponent<Collider>();
            _select = hover.AddComponent<XRSimpleInteractable>();
            _select.colliders.Add(collider);
            _select.selectFilters.Add(PokeOnly.Instance);
            var poke = hover.AddComponent<XRPokeFilter>();
            poke.pokeCollider = collider;
            poke.pokeInteractable = _select;
            _select.selectEntered.AddListener(args => InspectAt(args.interactorObject.transform.position));
            hover.SetActive(true);
        }

        void Update()
        {
            var hovering = _select.interactorsHovering;
            for (int i = 0; i < hovering.Count; i++)
                if (PokeButton.TriggerPressed(hovering[i]) && Tooltip.TryPointOf(hovering[i], out var point))
                {
                    InspectAt(point);
                    return;
                }
        }

        void InspectAt(Vector3 worldPoint)
        {
            if (TryCellAt(worldPoint, out var e)) Inspect(e);
        }

        // Opens (or switches) the element panel and marks the tile. Also used by tests.
        public void Inspect(ReferenceElement e)
        {
            Debug.Log($"[DrMole] Inspect {e.Symbol}");
            Panel.Open(e);
            _highlight.localPosition = CellCenter(e.Row, e.Column) + new Vector3(0, 0, 0.0015f);
            _highlight.gameObject.SetActive(true);
        }

        public bool Inspect(int atomicNumber)
        {
            foreach (var e in _cells.Values)
                if (e.AtomicNumber == atomicNumber)
                {
                    Inspect(e);
                    return true;
                }
            return false;
        }

        public void Inspect(Element element) => Inspect(_ctx.Content.Card(element).AtomicNumber);

        void LateUpdate()
        {
            if (!Panel.IsOpen && _highlight.gameObject.activeSelf) _highlight.gameObject.SetActive(false);
        }

        bool TryCellAt(Vector3 worldPoint, out ReferenceElement e)
        {
            var local = _board.InverseTransformPoint(worldPoint);
            int column = Mathf.FloorToInt(local.x / Pitch + Columns / 2f) + 1;
            float fromTop = (Height - local.y) / Pitch;
            int row = fromTop < MainRows ? Mathf.FloorToInt(fromTop) + 1
                : Mathf.FloorToInt(fromTop - MainRows - FBlockGap / Pitch) + 9;
            return _cells.TryGetValue(row * 100 + column, out e);
        }

        string Describe(Vector3 worldPoint)
        {
            if (!TryCellAt(worldPoint, out var e)) return null;
            return e.TryGetBuildable(out var element) ? AtomTile.CardText(_ctx, element, DispenseCharge(element)) : ReferenceCard(e);
        }

        static string ReferenceCard(ReferenceElement e)
        {
            string state = string.IsNullOrEmpty(e.StandardState) ? "" : ", " + e.StandardState.ToLowerInvariant();
            return $"<b>{e.Symbol}</b>  {e.Name}\nAtomic number {e.AtomicNumber}\nAtomic mass {e.AtomicMass:0.###}\n" +
                   $"{e.Category}{state}\n<size=70%>Reference only: not buildable in this lab. Tap for more. Source {e.SourceRef}</size>";
        }

        sealed class PokeOnly : IXRSelectFilter
        {
            public static readonly PokeOnly Instance = new PokeOnly();
            public bool canProcess => true;
            public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) => interactor is XRPokeInteractor;
        }
    }

    // A buildable element's tile: grab it and pull away to take an atom. The atom stays hidden in the tile
    // and only appears in the hand while it is being pulled. A quick pinch released in place, or a ray trigger,
    // opens the element panel instead.
    public sealed class AtomTile : MonoBehaviour
    {
        const float MaxDispenserDiameter = 0.036f;
        const float GrabDiameter = PeriodicTable.Pitch - 0.003f;
        const double InspectTapSeconds = 0.4;

        LabContext _ctx;
        PeriodicTable _table;
        Element _element;
        Transform _socket;
        XRGrabInteractable _dispenser;
        Renderer _atomRenderer;
        GameObject _symbol;
        TextMeshPro _symbolText;
        double _grabTime;
        bool _returnPending;

        public static AtomTile Create(LabContext ctx, PeriodicTable table, Transform parent, Vector3 localSocket, Element element)
        {
            var go = Shapes.Empty("Tile " + element, parent, localSocket);
            var tile = go.AddComponent<AtomTile>();
            tile._ctx = ctx;
            tile._table = table;
            tile._element = element;
            tile._socket = go.transform;
            tile.BuildDispenser();
            return tile;
        }

        public static string CardText(LabContext ctx, Element element, int charge)
        {
            var card = ctx.Content.Card(element);
            return card == null
                ? element.ToString()
                : $"<b>{card.Element}</b>  {card.Name}\nAtomic number {card.AtomicNumber}\nAtomic mass {card.AtomicMass:0.###}\n" +
                  $"{RuleLine(element, charge)}\n" +
                  $"<size=70%>Pinch and pull to take one; tap for more. Source {card.SourceRef}</size>";
        }

        // CHEM11 local states: covalent valence units (a double bond uses two) and ionic links for charged states.
        public static string RuleLine(Element element, int charge)
        {
            var state = LocalStates.Find(element, charge);
            string label = LocalStates.Label(element, charge);
            if (state == null) return $"{label} is not a supported state in this lab";
            if (state.ValenceUnits == 0 && state.IonicSlots == 0)
                return $"In this lab: a lone {label} atom does not connect; take it as an ion to make ionic links";
            var parts = new List<string>();
            if (state.ValenceUnits > 0)
                parts.Add($"{state.ValenceUnits} connection{(state.ValenceUnits == 1 ? "" : "s")}" +
                          (state.ValenceUnits > 1 ? "; a double or triple bond uses 2 or 3" : ""));
            if (state.IonicSlots > 0)
                parts.Add($"ionic links to {(charge > 0 ? "anions" : "cations")} (up to {state.IonicSlots})");
            return $"In this lab, {label}: " + string.Join("; ", parts);
        }

        void BuildDispenser()
        {
            var go = Shapes.Primitive(PrimitiveType.Sphere, "Dispenser " + _element, transform, Vector3.zero,
                Vector3.one * GrabDiameter, _ctx.Theme.Atom(_element), keepCollider: true);
            go.SetActive(false);
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            _dispenser = go.AddComponent<XRGrabInteractable>();
            _dispenser.movementType = XRBaseInteractable.MovementType.Instantaneous;
            _dispenser.throwOnDetach = false;
            _dispenser.retainTransformParent = true;
            _dispenser.selectEntered.AddListener(args =>
            {
                Debug.Log($"[DrMole] Tile {_element} taken by {args.interactorObject.transform.name}");
                _grabTime = _ctx.Tracking.Now;
                ShowAtom(true);
            });
            _dispenser.selectExited.AddListener(_ => OnReleased());
            go.SetActive(true);
            _atomRenderer = go.GetComponent<Renderer>();
            _symbolText = Shapes.Label("Symbol", go.transform, new Vector3(0, 0, -0.55f), _element.ToString(), 4f, 1f);
            _symbolText.color = LabTheme.SymbolColor(_element);
            _symbol = _symbolText.gameObject;
            ShowAtom(false);
            Tooltip.Add(go, () => _dispenser.isSelected ? null : CardText(_ctx, _element, _table.DispenseCharge(_element)));
        }

        // Idle, the grab target is an invisible sphere over the tile; held, it is the atom at its lab size.
        void ShowAtom(bool held)
        {
            float diameter = held ? Mathf.Min(LabMetrics.AtomRadius(_element) * 2f, MaxDispenserDiameter) : GrabDiameter;
            _dispenser.transform.localScale = Vector3.one * diameter;
            _atomRenderer.enabled = held;
            _symbolText.text = LocalStates.Label(_element, _table.DispenseCharge(_element));
            _symbol.SetActive(held);
        }

        void OnReleased()
        {
            var pos = _dispenser.transform.position;
            bool taken = !_ctx.Tracking.LostSince(_grabTime)
                         && Vector3.Distance(pos, _socket.position) > LabMetrics.DispenseDistance;
            if (taken)
            {
                var ws = _ctx.Editor.Current;
                var result = _ctx.Editor.Apply(new GraphCommand.AddAtom(_element, _table.DispenseCharge(_element)), ws.Revision);
                if (result.Ok) _ctx.Workspace.SetPose(result.CreatedIds[0], pos);
            }
            Debug.Log($"[DrMole] Tile {_element} released, atom added={taken}");
            if (!taken && _ctx.Tracking.Now - _grabTime < InspectTapSeconds) _table.Inspect(_element);
            // Socket replenishes; a cancelled take returns the preview without duplicating atoms.
            _returnPending = true;
        }

        void Update()
        {
            if (_dispenser.isSelected) return;
            var hovering = _dispenser.interactorsHovering;
            for (int i = 0; i < hovering.Count; i++)
                if (PokeButton.TriggerPressed(hovering[i]))
                {
                    _table.Inspect(_element);
                    return;
                }
        }

        void LateUpdate()
        {
            if (!_returnPending || _dispenser.isSelected) return;
            _returnPending = false;
            _dispenser.transform.SetPositionAndRotation(_socket.position, _socket.rotation);
            ShowAtom(false);
        }
    }
}
