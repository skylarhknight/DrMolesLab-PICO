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
    // F02: the full periodic table is the atom source. Tiles carry the atomic number and symbol and are colored by
    // category like a classroom table. Every element is buildable: its tile is raised and grabbable (grab and pull to take
    // an atom). An entry outside Element would be drawn dimmed and reference-only. Hovering a tile for HoverSeconds shows its
    // card; tapping it (fingertip poke or ray trigger) opens the element panel beside the table.
    public sealed class PeriodicTable : MonoBehaviour
    {
        public const float Pitch = 0.025f;
        const float TileGap = 0.003f;
        const float FBlockGap = 0.008f;
        // Degrees the board leans back from vertical; the authored lectern art (tools/art/chemistry_tools.py) matches it.
        const float Tilt = 20f;
        const int Columns = 18;
        const int MainRows = 7;
        const float HighlightBorder = 0.0025f;
        // Cards wait for a short, continuous hover so sweeping across the table does not flash a card per tile.
        public const float HoverSeconds = Tooltip.HoverDwell;
        const float ReferenceDim = 0.45f;

        LabContext _ctx;
        Transform _board;
        readonly Dictionary<int, ReferenceElement> _cells = new Dictionary<int, ReferenceElement>();
        XRSimpleInteractable _select;
        Transform _highlight;
        readonly Dictionary<Element, int> _dispenseCharges = new Dictionary<Element, int>();
        // Tile materials by category with their full colors, so the key can dim the other families.
        readonly Dictionary<string, List<(Material material, Color color)>> _families = new Dictionary<string, List<(Material, Color)>>();

        // Families in the order of the color key (lighter metals to nonmetals, then the f-block rows).
        public static readonly string[] Families =
        {
            "Alkali metal", "Alkaline earth metal", "Transition metal", "Post-transition metal", "Metalloid",
            "Nonmetal", "Halogen", "Noble gas", "Lanthanide", "Actinide",
        };
        const float KeyDim = 0.3f;

        // The family the key highlights, or null for all.
        public string Filter { get; private set; }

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
            // The board leans back like a lectern; local +Y runs up the table, -Z faces the user.
            table._board = Shapes.Empty("Board", go.transform).transform;
            table._board.localRotation = Quaternion.Euler(Tilt, 0, 0);
            table.Build();
            // Authored frame surrounds the existing data-driven tiles, labels and atom dispensers.
            ChemistryToolAssets.Create("PeriodicTable", go.transform);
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
            var groups = new Dictionary<(string, bool), List<CombineInstance>>();
            var cube = CubeMesh();
            var rows = new Dictionary<int, StringBuilder>();
            var numbers = new Dictionary<int, StringBuilder>();
            var tile = new Vector3(Pitch - TileGap, Pitch - TileGap, 0.004f);

            foreach (var e in _ctx.Content.PeriodicTable)
            {
                _cells[e.Row * 100 + e.Column] = e;
                bool canBuild = e.TryGetBuildable(out var element);
                var center = CellCenter(e.Row, e.Column) + new Vector3(0, 0, canBuild ? -0.003f : 0f);
                var instance = new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(center, Quaternion.identity, tile) };
                if (!groups.TryGetValue((e.Category, canBuild), out var group)) groups[(e.Category, canBuild)] = group = new List<CombineInstance>();
                group.Add(instance);

                if (!rows.TryGetValue(e.Row, out var line)) rows[e.Row] = line = new StringBuilder();
                if (!numbers.TryGetValue(e.Row, out var numberLine)) numbers[e.Row] = numberLine = new StringBuilder();
                float left = (e.Column - 1) / (float)Columns * 100f;
                line.Append($"<pos={left + 0.9f:0.##}%>");
                line.Append(canBuild ? $"<b><color=#FFFFFF>{e.Symbol}</color></b>" : $"<color=#C4CAD1>{e.Symbol}</color>");
                numberLine.Append($"<pos={left + 0.7f:0.##}%>");
                numberLine.Append(canBuild ? $"<color=#FFFFFF>{e.AtomicNumber}</color>" : $"<color=#AEB5BD>{e.AtomicNumber}</color>");

                if (canBuild) AtomTile.Create(_ctx, this, _board, center + new Vector3(0, 0, -0.008f), element);
            }

            foreach (var pair in groups)
            {
                var (category, canBuild) = pair.Key;
                var color = CategoryColor(category);
                if (!canBuild) color = Color.Lerp(Color.black, color, ReferenceDim);
                string name = (canBuild ? "Buildable " : "Reference ") + category;
                var material = _ctx.Theme.Tint(canBuild ? _ctx.Theme.button : _ctx.Theme.enamel, "Table " + name, color);
                Combined(name + " Tiles", pair.Value, material);
                if (!_families.TryGetValue(category, out var list)) _families[category] = list = new List<(Material, Color)>();
                list.Add((material, color));
            }
            BuildAxes();
            BuildKey();
            BuildSearch();

            // One symbol label and one number label per row keep the table to a handful of text meshes.
            foreach (var pair in rows)
            {
                var y = CellCenter(pair.Key, 1).y;
                var label = VillageUI.Label("Row " + pair.Key, _board, new Vector3(0, y - 0.0025f, -0.0055f), pair.Value.ToString(), 0.085f,
                    Columns * Pitch, TextAlignmentOptions.MidlineLeft);
                label.rectTransform.sizeDelta = new Vector2(Columns * Pitch, Pitch);
                var number = VillageUI.Label("Numbers " + pair.Key, _board, new Vector3(0, y + 0.0072f, -0.0055f), numbers[pair.Key].ToString(), 0.042f,
                    Columns * Pitch, TextAlignmentOptions.MidlineLeft);
                number.rectTransform.sizeDelta = new Vector2(Columns * Pitch, Pitch / 2f);
            }

            var hover = Shapes.Primitive(PrimitiveType.Cube, "Hover", _board, new Vector3(0, Height / 2f, 0.001f),
                new Vector3(Columns * Pitch, Height, 0.006f), null, keepCollider: true);
            hover.GetComponent<Renderer>().enabled = false;
            CreateSelect(hover);
            Tooltip.AddAt(hover, Describe).Dwell(HoverSeconds);

            _highlight = Shapes.Primitive(PrimitiveType.Cube, "Selected Tile", _board, Vector3.zero,
                new Vector3(Pitch - TileGap + 2 * HighlightBorder, Pitch - TileGap + 2 * HighlightBorder, 0.003f), _ctx.Theme.hover).transform;
            _highlight.gameObject.SetActive(false);
        }

        // Group numbers over the columns and period numbers beside the rows, as on a printed table.
        void BuildAxes()
        {
            var groups = new StringBuilder();
            for (int column = 1; column <= Columns; column++)
                groups.Append($"<pos={(column - 1) / (float)Columns * 100f + 1.2f:0.##}%>{column}");
            var top = VillageUI.Label("Groups", _board, new Vector3(0, Height + 0.006f, -0.0055f), groups.ToString(), 0.045f,
                Columns * Pitch, TextAlignmentOptions.MidlineLeft);
            top.rectTransform.sizeDelta = new Vector2(Columns * Pitch, Pitch / 2f);
            top.color = VillageUI.MutedInk;
            for (int period = 1; period <= MainRows; period++)
            {
                var label = VillageUI.Label("Period " + period, _board, new Vector3(-Columns * Pitch / 2f - 0.008f, CellCenter(period, 1).y, -0.0055f),
                    period.ToString(), 0.06f, 0.012f);
                label.color = VillageUI.MutedInk;
            }
        }

        // Color key under the table; poking a family highlights it and dims the rest, poking it again shows all.
        void BuildKey()
        {
            const int perRow = 5;
            float width = Columns * Pitch / perRow;
            for (int i = 0; i < Families.Length; i++)
            {
                string family = Families[i];
                float x = -Columns * Pitch / 2f + width * (i % perRow + 0.5f);
                float y = -0.016f - 0.026f * (i / perRow);
                Shapes.Primitive(PrimitiveType.Cube, "Key Swatch " + family, _board, new Vector3(x - width / 2f + 0.009f, y, -0.003f),
                    new Vector3(0.012f, 0.012f, 0.004f), _ctx.Theme.Tint(_ctx.Theme.button, "Table Key " + family, CategoryColor(family)));
                var button = VillageUI.Button("Key " + family, _board, new Vector3(x + 0.007f, y, -0.008f),
                    new Vector2(width - 0.022f, 0.02f), family, _ctx.Theme);
                // Two lines need the font's ascender/descender room; 24 mm leaves 2 mm between key rows.
                var label = button.GetComponentInChildren<TextMeshPro>(true);
                label.rectTransform.sizeDelta = new Vector2(label.rectTransform.sizeDelta.x, 0.024f);
                label.enableAutoSizing = false;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.text = family switch
                {
                    "Alkaline earth metal" => "<size=75%>Alkaline earth\nmetal</size>",
                    "Transition metal" => "<size=75%>Transition\nmetal</size>",
                    "Post-transition metal" => "<size=75%>Post-transition\nmetal</size>",
                    _ => family,
                };
                button.Pressed += () => SetFilter(Filter == family ? null : family);
            }
        }

        // Under the color key: Search opens a poke keyboard above the table; the matching tiles get a ring and the best
        // match opens on the element panel. Pressing it again with a search shown clears it.
        void BuildSearch()
        {
            float y = -0.016f - 0.026f * 2;
            _searchButton = VillageUI.Button("Table Search", _board, new Vector3(-Columns * Pitch / 2f + 0.045f, y, -0.008f),
                new Vector2(0.08f, 0.02f), "Search", _ctx.Theme);
            _searchButton.Pressed += () =>
            {
                if (Query != null) ClearSearch();
                else OpenSearch();
            };
            _searchStatus = VillageUI.Label("Search Status", _board, new Vector3(0.05f, y, -0.0055f), "Find an element by name, symbol or number.",
                0.05f, Columns * Pitch - 0.11f, TextAlignmentOptions.MidlineLeft);
            _searchStatus.rectTransform.sizeDelta = new Vector2(Columns * Pitch - 0.11f, 0.02f);
            _searchStatus.color = VillageUI.MutedInk;
            Keyboard = PokeKeyboard.Create(_ctx, transform, new Vector3(0, 0.3f, 0.06f));
            var markMaterial = _ctx.Theme.Tint(_ctx.Theme.hover, "Table Search Match", new Color(1f, 0.86f, 0.25f));
            for (int i = 0; i < MaxMarks; i++)
            {
                var mark = Shapes.Primitive(PrimitiveType.Cube, "Match " + i, _board, Vector3.zero,
                    new Vector3(Pitch - TileGap + 3 * HighlightBorder, Pitch - TileGap + 3 * HighlightBorder, 0.002f), markMaterial).transform;
                mark.gameObject.SetActive(false);
                _matchMarks.Add(mark);
            }
        }

        public void OpenSearch() => Keyboard.Open("Search elements: name, symbol or atomic number", "", 16, Search);

        // Also used by tests.
        public void Search(string query)
        {
            _matches.Clear();
            _matches.AddRange(ElementSearch.Find(_cells.Values, query));
            Query = string.IsNullOrWhiteSpace(query) ? null : query.Trim();
            for (int i = 0; i < _matchMarks.Count; i++)
            {
                bool shown = i < _matches.Count;
                _matchMarks[i].gameObject.SetActive(shown);
                if (shown) _matchMarks[i].localPosition = CellCenter(_matches[i].Row, _matches[i].Column) + new Vector3(0, 0, 0.002f);
            }
            if (Query == null) { ClearSearch(); return; }
            _searchButton.Text = "Clear";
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
            _searchStatus.text = "Find an element by name, symbol or number.";
            if (Keyboard.IsOpen) Keyboard.Cancel();
        }

        public void SetFilter(string family)
        {
            Filter = family;
            foreach (var pair in _families)
                foreach (var (material, color) in pair.Value)
                {
                    var shown = family == null || pair.Key == family ? color : Color.Lerp(Color.black, color, KeyDim);
                    if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", shown);
                    if (material.HasProperty("_Color")) material.SetColor("_Color", shown);
                }
        }

        // Category colors in the usual classroom-table families; buildable tiles are also raised and bold (not color alone).
        public static Color CategoryColor(string category)
        {
            switch (category)
            {
                case "Alkali metal": return new Color(0.84f, 0.33f, 0.31f);
                case "Alkaline earth metal": return new Color(0.88f, 0.56f, 0.24f);
                case "Transition metal": return new Color(0.76f, 0.62f, 0.22f);
                case "Post-transition metal": return new Color(0.40f, 0.60f, 0.46f);
                case "Metalloid": return new Color(0.27f, 0.60f, 0.60f);
                case "Nonmetal": return new Color(0.29f, 0.52f, 0.84f);
                case "Halogen": return new Color(0.47f, 0.68f, 0.24f);
                case "Noble gas": return new Color(0.57f, 0.42f, 0.80f);
                case "Lanthanide": return new Color(0.80f, 0.40f, 0.62f);
                case "Actinide": return new Color(0.68f, 0.34f, 0.44f);
                default: return new Color(0.5f, 0.5f, 0.5f);
            }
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
                ShowAtom(true);
            });
            _dispenser.selectExited.AddListener(_ => OnReleased());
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
