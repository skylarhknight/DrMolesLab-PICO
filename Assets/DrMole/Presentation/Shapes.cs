using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace DrMole.Presentation
{
    // Factory helpers for procedurally built lab geometry.
    public static class Shapes
    {
        // F15 large text: labels keep their authored size and are rescaled when the setting changes. Captions (Dr. Mole's
        // guide text) also follow the separate caption size.
        static float _textScale = 1f;
        static float _captionScale = 1f;
        static readonly List<(TextMeshPro text, float size, bool caption)> _labels = new List<(TextMeshPro, float, bool)>();

        public static float TextScale
        {
            get => _textScale;
            set
            {
                if (Mathf.Approximately(_textScale, value)) return;
                _textScale = value;
                Rescale();
            }
        }

        public static float CaptionScale
        {
            get => _captionScale;
            set
            {
                if (Mathf.Approximately(_captionScale, value)) return;
                _captionScale = value;
                Rescale();
            }
        }

        static float Scale(bool caption) => _textScale * (caption ? _captionScale : 1f);

        static void Rescale()
        {
            _labels.RemoveAll(l => l.text == null);
            foreach (var (text, size, caption) in _labels) text.fontSize = size * Scale(caption);
        }

        // A label that also follows the caption size setting.
        public static TextMeshPro Caption(string name, Transform parent, Vector3 localPos, string text, float fontSize, float width)
        {
            var tmp = Label(name, parent, localPos, text, fontSize, width);
            for (int i = _labels.Count - 1; i >= 0; i--)
                if (_labels[i].text == tmp)
                {
                    _labels[i] = (tmp, fontSize, true);
                    break;
                }
            tmp.fontSize = fontSize * Scale(true);
            return tmp;
        }

        public static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPos,
            Vector3 localScale, Material material, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (material != null) go.GetComponent<Renderer>().sharedMaterial = material;
            // Immediate so interactables created this frame never register a dying collider.
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        public static GameObject Empty(string name, Transform parent, Vector3 localPos = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go;
        }

        public static TextMeshPro Label(string name, Transform parent, Vector3 localPos, string text,
            float fontSize = 0.25f, float width = 0.3f, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var go = Empty(name, parent, localPos);
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = fontSize * _textScale;
            if (_labels.Count > 512) _labels.RemoveAll(l => l.text == null);
            _labels.Add((tmp, fontSize, false));
            tmp.alignment = align;
            tmp.color = Color.white;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.rectTransform.sizeDelta = new Vector2(width, 0.2f);
            // No outline: it needs the font material, which does not exist until Awake on inactive parents.
            return tmp;
        }

        // Positions and scales a unit cylinder so it spans a to b (world space).
        public static void Span(Transform cylinder, Vector3 a, Vector3 b, float radius)
        {
            var mid = (a + b) * 0.5f;
            var dir = b - a;
            float length = dir.magnitude;
            cylinder.position = mid;
            cylinder.rotation = length > 1e-5f ? Quaternion.FromToRotation(Vector3.up, dir / length) : Quaternion.identity;
            var parentScale = cylinder.parent != null ? cylinder.parent.lossyScale : Vector3.one;
            cylinder.localScale = new Vector3(radius * 2f / parentScale.x, length * 0.5f / parentScale.y, radius * 2f / parentScale.z);
        }

        public static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform) SetLayerRecursive(child.gameObject, layer);
        }
    }
}
