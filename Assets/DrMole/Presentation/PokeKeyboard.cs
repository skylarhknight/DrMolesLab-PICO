using System;
using TMPro;
using UnityEngine;

namespace DrMole.Presentation
{
    // F08 text entry for rename and search: poke keys (hands or controller rays press them like any PokeButton).
    // Letters type lowercase; Shift capitalizes the next letter and the first letter is capitalized automatically.
    public sealed class PokeKeyboard : MonoBehaviour
    {
        static readonly string[] Rows = { "1234567890", "qwertyuiop", "asdfghjkl", "zxcvbnm-" };
        static readonly Vector2 KeySize = new Vector2(0.026f, 0.026f);
        const float Pitch = 0.03f;

        TextMeshPro _field;
        TextMeshPro _prompt;
        string _text = "";
        int _maxLength = 40;
        bool _shift;
        Action<string> _done;
        Action _cancel;

        public string Text => _text;
        public bool IsOpen => gameObject.activeSelf;

        public static PokeKeyboard Create(LabContext ctx, Transform parent, Vector3 localPos)
        {
            var go = Shapes.Empty("Keyboard", parent, localPos);
            var keyboard = go.AddComponent<PokeKeyboard>();
            float width = Rows[0].Length * Pitch + 0.02f;
            VillageUI.Primitive(PrimitiveType.Cube, "Board", go.transform, new Vector3(0, -0.02f, 0.006f), new Vector3(width, 0.22f, 0.01f), VillageUI.Paper(ctx.Theme));
            keyboard._prompt = Shapes.Fit(VillageUI.Label("Prompt", go.transform, new Vector3(0, 0.075f, 0), "", 0.07f, width - 0.02f),
                new Vector2(width - 0.02f, 0.03f));
            keyboard._field = Shapes.Fit(VillageUI.Label("Field", go.transform, new Vector3(0, 0.05f, -0.002f), "", 0.09f, width - 0.02f),
                new Vector2(width - 0.02f, 0.02f));
            // Typed text is shown as typed ("Water" stays "Water"); only the counter is translated.
            LabText.Attach(keyboard._field, translate: false);
            for (int r = 0; r < Rows.Length; r++)
            {
                var row = Rows[r];
                float left = -(row.Length - 1) * Pitch / 2f;
                for (int i = 0; i < row.Length; i++)
                {
                    char c = row[i];
                    var key = VillageUI.Button("Key " + c, go.transform, new Vector3(left + i * Pitch, 0.018f - r * Pitch, -0.01f), KeySize, c.ToString(), ctx.Theme);
                    key.Pressed += () => keyboard.Type(c);
                }
            }
            float y = 0.018f - Rows.Length * Pitch;
            var shift = VillageUI.Button("Key Shift", go.transform, new Vector3(-0.12f, y, -0.01f), new Vector2(0.05f, 0.026f), "Shift", ctx.Theme);
            shift.Pressed += () => keyboard._shift = !keyboard._shift;
            var space = VillageUI.Button("Key Space", go.transform, new Vector3(-0.045f, y, -0.01f), new Vector2(0.09f, 0.026f), "space", ctx.Theme);
            space.Pressed += () => keyboard.Type(' ');
            var back = VillageUI.Button("Key Delete", go.transform, new Vector3(0.035f, y, -0.01f), new Vector2(0.06f, 0.026f), "Delete", ctx.Theme);
            back.Pressed += keyboard.Backspace;
            var done = VillageUI.Button("Key Done", go.transform, new Vector3(0.1f, y, -0.01f), new Vector2(0.06f, 0.026f), "Done", ctx.Theme);
            done.Pressed += keyboard.Submit;
            var cancel = VillageUI.Button("Key Cancel", go.transform, new Vector3(0, y - Pitch, -0.01f), new Vector2(0.09f, 0.026f), "Cancel", ctx.Theme);
            cancel.Pressed += keyboard.Cancel;
            go.SetActive(false);
            return keyboard;
        }

        public void Open(string prompt, string initial, int maxLength, Action<string> done, Action cancel = null)
        {
            _prompt.text = prompt;
            _text = initial ?? "";
            _maxLength = maxLength;
            _shift = false;
            _done = done;
            _cancel = cancel;
            gameObject.SetActive(true);
            Refresh();
        }

        public void Type(char c)
        {
            if (_text.Length >= _maxLength) return;
            bool upper = _shift || _text.Length == 0;
            _text += upper ? char.ToUpperInvariant(c) : c;
            _shift = false;
            Refresh();
        }

        public void Backspace()
        {
            if (_text.Length == 0) return;
            _text = _text.Substring(0, _text.Length - 1);
            Refresh();
        }

        public void Submit()
        {
            gameObject.SetActive(false);
            var done = _done;
            _done = null;
            _cancel = null;
            done?.Invoke(_text);
        }

        public void Cancel()
        {
            gameObject.SetActive(false);
            var cancel = _cancel;
            _done = null;
            _cancel = null;
            cancel?.Invoke();
        }

        // A caret marks the end of the text; the counter shows how many characters remain.
        void Refresh() => _field.text = $"{_text}_  <size=60%>{LabText.T($"{_maxLength - _text.Length} left")}</size>";
    }
}
