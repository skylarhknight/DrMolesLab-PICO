using System;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace DrMole.Presentation
{
    // Poke-to-press button. The pressable face points along local -Z (toward the user); pokes travel +Z.
    public sealed class PokeButton : MonoBehaviour
    {
        const float Cooldown = 0.35f;

        public event Action Pressed;

        TextMeshPro _label;
        Renderer _renderer;
        Material _normal;
        Material _hover;
        float _lastPress = -10f;
        XRSimpleInteractable _interactable;

        public static PokeButton Create(string name, Transform parent, Vector3 localPos, Vector2 size, string text,
            LabTheme theme, bool villageStyle = false)
        {
            var root = Shapes.Empty(name, parent, localPos);
            root.SetActive(false);
            var cap = Shapes.Primitive(PrimitiveType.Cube, "Cap", root.transform, Vector3.zero,
                new Vector3(size.x, size.y, 0.02f), theme.button, keepCollider: true);

            if (villageStyle)
            {
                VillageUI.Round(cap, cap.transform.localScale);
                cap.GetComponent<Renderer>().sharedMaterial = VillageUI.Leaf(theme);
                VillageUI.Primitive(PrimitiveType.Cube, "Ceramic rim", root.transform, new Vector3(0, -.001f, .003f),
                    new Vector3(size.x + .003f, size.y + .003f, .018f), VillageUI.Wood(theme));
            }
            var button = root.AddComponent<PokeButton>();
            button._renderer = cap.GetComponent<Renderer>();
            button._normal = villageStyle ? VillageUI.Leaf(theme) : theme.button;
            button._hover = villageStyle ? VillageUI.Mint(theme) : theme.hover;
            button._label = Shapes.Label("Label", root.transform, new Vector3(0, 0, -0.0115f), text, 0.12f, size.x * 0.95f);
            // Any language and text size stays on the button face. The line box is taller than the letters (more
            // so for Chinese), so it may use the face's full height.
            Shapes.Fit(button._label, new Vector2(size.x * 0.9f, size.y));
            button._villageStyle = villageStyle;

            var interactable = root.AddComponent<XRSimpleInteractable>();
            interactable.colliders.Add(cap.GetComponent<Collider>());
            button._interactable = interactable;

            var filter = root.AddComponent<XRPokeFilter>();
            filter.pokeCollider = cap.GetComponent<Collider>();
            filter.pokeInteractable = interactable;

            root.SetActive(true);
            return button;
        }

        // Inventory artwork supplies the visible face; keep the same poke plane, ray/trigger
        // handling and press cooldown as the rest of the application.
        public static PokeButton CreateIcon(string name, Transform parent, Vector3 localPos, Vector2 size, LabTheme theme)
        {
            var button = Create(name, parent, localPos, size, "", theme);
            button._renderer.enabled = false;
            button._renderer.transform.localScale = new Vector3(size.x, size.y, .006f);
            button._label.gameObject.SetActive(false);
            return button;
        }

        // A thin reading surface with the same poke collider and controller behavior as a standard button.
        // Rotate only the lettering on tall family keys, keeping the poke direction along local +Z.
        public static PokeButton CreatePlate(string name, Transform parent, Vector3 localPos, Vector2 size, string text,
            LabTheme theme, Material face, Material hover, Color ink, bool verticalLabel = false, float cornerFraction = VillageUI.DefaultCornerFraction)
        {
            var button = Create(name, parent, localPos, size, text, theme);
            var cap = button._renderer.gameObject;
            cap.transform.localScale = new Vector3(size.x, size.y, .005f);
            VillageUI.Round(cap, cap.transform.localScale, cornerFraction);
            button._renderer.sharedMaterial = button._normal = face;
            button._hover = hover;

            var label = button._label;
            label.transform.localPosition = new Vector3(0f, 0f, -.0032f);
            label.color = ink;
            label.transform.localRotation = Quaternion.Euler(0f, 0f, verticalLabel ? -90f : 0f);
            var box = verticalLabel ? new Vector2(size.y, size.x) : size;
            Shapes.Fit(label, new Vector2(box.x * .93f, box.y * .94f));
            return button;
        }

        void OnEnable()
        {
            if (_interactable == null) _interactable = GetComponent<XRSimpleInteractable>();
            _interactable.selectEntered.AddListener(OnSelect);
            _interactable.hoverEntered.AddListener(OnHoverEnter);
            _interactable.hoverExited.AddListener(OnHoverExit);
        }

        void OnDisable()
        {
            _interactable.selectEntered.RemoveListener(OnSelect);
            _interactable.hoverEntered.RemoveListener(OnHoverEnter);
            _interactable.hoverExited.RemoveListener(OnHoverExit);
        }

        public string Text
        {
            get => _label.text;
            set => _label.text = value;
        }

        bool _villageStyle;
        void OnHoverEnter(HoverEnterEventArgs _)
        {
            if (_renderer != null && _hover != null) _renderer.sharedMaterial = _hover;
            if (_villageStyle) _label.color = VillageUI.Ink;
            LabAudio.Play(SoundCue.Hover, transform.position);
        }
        void OnHoverExit(HoverExitEventArgs _)
        {
            if (_renderer != null) _renderer.sharedMaterial = _normal;
            if (_villageStyle) _label.color = Color.white;
        }

        void OnSelect(SelectEnterEventArgs _) => Press();

        // The starter rig maps controller Select to grip; trigger is UI Press. Let a pointing ray press on trigger too.
        void Update()
        {
            var hovering = _interactable.interactorsHovering;
            for (var i = 0; i < hovering.Count; i++)
            {
                if (TriggerPressed(hovering[i]))
                {
                    Press();
                    return;
                }
            }
        }

        // Trigger (UI Press) on a pointing ray this frame; shared with other trigger-pressable targets.
        public static bool TriggerPressed(IXRHoverInteractor interactor)
        {
            var press = interactor switch
            {
                NearFarInteractor nearFar => nearFar.uiPressInput,
                XRRayInteractor ray => ray.uiPressInput,
                _ => null,
            };
            return press != null && press.ReadWasPerformedThisFrame();
        }

        // Also used by editor smoke tests.
        public void Press()
        {
            if (Time.unscaledTime - _lastPress < Cooldown) return;
            _lastPress = Time.unscaledTime;
            Debug.Log("[DrMole] Pressed " + name);
            LabAudio.Play(SoundCue.Press, transform.position);
            Pressed?.Invoke();
        }
    }
}
