using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DrMole.Application;
using DrMole.Domain;
using TMPro;
using UnityEngine;

namespace DrMole.Presentation
{
    // F02: element panel beside the periodic table. Opened by tapping or trigger-pointing a tile; shows an
    // animated Bohr model and the element's sourced facts. Lives under the table so it moves and stows with it.
    public sealed class ElementPanel : MonoBehaviour
    {
        public const float Width = 0.17f;
        const float Margin = 0.01f;
        const float HeaderHeight = 0.05f;
        const float ModelHeight = 0.13f;
        const float CaptionHeight = 0.026f;
        const float TileSize = 0.042f;
        const float FactsFont = 0.07f;
        const float Depth = 0.004f;
        const float StateButtonHeight = 0.022f;
        // Whole-table metals can have up to six states (Hs: neutral and five cations); two rows of four.
        const int MaxStates = 8;
        const int StatesPerRow = 4;

        LabContext _ctx;
        PeriodicTable _table;
        TextMeshPro _statesTitle;
        readonly List<PokeButton> _states = new List<PokeButton>();
        readonly List<int> _stateCharges = new List<int>();
        Transform _back;
        TextMeshPro _number, _mass, _symbol, _tileName, _name, _category, _caption, _facts;
        PokeButton _close;
        BohrModel _model;

        public ReferenceElement Current { get; private set; }
        public BohrModel Model => _model;
        public PokeButton CloseButton => _close;
        public bool IsOpen => gameObject.activeSelf;
        public string Title => _name.text;
        // "Take as" buttons for a buildable element's supported local states (CHEM11); tests press them.
        public IReadOnlyList<PokeButton> StateButtons => _states;

        public static ElementPanel Create(LabContext ctx, PeriodicTable table, Transform parent, Vector3 localTop, Quaternion localRotation)
        {
            var go = Shapes.Empty("Element Panel", parent, localTop);
            go.transform.localRotation = localRotation;
            var panel = go.AddComponent<ElementPanel>();
            panel._ctx = ctx;
            panel._table = table;
            panel.Build();
            go.SetActive(false);
            return panel;
        }

        // The panel's local origin is its top center; content runs down -Y and faces -Z.
        void Build()
        {
            var theme = _ctx.Theme;
            float left = -Width / 2f + Margin;
            _back = VillageUI.Primitive(PrimitiveType.Cube, "Back", transform, Vector3.zero, Vector3.one, VillageUI.Paper(theme)).transform;

            var tileCenter = new Vector3(left + TileSize / 2f, -Margin - TileSize / 2f, -Depth);
            VillageUI.Primitive(PrimitiveType.Cube, "Symbol Tile", transform, tileCenter, new Vector3(TileSize, TileSize, 0.003f), VillageUI.Mint(theme));
            float textZ = tileCenter.z - 0.002f;
            _number = VillageUI.Label("Number", transform, new Vector3(tileCenter.x, tileCenter.y + 0.015f, textZ), "", 0.045f,
                TileSize - 0.004f, TextAlignmentOptions.TopLeft);
            _mass = VillageUI.Label("Mass", transform, new Vector3(tileCenter.x, tileCenter.y + 0.015f, textZ), "", 0.04f,
                TileSize - 0.004f, TextAlignmentOptions.TopRight);
            _symbol = VillageUI.Label("Symbol", transform, new Vector3(tileCenter.x, tileCenter.y + 0.001f, textZ), "", 0.16f, TileSize);
            _tileName = VillageUI.Label("Tile Name", transform, new Vector3(tileCenter.x, tileCenter.y - 0.015f, textZ), "", 0.035f, TileSize);
            foreach (var label in new[] { _number, _mass, _tileName })
                Shapes.Fit(label, new Vector2(label.rectTransform.sizeDelta.x, 0.012f));
            Shapes.Fit(_symbol, new Vector2(TileSize, 0.025f));

            float textLeft = left + TileSize + 0.01f;
            float textWidth = Width / 2f - Margin - 0.03f - textLeft;
            _name = VillageUI.Label("Name", transform, new Vector3(textLeft + textWidth / 2f, tileCenter.y + 0.007f, -Depth), "", 0.13f,
                textWidth, TextAlignmentOptions.Left);
            _category = VillageUI.Label("Category", transform, new Vector3(textLeft + textWidth / 2f, tileCenter.y - 0.01f, -Depth), "",
                0.07f, textWidth, TextAlignmentOptions.Left);
            _category.color = VillageUI.MutedInk;
            Shapes.Fit(_name, new Vector2(textWidth, 0.02f));
            Shapes.Fit(_category, new Vector2(textWidth, 0.012f));

            _close = VillageUI.Button("Close Element Panel", transform,
                new Vector3(Width / 2f - Margin - 0.011f, -Margin - 0.011f, -0.01f), new Vector2(0.022f, 0.022f), "X", theme);
            _close.Pressed += Close;

            _model = BohrModel.Create(theme, transform, new Vector3(0, -HeaderHeight - Margin - ModelHeight / 2f, -0.07f));
            _caption = VillageUI.Label("Caption", transform, new Vector3(0, -HeaderHeight - Margin - ModelHeight - .007f, -Depth), "", 0.055f,
                Width - 2 * Margin, TextAlignmentOptions.Left);
            _caption.color = VillageUI.MutedInk;
            Shapes.Fit(_caption, new Vector2(Width - 2 * Margin, CaptionHeight));
            _facts = VillageUI.Label("Facts", transform, Vector3.zero, "", FactsFont, Width - 2 * Margin, TextAlignmentOptions.TopLeft);

            _statesTitle = VillageUI.Label("Take As", transform, Vector3.zero, "Take as:", FactsFont, 0.04f, TextAlignmentOptions.Left);
            Shapes.Fit(_statesTitle, new Vector2(0.04f, StateButtonHeight));
            float buttonWidth = (Width - 2 * Margin - 0.04f) / StatesPerRow - 0.004f;
            for (int i = 0; i < MaxStates; i++)
            {
                int index = i;
                var button = VillageUI.Button("Element State " + i, transform, Vector3.zero,
                    new Vector2(buttonWidth, StateButtonHeight), "", theme);
                button.Pressed += () => ChooseState(index);
                _states.Add(button);
            }
        }

        // Takes this element's next atoms in the chosen state; joins never change it later.
        void ChooseState(int index)
        {
            if (Current == null || !Current.TryGetBuildable(out var element) || index >= _stateCharges.Count) return;
            _table.SetDispenseCharge(element, _stateCharges[index]);
            Open(Current);
        }

        void ShowStates(Element element)
        {
            int chosen = _table.DispenseCharge(element);
            for (int i = 0; i < _states.Count; i++)
            {
                bool shown = i < _stateCharges.Count;
                _states[i].gameObject.SetActive(shown);
                if (shown)
                    _states[i].Text = (_stateCharges[i] == chosen ? "\u2022 " : "") + LocalStates.Label(element, _stateCharges[i]);
            }
        }

        public void Open(ReferenceElement element)
        {
            Current = element;
            _number.text = element.AtomicNumber.ToString();
            _mass.text = element.AtomicMass.ToString("0.##", CultureInfo.InvariantCulture);
            _symbol.text = element.Symbol;
            _tileName.text = element.Name;
            _name.text = element.Name;
            _category.text = element.Category;
            _caption.text = "Neutral atom (simplified Bohr model)\nShells " + string.Join(", ", element.Facts.Shells);
            _stateCharges.Clear();
            bool isBuildable = element.TryGetBuildable(out var buildable);
            if (isBuildable)
            {
                _stateCharges.AddRange(LocalStates.Charges(buildable));
                if (_stateCharges.Count > MaxStates) _stateCharges.RemoveRange(MaxStates, _stateCharges.Count - MaxStates);
                ShowStates(buildable);
            }
            if (_stateCharges.Count <= 1) _stateCharges.Clear();
            _statesTitle.gameObject.SetActive(_stateCharges.Count > 0);
            for (int i = _stateCharges.Count; i < _states.Count; i++) _states[i].gameObject.SetActive(false);
            _facts.text = Facts(element, isBuildable ? _table.DispenseCharge(buildable) : 0);
            _model.Show(element);
            Layout();
            gameObject.SetActive(true);
        }

        public void Close()
        {
            Current = null;
            gameObject.SetActive(false);
        }

        // A language change re-measures the facts in the new language.
        void OnEnable() => LabText.Changed += Relayout;
        void OnDisable() => LabText.Changed -= Relayout;

        void Relayout()
        {
            if (Current != null) Layout();
        }

        // The facts block sets the panel's height; the back grows to fit it.
        void Layout()
        {
            float factsTop = -HeaderHeight - Margin - ModelHeight - CaptionHeight;
            float width = Width - 2 * Margin;
            var size = LabText.PreferredSize(_facts, _facts.text, width, 0f);
            _facts.rectTransform.sizeDelta = new Vector2(width, size.y);
            _facts.transform.localPosition = new Vector3(0, factsTop - size.y / 2f, -Depth);
            float height = -factsTop + size.y + Margin;
            if (_stateCharges.Count > 0)
            {
                // Rows of state buttons under the facts.
                float rowY = -height - StateButtonHeight / 2f;
                float left = -Width / 2f + Margin;
                _statesTitle.transform.localPosition = new Vector3(left + 0.02f, rowY, -Depth);
                float pitch = (Width - 2 * Margin - 0.04f) / StatesPerRow;
                const float rowPitch = StateButtonHeight + 0.004f;
                for (int i = 0; i < _stateCharges.Count; i++)
                    _states[i].transform.localPosition = new Vector3(left + 0.04f + pitch * (i % StatesPerRow + 0.5f),
                        rowY - rowPitch * (i / StatesPerRow), -0.01f);
                int rows = (_stateCharges.Count + StatesPerRow - 1) / StatesPerRow;
                height += StateButtonHeight + rowPitch * (rows - 1) + Margin;
            }
            _back.localPosition = new Vector3(0, -height / 2f, 0);
            _back.localScale = new Vector3(Width, height, Depth);
            VillageUI.Round(_back.gameObject, _back.localScale);
        }

        public static string Facts(ReferenceElement e, int charge)
        {
            var f = e.Facts;
            var sb = new StringBuilder();
            if (e.TryGetBuildable(out var selectedElement))
            {
                sb.Append($"<b>Take as {LocalStates.Label(selectedElement, charge)}:</b> {e.AtomicNumber - charge} electrons");
                sb.Append(charge == 0 ? " · neutral\n\n" : $" · charge {charge:+0;-0}\n\n");
            }
            string group = e.Group > 0 ? $"group {e.Group}" : e.Category.ToLowerInvariant() + " series";
            sb.Append($"{e.Name} is {State(e.StandardState)} in period {e.Period}, {group}.\n\n");
            sb.Append("<b>Neutral element reference</b>\n");
            sb.Append($"<b>Atomic mass:</b> {e.AtomicMass.ToString("0.###", CultureInfo.InvariantCulture)} u\n");
            sb.Append($"<b>Protons:</b> {e.AtomicNumber}   <b>Electrons:</b> {e.AtomicNumber}   <b>Neutrons:</b> ~{e.NeutronCount}\n");
            if (!string.IsNullOrEmpty(f.ElectronConfiguration))
                sb.Append($"<b>Electron configuration:</b> {Superscripts(f.ElectronConfiguration)}\n");
            if (f.Electronegativity >= 0)
                sb.Append($"<b>Electronegativity:</b> {f.Electronegativity.ToString("0.##", CultureInfo.InvariantCulture)} (Pauling)\n");
            sb.Append($"<b>Melting point:</b> {Temperature(f.MeltingPointK)}\n");
            sb.Append($"<b>Boiling point:</b> {Temperature(f.BoilingPointK)}\n");
            sb.Append($"<b>Density:</b> {Density(f.Density)}\n");
            if (!string.IsNullOrEmpty(f.OxidationStates)) sb.Append($"<b>Oxidation states:</b> {f.OxidationStates}\n");
            string year = f.YearDiscovered > 0 ? f.YearDiscovered.ToString() : f.YearDiscovered == 0 ? "known since antiquity" : "unknown";
            sb.Append($"<b>Discovered:</b> {year}\n\n");
            sb.Append(e.TryGetBuildable(out var element)
                ? AtomTile.RuleLine(element, charge) + LabInput.Pick(". Pinch a bright tile and pull to take one.", ". Point at a bright tile, hold grip and pull to take one.")
                : "Reference only: not buildable in this lab.");
            sb.Append($"\n<size=75%>Source {e.SourceRef} (PubChem). Neutrons estimated from the standard atomic mass.</size>");
            return sb.ToString();
        }

        // "Expected to be a Gas" comes from PubChem for unmeasured superheavy elements.
        static string State(string standardState)
        {
            if (string.IsNullOrEmpty(standardState)) return "an element";
            var s = standardState.ToLowerInvariant();
            return s.StartsWith("expected") ? s + " at room temperature" : $"a {s} at room temperature";
        }

        static string Temperature(double kelvin)
        {
            if (kelvin < 0) return "unknown";
            var c = (kelvin - 273.15).ToString("0.##", CultureInfo.InvariantCulture);
            return $"{c} °C ({kelvin.ToString("0.##", CultureInfo.InvariantCulture)} K)";
        }

        // PubChem lists densities in g/cm³; gases read better in g/L.
        static string Density(double gramsPerCm3)
        {
            if (gramsPerCm3 < 0) return "unknown";
            return gramsPerCm3 < 0.01
                ? $"{(gramsPerCm3 * 1000).ToString("0.####", CultureInfo.InvariantCulture)} g/L"
                : $"{gramsPerCm3.ToString("0.###", CultureInfo.InvariantCulture)} g/cm³";
        }

        // 4f14 -> 4f<sup>14</sup>; the "(predicted)" note is kept as plain text.
        static string Superscripts(string configuration)
        {
            var sb = new StringBuilder();
            bool inCount = false;
            for (int i = 0; i < configuration.Length; i++)
            {
                char ch = configuration[i];
                bool afterSubshell = i > 0 && "spdf".IndexOf(configuration[i - 1]) >= 0;
                if (char.IsDigit(ch) && (afterSubshell || inCount))
                {
                    if (!inCount) sb.Append("<sup>");
                    inCount = true;
                }
                else if (inCount)
                {
                    sb.Append("</sup>");
                    inCount = false;
                }
                sb.Append(ch);
            }
            if (inCount) sb.Append("</sup>");
            return sb.ToString();
        }
    }
}
