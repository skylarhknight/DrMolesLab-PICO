using System;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;

namespace DrMole.Presentation
{
    // Floating explanation card shown while a ray hovers the target or a fingertip comes near it.
    // Replaces permanent labels: nothing is written on the bench until a hand asks.
    public sealed class Tooltip : MonoBehaviour
    {
        const float ProximityRadius = 0.06f;
        const float HideDelay = 0.4f;
        const float FlashSeconds = 2.5f;
        const float Width = 0.16f;
        const float Padding = 0.012f;
        const float FontSize = 0.075f;
        // Hover dwell shared by every hover-only card (tools, tiles, menu bubbles).
        public const float HoverDwell = 0.5f;

        static Transform _cardRoot;
        static LabTheme _theme;

        Func<string> _text;
        Func<Vector3, string> _textAt;
        Collider _collider;
        XRBaseInteractable _interactable;
        XRBaseInteractable _boundInteractable;
        Transform _card;
        Transform _back;
        TextMeshPro _label;
        Vector3 _point;
        float _lastSeen = -10f;
        float _flashUntil = -10f;
        string _flashText;
        bool _nearHand = true;
        float _dwell;
        float _sensedSince = -1f;
        string _dwellText;
        bool _hasFocus = true;
        bool _paused;
        float _layoutFontSize = -1f;
        string _layoutLanguage;

        public bool IsVisible => _card != null && _card.gameObject.activeInHierarchy;

        public static void Init(LabTheme theme) => _theme = theme;

        // Fixed text (or text read live each frame) anchored above the target.
        public static Tooltip Add(GameObject target, Func<string> text) => Attach(target).Configure(text, null);

        public static Tooltip Add(GameObject target, string text) => Add(target, () => text);

        // Text chosen by the pointed-at point, for targets made of many parts (periodic table).
        public static Tooltip AddAt(GameObject target, Func<Vector3, string> textAt) => Attach(target).Configure(null, textAt);

        static Tooltip Attach(GameObject target)
        {
            var tip = target.GetComponent<Tooltip>();
            return tip != null ? tip : target.AddComponent<Tooltip>();
        }

        Tooltip Configure(Func<string> text, Func<Vector3, string> textAt)
        {
            _text = text;
            _textAt = textAt;
            _collider = GetComponent<Collider>();
            if (_collider == null) _collider = GetComponentInChildren<Collider>();
            _interactable = GetComponent<XRBaseInteractable>();
            if (_interactable == null && _collider != null && _collider.gameObject == gameObject)
            {
                // Hover-only: a tooltip target must never take a grab away from the object it explains.
                bool wasActive = gameObject.activeSelf;
                gameObject.SetActive(false);
                var simple = gameObject.AddComponent<XRSimpleInteractable>();
                simple.colliders.Add(_collider);
                simple.selectFilters.Add(NeverSelect.Instance);
                _interactable = simple;
                gameObject.SetActive(wasActive);
            }
            BindHoverEvents();
            return this;
        }

        // Work surfaces (cradle, pad) explain themselves only to a pointing ray, not to every nearby hand.
        public Tooltip HoverOnly()
        {
            _nearHand = false;
            return this;
        }

        // The card appears only after the same target (for AddAt, the same pointed-at text) has been hovered this long.
        public Tooltip Dwell(float seconds)
        {
            _dwell = Mathf.Max(0f, seconds);
            ResetHover();
            if (_dwell > 0f && Time.unscaledTime >= _flashUntil) Hide();
            return this;
        }

        // Shows a message briefly even without hover, e.g. the result of an action.
        public void Flash(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            _flashText = text;
            _flashUntil = Time.unscaledTime + FlashSeconds;
            _point = Anchor();
        }

        void Update()
        {
            if (!_hasFocus || _paused) return;
            float now = Time.unscaledTime;
            if (Sensed(out var point))
            {
                if (_sensedSince < 0f) _sensedSince = now;
                _lastSeen = now;
                _point = point;
            }
            // Immediate tooltips retain their short exit grace. A dwell tooltip must
            // never finish its wait after the pointer has left, even inside that grace.
            else if (_dwell > 0f || now - _lastSeen >= HideDelay) ResetHover();
            bool flashing = now < _flashUntil;
            bool hovered = _sensedSince >= 0f;
            string text = flashing ? _flashText
                : !hovered ? null
                : _textAt != null ? _textAt(_point)
                : _text?.Invoke();
            if (!flashing && _dwell > 0f)
            {
                // Moving across cells or an empty gap is not one continuous hover
                // over the same explanation.
                if (string.IsNullOrEmpty(text)) ResetHover();
                else
                {
                    if (text != _dwellText) { _dwellText = text; _sensedSince = now; }
                    if (now - _sensedSince < _dwell) text = null;
                }
            }
            if (string.IsNullOrEmpty(text))
            {
                Hide();
                return;
            }
            Show(text, _textAt != null && !flashing ? _point : Anchor());
        }

        void OnEnable()
        {
            ResetHover();
            BindHoverEvents();
        }

        void OnDisable()
        {
            UnbindHoverEvents();
            ResetHover();
            Hide();
        }

        void OnApplicationFocus(bool focused)
        {
            _hasFocus = focused;
            ResetHover();
            Hide();
        }

        void OnApplicationPause(bool paused)
        {
            _paused = paused;
            ResetHover();
            Hide();
        }

        void BindHoverEvents()
        {
            if (!isActiveAndEnabled || _boundInteractable == _interactable) return;
            UnbindHoverEvents();
            _boundInteractable = _interactable;
            if (_boundInteractable != null) _boundInteractable.hoverExited.AddListener(OnHoverExited);
        }

        void UnbindHoverEvents()
        {
            if (_boundInteractable != null) _boundInteractable.hoverExited.RemoveListener(OnHoverExited);
            _boundInteractable = null;
        }

        void OnHoverExited(HoverExitEventArgs _)
        {
            // XRI removes the exiting interactor before this event. Keep a genuine
            // overlap from another hand, but catch even a leave/reenter in one frame.
            if (_dwell <= 0f || Sensed(out var point)) return;
            ResetHover();
            if (Time.unscaledTime >= _flashUntil) Hide();
        }

        void ResetHover()
        {
            _lastSeen = -10f;
            _sensedSince = -1f;
            _dwellText = null;
        }

        void Hide()
        {
            if (_card != null && _card.gameObject.activeSelf) _card.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (_card != null) Destroy(_card.gameObject);
        }

        bool Sensed(out Vector3 point)
        {
            point = default;
            if (_interactable != null && _interactable.isActiveAndEnabled)
            {
                var hovering = _interactable.interactorsHovering;
                for (int i = 0; i < hovering.Count; i++)
                    if (TryPointOf(hovering[i], out point)) return true;
            }
            if (!_nearHand || _collider == null || !_collider.enabled) return false;
            int count = HandPoses.Fingertips(out var tips);
            for (int i = 0; i < count; i++)
            {
                var closest = _collider.ClosestPoint(tips[i]);
                if ((closest - tips[i]).sqrMagnitude < ProximityRadius * ProximityRadius)
                {
                    point = closest;
                    return true;
                }
            }
            return false;
        }

        // Where a hovering interactor points: ray/curve hit, else the interactor itself (hand, fingertip).
        public static bool TryPointOf(IXRHoverInteractor interactor, out Vector3 point)
        {
            switch (interactor)
            {
                case NearFarInteractor nearFar when nearFar.TryGetCurveEndPoint(out point) != EndPointType.None:
                    return true;
                case XRRayInteractor ray when ray.TryGetCurrent3DRaycastHit(out var hit):
                    point = hit.point;
                    return true;
                default:
                    point = interactor.transform.position;
                    return true;
            }
        }

        Vector3 Anchor()
        {
            if (_collider != null)
            {
                var b = _collider.bounds;
                return new Vector3(b.center.x, b.max.y, b.center.z);
            }
            return transform.position;
        }

        void Show(string text, Vector3 anchor)
        {
            if (_card == null) BuildCard();
            if (_label.text != text || !Mathf.Approximately(_layoutFontSize, _label.fontSize) || _layoutLanguage != LabText.Current)
            {
                _label.text = text;
                _layoutFontSize = _label.fontSize;
                _layoutLanguage = LabText.Current;
                var size = LabText.PreferredSize(_label, text, Width, 0f);
                _label.rectTransform.sizeDelta = new Vector2(Width, size.y);
                _back.localScale = new Vector3(Mathf.Min(size.x, Width) + Padding * 2f, size.y + Padding * 2f, 0.002f);
                VillageUI.Round(_back.gameObject, _back.localScale);
            }
            var cam = Camera.main;
            float lift = _back.localScale.y * 0.5f + 0.02f;
            var pos = anchor + Vector3.up * lift;
            _card.position = pos;
            if (cam != null)
            {
                var toCard = pos - cam.transform.position;
                toCard.y = 0f;
                if (toCard.sqrMagnitude > 1e-6f) _card.rotation = Quaternion.LookRotation(toCard, Vector3.up);
                // Pull slightly toward the viewer so the card is not buried in the object it explains.
                _card.position = pos - _card.forward * 0.02f;
            }
            if (!_card.gameObject.activeSelf) _card.gameObject.SetActive(true);
        }

        void BuildCard()
        {
            if (_cardRoot == null) _cardRoot = new GameObject("[DrMole] Tooltips").transform;
            _card = Shapes.Empty("Tooltip " + name, _cardRoot).transform;
            _back = VillageUI.Primitive(PrimitiveType.Cube, "Back", _card, new Vector3(0, 0, 0.002f), Vector3.one * 0.01f,
                _theme != null ? VillageUI.Paper(_theme) : null).transform;
            _label = VillageUI.Label("Text", _card, Vector3.zero, "", FontSize, Width);
            _card.gameObject.SetActive(false);
        }

        sealed class NeverSelect : IXRSelectFilter
        {
            public static readonly NeverSelect Instance = new NeverSelect();
            public bool canProcess => true;
            public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) => false;
        }
    }
}
