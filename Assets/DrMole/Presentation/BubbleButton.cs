using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace DrMole.Presentation
{
    // One physical bubble target, shared by hand-menu actions and the page controls. The action is
    // delivered after its pop finishes; disabling the target cancels that pending action.
    public sealed class BubbleButton : MonoBehaviour
    {
        const float Cooldown = 0.35f;
        // Accidental-press guard: a poke, pinch or trigger counts only after the bubble has been on screen for
        // ShowGrace and the hand has stayed on it for ArmSeconds. A select that arrives early is held and fires
        // once both have passed, provided the hand is still selecting.
        public const float ShowGrace = 0.3f;
        public const float ArmSeconds = 0.15f;
        float _shownAt;
        float _hoverSince = -1f;
        bool _selectPending;
        readonly HashSet<IXRHoverInteractor> _hoverers = new HashSet<IXRHoverInteractor>();
        XRSimpleInteractable _interactable;
        SphereCollider _collider;
        Tooltip _tooltip;
        BubbleVisual _visual;
        bool _inputEnabled = true;
        bool _pressing;
        float _lastPress = -10f;

        public event Action PressStarted;
        public event Action Pressed;
        public string Text { get; set; }
        public BubbleVisual Visual => _visual;
        public bool IsPressing => _pressing;

        public static BubbleButton Create(string name, Transform parent, Vector3 localPos, string text,
            string icon, float diameter = 0.065f)
        {
            var root = Shapes.Empty(name, parent, localPos);
            root.SetActive(false);
            var button = root.AddComponent<BubbleButton>();
            button.Text = text;
            button._visual = BubbleAssets.Create(icon, root.transform);
            button._visual.transform.localScale = Vector3.one * diameter;
            button._collider = root.AddComponent<SphereCollider>();
            button._collider.radius = diameter * 0.5f;
            button._interactable = root.AddComponent<XRSimpleInteractable>();
            button._interactable.colliders.Add(button._collider);
            var filter = root.AddComponent<XRPokeFilter>();
            filter.pokeCollider = button._collider;
            filter.pokeInteractable = button._interactable;
            // The target is spherical, but its pressing face is the front, toward local -Z.
            // Select after about 1 cm of penetration instead of requiring a poke to its centre.
            filter.pokeConfiguration.Value.interactionDepthOffset = Mathf.Max(0f, diameter * 0.5f - 0.01f);
            button._tooltip = Tooltip.Add(root, () => button._inputEnabled && !button._pressing &&
                button._hoverers.Count > 0 && button._visual.HoverSeconds > Tooltip.HoverDwell ? button.Text : null).HoverOnly();
            root.SetActive(true);
            return button;
        }

        void OnEnable()
        {
            if (_interactable == null) return;
            _interactable.selectEntered.AddListener(OnSelect);
            _interactable.hoverEntered.AddListener(OnHoverEnter);
            _interactable.hoverExited.AddListener(OnHoverExit);
            _shownAt = Time.unscaledTime;
            ResetForReuse();
        }

        void OnDisable()
        {
            if (_interactable == null) return;
            _interactable.selectEntered.RemoveListener(OnSelect);
            _interactable.hoverEntered.RemoveListener(OnHoverEnter);
            _interactable.hoverExited.RemoveListener(OnHoverExit);
            _pressing = false;
            ClearHover();
        }

        void OnSelect(SelectEnterEventArgs _)
        {
            if (Armed) Press();
            else _selectPending = true;
        }

        bool Armed => Time.unscaledTime - _shownAt >= ShowGrace
                      && (_hoverSince < 0f || Time.unscaledTime - _hoverSince >= ArmSeconds);

        void OnHoverEnter(HoverEnterEventArgs args)
        {
            if (!_inputEnabled || _pressing) return;
            if (_hoverers.Add(args.interactorObject) && _hoverers.Count == 1)
            {
                _visual.SetHovered(true);
                _hoverSince = Time.unscaledTime;
            }
        }
        void OnHoverExit(HoverExitEventArgs args)
        {
            _hoverers.Remove(args.interactorObject);
            if (_hoverers.Count == 0)
            {
                _visual.SetHovered(false);
                _hoverSince = -1f;
            }
        }

        void ClearHover()
        {
            _hoverSince = -1f;
            _selectPending = false;
            _hoverers.Clear();
            if (_visual != null) _visual.SetHovered(false);
        }

        void Update()
        {
            if (_pressing)
            {
                if (!_visual.IsPopped) return;
                _pressing = false;
                Pressed?.Invoke();
                return;
            }
            if (!_inputEnabled) return;
            if (_selectPending)
            {
                if (!_interactable.isSelected) _selectPending = false;
                else if (Armed) { _selectPending = false; Press(); return; }
            }
            if (!Armed) return;
            var hovering = _interactable.interactorsHovering;
            for (var i = 0; i < hovering.Count; i++)
            {
                if (!PokeButton.TriggerPressed(hovering[i])) continue;
                Press();
                return;
            }
        }

        public void Press()
        {
            if (!isActiveAndEnabled || !_inputEnabled || _pressing || _visual.IsPopped ||
                Time.unscaledTime - _lastPress < Cooldown) return;
            _lastPress = Time.unscaledTime;
            _pressing = true;
            SetInputEnabled(false);
            _visual.Pop();
            PressStarted?.Invoke();
        }

        // Menu-wide input locking must let the selected bubble finish its visual pop.
        public void SetInputEnabled(bool enabled)
        {
            _inputEnabled = enabled;
            if (!enabled) ClearHover();
            if (_tooltip != null) _tooltip.enabled = enabled;
            if (_collider != null) _collider.enabled = enabled;
            if (_interactable != null) _interactable.enabled = enabled;
        }

        public void ResetForReuse()
        {
            _pressing = false;
            ClearHover();
            _visual.PreviewIdle();
            SetInputEnabled(true);
        }
    }
}
