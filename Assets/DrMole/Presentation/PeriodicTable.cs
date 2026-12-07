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
    // F02: the full periodic table is the atom source. Tiles carry the atomic number, symbol and name and are colored by
    // category like a classroom table. Every element is buildable: its tile is raised and grabbable (grab and pull to take
    // an atom). An entry outside Element would be drawn dimmed and reference-only. Hovering a tile for HoverSeconds shows its
    // card; tapping it (fingertip poke or ray trigger) opens the element panel beside the table.
    public sealed partial class PeriodicTable : MonoBehaviour
    {
        public const float Pitch = 0.034f;
        const float TileGap = 0.0045f;
        internal const float TileSide = Pitch - TileGap;
        const float FBlockGap = 0.012f;
        const float Tilt = 3f;
        const int Columns = 18;
        const int MainRows = 7;
        const float HighlightBorder = 0.0012f;
        const float LabelZ = -0.0058f;
        Material _floatingInk;
        readonly List<Mesh> _tileMeshes = new List<Mesh>();
        // Cards wait for a short, continuous hover so sweeping across the table does not flash a card per tile.
        public const float HoverSeconds = Tooltip.HoverDwell;
        const float ReferenceDim = 0.45f;

        LabContext _ctx;
        Transform _board;
        readonly Dictionary<int, ReferenceElement> _cells = new Dictionary<int, ReferenceElement>();
        readonly Dictionary<int, TextMeshPro> _nameRows = new Dictionary<int, TextMeshPro>();
        string _nameLanguage;
        float _nameTextScale;
        XRSimpleInteractable _select;
        Transform _highlight;
        readonly Dictionary<Element, int> _dispenseCharges = new Dictionary<Element, int>();
        // F02 search: the last query, its matches (best first) and one ring per matching tile.
        public string Query { get; private set; }
        public IReadOnlyList<ReferenceElement> Matches => _matches;
        public PokeKeyboard Keyboard { get; private set; }
        readonly List<ReferenceElement> _matches = new List<ReferenceElement>();
        readonly List<Transform> _matchMarks = new List<Transform>();
        PokeButton _searchButton;
        TextMeshPro _searchStatus;
        const int MaxMarks = 24;

        public ElementPanel Panel { get; private set; }

        public static PeriodicTable Create(LabContext ctx, Transform parent)
        {
            var go = Shapes.Empty("Periodic Table", parent);
            var table = go.AddComponent<PeriodicTable>();
            table._ctx = ctx;
            // Local +Y runs up the floating grid; -Z faces the user.
            table._board = Shapes.Empty("Board", go.transform).transform;
            table._board.localRotation = Quaternion.Euler(Tilt, 0, 0);
            table.Build();
            // Upright beside the board's right edge, a little in front of it and turned toward the user; its top sits above the board.
            float right = Columns * Pitch / 2f + 0.045f + ElementPanel.Width / 2f;
            table.Panel = ElementPanel.Create(ctx, table, go.transform, new Vector3(right, 0.36f, 0.07f), Quaternion.Euler(10f, 20f, 0f));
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
            var groups = new Dictionary<(string, bool), List<CombineInstance>>();
            var tile = new Vector3(TileSide, TileSide, 0.004f);
            var plate = VillageUI.Plate(tile, cornerFraction: .10f, cornerSteps: 3, keepReadable: true);
            var rows = new Dictionary<int, StringBuilder>();
            var numbers = new Dictionary<int, StringBuilder>();

            foreach (var e in _ctx.Content.PeriodicTable)
            {
                _cells[e.Row * 100 + e.Column] = e;
                bool canBuild = e.TryGetBuildable(out var element);
                var center = CellCenter(e.Row, e.Column) + new Vector3(0, 0, canBuild ? -0.003f : 0f);
                var instance = new CombineInstance { mesh = plate, transform = Matrix4x4.TRS(center, Quaternion.identity, tile) };
                if (!groups.TryGetValue((e.Category, canBuild), out var group)) groups[(e.Category, canBuild)] = group = new List<CombineInstance>();
                group.Add(instance);

                if (!rows.TryGetValue(e.Row, out var line)) rows[e.Row] = line = new StringBuilder();
                if (!numbers.TryGetValue(e.Row, out var numberLine)) numbers[e.Row] = numberLine = new StringBuilder();
                var pos = TextPosition(e.Column);
                line.Append(pos).Append(canBuild ? $"<b>{e.Symbol}</b>" : e.Symbol);
                numberLine.Append(pos).Append(e.AtomicNumber);

                if (canBuild) AtomTile.Create(_ctx, this, _board, center + new Vector3(0, 0, -0.008f), element);
            }

            foreach (var pair in groups)
            {
                var (category, canBuild) = pair.Key;
                var color = CategoryColor(category);
                if (!canBuild) color = Color.Lerp(Color.black, color, ReferenceDim);
                string name = (canBuild ? "Buildable " : "Reference ") + category;
                var material = _ctx.Theme.Tint(canBuild ? _ctx.Theme.button : _ctx.Theme.enamel, "Table " + name, color);
                RegisterFamily(category, Combined(name + " Tiles", pair.Value, material), color);
            }
            Destroy(plate);
            BuildAxes();
            BuildKey();
            BuildSearch();

            // Three text meshes per row keep all 118 cards batched.
            foreach (var pair in rows)
            {
                var y = CellCenter(pair.Key, 1).y;
                // At Largest, the widest two-letter symbol still needs to clear the next tile.
                RowLabel("Row " + pair.Key, pair.Value.ToString(), y + .0006f, .128f, LegendInk, ceiling: .154f);
                RowLabel("Numbers " + pair.Key, numbers[pair.Key].ToString(), y + .0101f, .054f, LegendInk, ceiling: .068f);
                _nameRows[pair.Key] = RowLabel("Names " + pair.Key, "", y - .0099f, .056f, LegendInk, ceiling: .071f, translate: true);
            }
            RefreshTileNames();

            var hover = Shapes.Primitive(PrimitiveType.Cube, "Hover", _board, new Vector3(0, Height / 2f, 0.001f),
                new Vector3(Columns * Pitch, Height, 0.006f), null, keepCollider: true);
            hover.GetComponent<Renderer>().enabled = false;
            CreateSelect(hover);
            Tooltip.AddAt(hover, Describe).Dwell(HoverSeconds);

            _highlight = Shapes.Primitive(PrimitiveType.Cube, "Selected Tile", _board, Vector3.zero,
                new Vector3(TileSide + 2 * HighlightBorder, TileSide + 2 * HighlightBorder, 0.002f), _ctx.Theme.hover).transform;
            _highlight.gameObject.SetActive(false);
        }

        static string TextPosition(int column) =>
            System.FormattableString.Invariant($"<pos={(column - 1 + .14f) * 100f / Columns:0.###}%>");

        void RefreshTileNames()
        {
            if (!isActiveAndEnabled || (_nameLanguage == LabText.Current && _nameTextScale == Shapes.TextScale)) return;
            _nameLanguage = LabText.Current;
            _nameTextScale = Shapes.TextScale;
            const float availableWidth = TileSide - .005f;
            var text = new StringBuilder();
            foreach (var (row, label) in _nameRows)
            {
                text.Clear();
                for (int column = 1; column <= Columns; column++)
                {
                    if (!_cells.TryGetValue(row * 100 + column, out var element)) continue;
                    text.Append(TextPosition(column));
                    // Measure at one point to avoid TMP's 0.01-unit rounding on miniature labels.
                    float width = label.GetPreferredValues("<size=1>" + LabText.T(element.Name) + "</size>").x * label.fontSize;
                    if (width > availableWidth)
                        text.Append("<size=").Append(Mathf.FloorToInt(100f * availableWidth / width)).Append("%>")
                            .Append(element.Name).Append("</size>");
                    else
                        text.Append(element.Name);
                }
                label.text = text.ToString();
                label.havePropertiesChanged = true;
            }
        }

        TextMeshPro RowLabel(string name, string text, float y, float size, Color color, float ceiling = float.PositiveInfinity, bool translate = false)
        {
            var label = Shapes.Label(name, _board, new Vector3(0, y, LabelZ), text, size, Columns * Pitch, TextAlignmentOptions.MidlineLeft, ceiling);
            if (!translate) LabText.Attach(label, translate: false);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.rectTransform.sizeDelta = new Vector2(Columns * Pitch, Pitch);
            label.color = color;
            return label;
        }

        // Loose type must stay readable over bright passthrough as well as the darker VR room.
        void FloatingType(TextMeshPro label)
        {
            if (_floatingInk == null)
            {
                _floatingInk = new Material(label.fontSharedMaterial) { name = "Table axis ink" };
                _floatingInk.EnableKeyword("OUTLINE_ON");
                _floatingInk.SetColor(ShaderUtilities.ID_OutlineColor, Color.white);
                _floatingInk.SetFloat(ShaderUtilities.ID_OutlineWidth, .17f);
                _floatingInk.SetFloat(ShaderUtilities.ID_FaceDilate, .20f);
            }
            label.fontStyle |= FontStyles.Bold;
            label.color = LegendInk;
            label.fontSharedMaterial = _floatingInk;
            label.extraPadding = true;
        }

        void BuildAxes()
        {
            var groups = new StringBuilder();
            for (int column = 1; column <= Columns; column++)
                groups.Append(System.FormattableString.Invariant($"<pos={(column - 1 + (column < 10 ? .43f : .35f)) * 100f / Columns:0.###}%>{column}"));
            FloatingType(RowLabel("Groups", groups.ToString(), Height + .009f, .08f, LegendInk));
            for (int period = 1; period <= MainRows; period++)
            {
                var label = Shapes.Label("Period " + period, _board, new Vector3(-Columns * Pitch / 2f - .007f, CellCenter(period, 1).y, LabelZ),
                    period.ToString(), .078f, .015f);
                FloatingType(label);
            }
            // Link the two detached rows back to the corresponding holes in periods 6 and 7.
            for (int i = 0; i < 2; i++)
            {
                var pos = CellCenter(6 + i, 3) + new Vector3(0, 0, LabelZ);
                var range = Shapes.Label("Series " + (6 + i), _board, pos, i == 0 ? "57–71" : "89–103", .054f, TileSide);
                Shapes.Fit(range, new Vector2(TileSide - .002f, Pitch));
                FloatingType(range);
            }
        }

        // Search fits beside the detached series; show results only while there is an active query.
        void BuildSearch()
        {
            var center = (CellCenter(9, 1) + CellCenter(10, 2)) * .5f;
            _searchButton = PokeButton.CreatePlate("Table Search", _board, center + new Vector3(0, 0, -.010f),
                new Vector2(Pitch * 2 - TileGap, .027f), "Search", _ctx.Theme, VillageUI.Paper(_ctx.Theme), VillageUI.Mint(_ctx.Theme), LegendInk);
            _searchButton.Pressed += () =>
            {
                if (Query != null) ClearSearch();
                else if (Keyboard.IsOpen) Keyboard.Cancel();
                else OpenSearch();
            };
            _searchStatus = Shapes.Fit(Shapes.Label("Search Status", _board, new Vector3(0, Height + .033f, LabelZ),
                "", .083f, Columns * Pitch), new Vector2(Columns * Pitch, .026f));
            FloatingType(_searchStatus);
            _searchStatus.gameObject.SetActive(false);
            Keyboard = PokeKeyboard.Create(_ctx, _board, new Vector3(0, Height * .61f, -.055f));
            var markMaterial = _ctx.Theme.Tint(_ctx.Theme.hover, "Table Search Match", new Color(1f, 0.86f, 0.25f));
            for (int i = 0; i < MaxMarks; i++)
            {
                var mark = Shapes.Primitive(PrimitiveType.Cube, "Match " + i, _board, Vector3.zero,
                    new Vector3(TileSide + 3 * HighlightBorder, TileSide + 3 * HighlightBorder, 0.002f), markMaterial).transform;
                mark.gameObject.SetActive(false);
                _matchMarks.Add(mark);
            }
        }

        public void OpenSearch() => Keyboard.Open("Search elements: English name, symbol or atomic number", "", 16, Search);

        // Also used by tests.
        public void Search(string query)
        {
            _matches.Clear();
            _matches.AddRange(ElementSearch.Find(_cells.Values, query, LabText.T));
            Query = string.IsNullOrWhiteSpace(query) ? null : query.Trim();
            for (int i = 0; i < _matchMarks.Count; i++)
            {
                bool shown = i < _matches.Count;
                _matchMarks[i].gameObject.SetActive(shown);
                if (shown) _matchMarks[i].localPosition = CellCenter(_matches[i].Row, _matches[i].Column) + new Vector3(0, 0, 0.002f);
            }
            if (Query == null) { ClearSearch(); return; }
            _searchButton.Text = "Clear";
            _searchStatus.gameObject.SetActive(true);
            if (_matches.Count == 0)
            {
                _searchStatus.text = $"No element matches \"{Query}\".";
                return;
            }
            var names = new StringBuilder();
            for (int i = 0; i < _matches.Count && i < 6; i++) names.Append(i == 0 ? "" : ", ").Append(_matches[i].Name);
            if (_matches.Count > 6) names.Append($" and {_matches.Count - 6} more");
            _searchStatus.text = (_matches.Count == 1 ? "Found " : $"{_matches.Count} matches: ") + names;
            Inspect(_matches[0]);
        }

        public void ClearSearch()
        {
            Query = null;
            _matches.Clear();
            foreach (var mark in _matchMarks) mark.gameObject.SetActive(false);
            _searchButton.Text = "Search";
            _searchStatus.gameObject.SetActive(false);
            if (Keyboard.IsOpen) Keyboard.Cancel();
        }

        MeshRenderer Combined(string name, List<CombineInstance> parts, Material material)
        {
            var go = Shapes.Empty(name, _board);
            var mesh = new Mesh { name = name };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            mesh.UploadMeshData(true);
            _tileMeshes.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        void OnDestroy()
        {
            foreach (var mesh in _tileMeshes) Destroy(mesh);
            if (_floatingInk != null) Destroy(_floatingInk);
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
            _ctx.Guide?.NotifyElementInspected();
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
            RefreshTileNames();
            if (!Panel.IsOpen && _highlight.gameObject.activeSelf) _highlight.gameObject.SetActive(false);
        }

        bool TryCellAt(Vector3 worldPoint, out ReferenceElement e)
        {
            var local = _board.InverseTransformPoint(worldPoint);
            int column = Mathf.FloorToInt(local.x / Pitch + Columns / 2f) + 1;
            float fromTop = (Height - local.y) / Pitch;
            int row = fromTop < MainRows ? Mathf.FloorToInt(fromTop) + 1
                : Mathf.FloorToInt(fromTop - MainRows - FBlockGap / Pitch) + 9;
            if (!_cells.TryGetValue(row * 100 + column, out e)) return false;
            var offset = local - CellCenter(row, column);
            if (Mathf.Abs(offset.x) <= TileSide / 2f && Mathf.Abs(offset.y) <= TileSide / 2f) return true;
            e = null;
            return false; // A poke in the gutter doesn't select a neighbor.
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
        const float GrabDiameter = PeriodicTable.TileSide;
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
        int _grabSpaceRevision;
        int _grabCharge;
        string _dispensedId;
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
                  $"<size=70%>{LabInput.Pick("Pinch and pull to take one; tap for more.", "Grip and pull to take one; trigger for more.")} Source {card.SourceRef}</size>";
        }

        // CHEM11 local states: covalent valence units (a double bond uses two) and ionic links for charged states.
        public static string RuleLine(Element element, int charge)
        {
            var variants = LocalStates.Variants(element, charge);
            string label = LocalStates.Label(element, charge);
            if (variants.Count == 0) return $"{label} is not a supported state in this lab";
            var state = variants[0];
            var parts = new List<string>();
            if (state.ValenceUnits > 0)
                parts.Add($"{state.ValenceUnits} connection{(state.ValenceUnits == 1 ? "" : "s")}" +
                          (state.ValenceUnits > 1 ? "; a double or triple bond uses 2 or 3" : ""));
            // Expanded octets and the covalent states of electron-deficient metals, grouped by partner set.
            var expanded = new List<string>();
            for (int i = 1; i < variants.Count; i++)
            {
                var v = variants[i];
                string partners = v.Ligands == null ? "" : " with " + string.Join(", ", v.Ligands);
                expanded.Add(v.ValenceUnits + partners);
            }
            if (expanded.Count > 0) parts.Add((state.ValenceUnits > 0 ? "or " : "covalent: ") + string.Join("; ", expanded));
            if (state.IonicSlots > 0)
                parts.Add($"ionic links to {(charge > 0 ? "anions" : "cations")} (up to {state.IonicSlots})");
            int coordination = 0;
            foreach (var v in variants) coordination = Mathf.Max(coordination, v.CoordinationSlots);
            if (coordination > 0)
                parts.Add(state.Donors != null && charge == 0
                    ? $"takes up to {coordination} carbonyl ligands (CO)"
                    : $"accepts up to {coordination} lone pair{(coordination == 1 ? "" : "s")} as coordinate bonds");
            if (parts.Count == 0)
                return ElementData.FamilyOf(element) == ElementData.Family.NobleGas
                    ? $"In this lab: {label} is a noble gas and forms no bonds"
                    : LocalStates.Charges(element).Count > 1
                        ? $"In this lab: a lone {label} atom does not connect; take it as an ion"
                        : $"In this lab: {label} has no connecting state (the source lists no oxidation state)";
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
                _grabSpaceRevision = _ctx.Gate.SpaceRevision;
                _grabCharge = _table.DispenseCharge(_element);
                ShowAtom(true);
            });
            _dispenser.selectExited.AddListener(args => OnReleased(args.isCanceled));
            go.SetActive(true);
            _atomRenderer = go.GetComponent<Renderer>();
            _symbolText = VillageUI.Label("Symbol", go.transform, new Vector3(0, 0, -0.55f), _element.ToString(), 4f, 1f);
            _symbolText.color = LabTheme.SymbolColor(_element);
            _symbol = _symbolText.gameObject;
            ShowAtom(false);
            // Rays only: the board's own card already answers a nearby fingertip, and 118 proximity checks per frame
            // would cost frame time on the headset.
            Tooltip.Add(go, () => _dispenser.isSelected ? null : CardText(_ctx, _element, _table.DispenseCharge(_element)))
                .Dwell(PeriodicTable.HoverSeconds).HoverOnly();
        }

        // Idle, the grab target is an invisible sphere over the tile; held, it is the atom at its lab size.
        void ShowAtom(bool held)
        {
            float diameter = held ? Mathf.Min(LabMetrics.AtomRadius(_element) * 2f, MaxDispenserDiameter) : GrabDiameter;
            _dispenser.transform.localScale = Vector3.one * diameter;
            _atomRenderer.enabled = held;
            _symbolText.text = LocalStates.Label(_element, held ? _grabCharge : _table.DispenseCharge(_element));
            _symbol.SetActive(held);
        }

        void OnReleased(bool canceled)
        {
            var pos = _dispenser.transform.position;
            bool valid = !canceled && _ctx.Gate.SpaceRevision == _grabSpaceRevision && !_ctx.Tracking.LostSince(_grabTime);
            bool taken = valid
                         && Vector3.Distance(pos, _socket.position) > LabMetrics.DispenseDistance;
            if (taken)
            {
                var ws = _ctx.Editor.Current;
                var result = _ctx.Editor.Apply(new GraphCommand.AddAtom(_element, _grabCharge), ws.Revision);
                if (result.Ok)
                {
                    _dispensedId = result.CreatedIds[0];
                    _ctx.Workspace.SetPose(_dispensedId, pos);
                }
            }
            Debug.Log($"[DrMole] Tile {_element} released, atom added={taken}");
            if (valid && !taken && _ctx.Tracking.Now - _grabTime < InspectTapSeconds) _table.Inspect(_element);
            // Socket replenishes; a cancelled take returns the preview without duplicating atoms.
            _returnPending = true;
        }

        void Update()
        {
            if (_dispensedId != null)
                foreach (var model in _ctx.Workspace.Models)
                    if (model.Contains(_dispensedId))
                    {
                        var tip = model.GetComponent<Tooltip>();
                        if (tip == null) tip = Tooltip.Add(model.gameObject, () => null);
                        tip.Flash("Atom ready. Grab it to move or join.");
                        _dispensedId = null;
                        break;
                    }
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
