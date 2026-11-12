using TMPro;
using UnityEngine;

namespace DrMole.Presentation
{
    // Keeps a label inside its box (Shapes.Fit): the largest size up to Max at which the text as shown (translated)
    // fits the box, never below Max * Shapes.FitMinimum. TextMeshPro's own auto-size snaps sizes to 0.05 points,
    // far coarser than the lab's sub-point sizes, so the size is searched here. It refits when the text, the
    // language or the text size setting changes, before the label renders.
    [DisallowMultipleComponent]
    public sealed class FitLabel : MonoBehaviour
    {
        const int Steps = 8;

        TextMeshPro _label;
        Vector2 _box;
        float _max;
        string _fittedText;
        string _fittedLanguage;
        float _fittedMax = -1f;

        public Vector2 Box => _box;
        public float Max => _max;

        public static FitLabel Attach(TextMeshPro label, Vector2 box, float max)
        {
            var fit = label.GetComponent<FitLabel>();
            if (fit == null) fit = label.gameObject.AddComponent<FitLabel>();
            fit._label = label;
            fit._box = box;
            label.rectTransform.sizeDelta = box;
            fit.SetMax(max);
            return fit;
        }

        public void SetMax(float max)
        {
            _max = max;
            Refit();
        }

        void OnEnable() => Refit();

        void LateUpdate()
        {
            if (_label == null) return;
            if (!ReferenceEquals(_label.text, _fittedText) || _fittedLanguage != LabText.Current || _fittedMax != _max) Refit();
        }

        public void Refit()
        {
            if (_label == null) return;
            if (!_label.isActiveAndEnabled || _label.font == null)
            {
                // TextMeshPro measures only once awake (labels are often built under inactive parents); fit on enable.
                _label.fontSize = _max;
                _fittedText = null;
                return;
            }
            _fittedText = _label.text;
            _fittedLanguage = LabText.Current;
            _fittedMax = _max;
            float size = _max;
            if (!string.IsNullOrEmpty(_fittedText) && !Fits(size))
            {
                float low = _max * Shapes.FitMinimum, high = _max;
                size = low;
                for (int i = 0; i < Steps; i++)
                {
                    float mid = (low + high) * 0.5f;
                    if (Fits(mid))
                    {
                        size = mid;
                        low = mid;
                    }
                    else high = mid;
                }
            }
            _label.fontSize = size;
            // Measuring parsed other text sizes; lay the label out again at the chosen one.
            _label.havePropertiesChanged = true;
        }

        bool Fits(float size)
        {
            _label.fontSize = size;
            var preferred = LabText.PreferredSize(_label, _fittedText, _box.x, 0f);
            return preferred.y <= _box.y + 1e-5f && preferred.x <= _box.x + 1e-5f;
        }
    }
}
