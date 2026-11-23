using System.Collections.Generic;
using DrMole.Application;
using TMPro;
using UnityEngine;

namespace DrMole.Presentation
{
    public sealed partial class PeriodicTable
    {
        public static readonly string[] Families =
        {
            "Alkali metal", "Alkaline earth metal", "Lanthanide", "Actinide", "Transition metal",
            "Post-transition metal", "Metalloid", "Nonmetal", "Halogen", "Noble gas",
        };

        static readonly Color LegendInk = new Color32(25, 45, 61, 255);
        static readonly Color InactiveTile = new Color32(138, 152, 158, 255);
        static readonly VerticalCaption VerticalText = new();
        readonly List<(string category, Renderer tiles, Material bright, Material muted)> _familyTiles = new();
        readonly Dictionary<string, GameObject> _selectedKeys = new();

        // Null shows the whole table. An individual category or group emphasizes its matching elements.
        public string Filter { get; private set; }

        void RegisterFamily(string category, Renderer tiles, Color color)
        {
            var bright = tiles.sharedMaterial;
            var muted = _ctx.Theme.Tint(bright, bright.name + " Muted", Color.Lerp(InactiveTile, color, .06f));
            _familyTiles.Add((category, tiles, bright, muted));
        }

        public void SetFilter(string family)
        {
            Filter = family;
            foreach (var (category, tiles, bright, muted) in _familyTiles)
                tiles.sharedMaterial = ElementFamilies.Matches(family, category) ? bright : muted;
            foreach (var key in _selectedKeys)
                key.Value.SetActive(key.Key == family);
        }

        // Units below are pitches measured right and down from the top left of the empty 10 × 3 cell region.
        // Reading order follows the reference, with the catalog's separate halogen family beside the other nonmetals.
        void BuildKey()
        {
            // Leave a wider gutter around the filter cluster than between ordinary element tiles.
            const float outerGutter = .007f;
            const float columnWidth = Pitch - 2 * outerGutter / 10f;
            const float cornerFraction = .05f;
            var topLeft = CellCenter(1, 3) + new Vector3(-Pitch * .5f + outerGutter, Pitch * .5f, -.006f);
            var legend = Shapes.Empty("Family Legend", _board, topLeft).transform;
            const float header = .66f, bottom = 3f - outerGutter / Pitch, gap = .13f, seriesWidth = 1.65f;
            float x = 0f;

            Bar("Alkali metal", "Alkali metals", .85f);
            Bar("Alkaline earth metal", "Alkaline earth metals", 1.15f);
            float mid = (header + bottom) * .5f;
            Key("Lanthanide", "Lanthanoids", x, x + seriesWidth, header, mid);
            Key("Actinide", "Actinoids", x, x + seriesWidth, mid, bottom);
            x += seriesWidth;
            Bar("Transition metal", "Transition metals", 1.15f);
            Bar("Post-transition metal", "Post-transition metals", 1.20f);
            Key(ElementFamilies.Metals, "Metals", 0f, x, 0f, header, group: true);
            Bar("Metalloid", "Metalloids", .9f, top: 0f);
            float nonmetalStart = x;
            Bar("Nonmetal", "Other nonmetals", 1.10f);
            Bar("Halogen", "Halogens", .9f);
            Bar("Noble gas", "Noble gases", 1.10f);
            Key(ElementFamilies.Nonmetals, "Nonmetals", nonmetalStart, x, 0f, header, group: true);

            void Bar(string family, string caption, float width, float top = header)
            {
                Key(family, caption, x, x + width, top, bottom, vertical: true);
                x += width;
            }

            void Key(string filter, string caption, float left, float right, float top, float end,
                bool vertical = false, bool group = false)
            {
                var size = new Vector2((right - left) * columnWidth - gap * Pitch, (end - top - gap) * Pitch);
                var position = new Vector3((left + right) * .5f * columnWidth, -(top + end) * .5f * Pitch, 0f);
                Color faceColor = group ? (Color)new Color32(226, 236, 234, 255) : CategoryColor(filter);
                var face = _ctx.Theme.Tint(_ctx.Theme.button, "Table Key " + filter, faceColor);
                var hover = _ctx.Theme.Tint(_ctx.Theme.hover, "Table Key Hover", new Color32(249, 252, 249, 255));
                var button = PokeButton.CreatePlate((group ? "Group " : "Key ") + filter, legend, position, size,
                    caption, _ctx.Theme, face, hover, LegendInk, vertical, cornerFraction);
                var label = button.GetComponentInChildren<TextMeshPro>(true);
                if (group) label.fontStyle = FontStyles.Bold;
                if (vertical) label.textPreprocessor = VerticalText;
                if (!caption.Contains(" ")) label.textWrappingMode = TextWrappingModes.NoWrap;
                label.GetComponent<FitLabel>().Refit();
                button.Pressed += () => SetFilter(Filter == filter ? null : filter);

                // A selected key gains a physical outline. Its collider stays the size of the cap.
                var ink = _ctx.Theme.Tint(_ctx.Theme.button, "Table Key Ink", LegendInk);
                var outline = Shapes.Primitive(PrimitiveType.Cube, "Selected", button.transform,
                    new Vector3(0f, 0f, .002f), new Vector3(size.x + .0032f, size.y + .0032f, .002f), ink);
                VillageUI.Round(outline, outline.transform.localScale, cornerFraction);
                outline.SetActive(false);
                _selectedKeys.Add(filter, outline);
            }
        }

        // These labels run clockwise down the swatch. Turn each Chinese glyph back upright while keeping
        // its normal advance along that line. TMP and FitLabel use the same preprocessed text on a live switch.
        sealed class VerticalCaption : ITextPreprocessor
        {
            public string PreprocessText(string text)
            {
                var caption = LabText.T(text);
                return LabText.Current == LabText.ChineseSimplified ? "<rotate=90>" + caption + "</rotate>" : caption;
            }
        }

        // Both the key and the tiles use this palette, including the detached f-block rows.
        public static Color CategoryColor(string category) => category switch
        {
            "Alkali metal" => new Color32(240, 197, 91, 255),
            "Alkaline earth metal" => new Color32(231, 227, 119, 255),
            "Lanthanide" => new Color32(231, 200, 145, 255),
            "Actinide" => new Color32(237, 183, 197, 255),
            "Transition metal" => new Color32(241, 174, 151, 255),
            "Post-transition metal" => new Color32(153, 205, 226, 255),
            "Metalloid" => new Color32(142, 211, 192, 255),
            "Nonmetal" => new Color32(166, 219, 154, 255),
            "Halogen" => new Color32(125, 210, 144, 255),
            "Noble gas" => new Color32(213, 178, 223, 255),
            _ => Color.gray,
        };
    }
}
