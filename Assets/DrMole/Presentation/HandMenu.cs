using System;
using System.Collections.Generic;
using UnityEngine;

namespace DrMole.Presentation
{
    // Palm-up menu: turn the menu hand's palm toward your face and the lab actions appear above it.
    // Controllers: the menu button toggles the same menu, and turning the controller's palm side toward
    // your face opens it like a hand. A small Menu button on the bench opens it for any input, including
    // runtimes without hand joints (PICO Emulator) or controllers.
    public sealed class HandMenu : MonoBehaviour
    {
        const float OpenDot = 0.6f;
        const float CloseDot = 0.35f;
        const float LogInterval = 3f;
        const float OpenDelay = 0.25f;
        const float CloseDelay = 0.3f;
        const float Lift = 0.09f;
        const float RowHeight = 0.04f;
        static readonly Vector2 ButtonSize = new Vector2(0.11f, 0.033f);

        LabContext _ctx;
        Transform _panel;
        readonly List<Entry> _entries = new List<Entry>();
        float _palmUpSince = -1f;
        float _palmDownSince = -1f;
        bool _palmOpen;
        // After an action the palm must turn away before it opens the menu again, so a menu that pops
        // back under a still-raised palm cannot catch the next press meant for the panel it opened.
        bool _palmRearm;
        bool _controllerOpen;
        bool _toggleOpen;
        Transform _toggle;
        bool _menuWasDown;
        float _nextLog;

        public bool LeftHanded { get; set; }
        public bool IsOpen => _panel.gameObject.activeSelf;

        sealed class Entry
        {
            public PokeButton Button;
            public Func<bool> Visible;
        }

        public static HandMenu Create(LabContext ctx)
        {
            var go = Shapes.Empty("Hand Menu", ctx.LabRoot);
            var menu = go.AddComponent<HandMenu>();
            menu._ctx = ctx;
            menu._panel = Shapes.Empty("Panel", go.transform).transform;
            menu._panel.gameObject.SetActive(false);
            return menu;
        }

        // Adds an action. `visible` hides entries that do not apply right now (e.g. Skip after the intro).
        public void Add(string label, Action action, Func<bool> visible = null)
        {
            var button = PokeButton.Create("Menu " + label, _panel, Vector3.zero, ButtonSize, label, _ctx.Theme);
            button.Pressed += () =>
            {
                Debug.Log("[DrMole] Hand menu: " + label);
                action();
                Close();
                _palmRearm = true;
            };
            _entries.Add(new Entry { Button = button, Visible = visible });
        }

        // Bench-anchored Menu button: toggles the menu above itself.
        public void AddToggle(Transform parent, Vector3 localPos)
        {
            var button = PokeButton.Create("Menu Toggle", parent, localPos, new Vector2(0.07f, 0.03f), "Menu", _ctx.Theme);
            button.Pressed += () =>
            {
                bool open = !_toggleOpen;
                Close();
                _toggleOpen = open;
                if (open) Debug.Log("[DrMole] Hand menu opened by bench button");
            };
            _toggle = button.transform;
        }

        public void Close()
        {
            _palmOpen = false;
            _controllerOpen = false;
            _toggleOpen = false;
            _palmUpSince = -1f;
            _panel.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            bool menuHandLeft = !LeftHanded;
            UpdateController(menuHandLeft);
            if (_controllerOpen && HandPoses.TryGetController(menuHandLeft, out var controller))
            {
                Place(controller.position + controller.rotation * new Vector3(0, 0.05f, 0.04f));
                return;
            }
            _controllerOpen = false;
            if (_toggleOpen && _toggle != null && _toggle.gameObject.activeInHierarchy)
            {
                Place(_toggle.position + Vector3.up * 0.05f);
                return;
            }
            _toggleOpen = false;
            UpdatePalm(menuHandLeft);
        }

        void UpdateController(bool left)
        {
            bool down = HandPoses.MenuButton(left);
            if (down && !_menuWasDown)
            {
                _controllerOpen = !_controllerOpen;
                if (_controllerOpen) Debug.Log("[DrMole] Hand menu opened by menu button");
            }
            _menuWasDown = down;
        }

        // Hand palm joint when hands are tracked, else the controller grip pose: OpenXR grip +X leaves the
        // left palm and enters the right palm.
        static bool TryGetPalm(bool left, out Vector3 palm, out Vector3 normal)
        {
            if (HandPoses.TryGetPalm(left, out palm, out normal)) return true;
            if (!HandPoses.TryGetController(left, out var controller)) return false;
            palm = controller.position;
            normal = controller.rotation * (left ? Vector3.right : Vector3.left);
            return true;
        }

        void UpdatePalm(bool left)
        {
            var cam = Camera.main;
            if (cam == null || !TryGetPalm(left, out var palm, out var normal))
            {
                if (Time.unscaledTime >= _nextLog)
                {
                    _nextLog = Time.unscaledTime + LogInterval;
                    Debug.Log($"[DrMole] Hand menu palm: not found ({HandPoses.Describe()})");
                }
                _palmRearm = false;
                Hide();
                return;
            }
            float dot = Vector3.Dot(normal, (cam.transform.position - palm).normalized);
            float now = Time.unscaledTime;
            if (now >= _nextLog)
            {
                _nextLog = now + LogInterval;
                Debug.Log($"[DrMole] Hand menu palm: {HandPoses.Describe()} {(left ? "left" : "right")} dot={dot:0.00} open={_palmOpen}");
            }
            if (!_palmOpen && _palmRearm)
            {
                if (dot < CloseDot) _palmRearm = false;
                _palmUpSince = -1f;
            }
            else if (!_palmOpen)
            {
                if (dot > OpenDot)
                {
                    if (_palmUpSince < 0f) _palmUpSince = now;
                    if (now - _palmUpSince >= OpenDelay)
                    {
                        _palmOpen = true;
                        Debug.Log("[DrMole] Hand menu opened by palm");
                    }
                }
                else _palmUpSince = -1f;
            }
            else
            {
                // Hysteresis: a pressing finger can tilt the palm; only a clear turn away closes the menu.
                if (dot < CloseDot)
                {
                    if (_palmDownSince < 0f) _palmDownSince = now;
                    if (now - _palmDownSince >= CloseDelay) { _palmOpen = false; _palmUpSince = -1f; }
                }
                else _palmDownSince = -1f;
            }
            if (_palmOpen) Place(palm + Vector3.up * Lift);
            else Hide();
        }

        void Hide()
        {
            if (_panel.gameObject.activeSelf) _panel.gameObject.SetActive(false);
        }

        void Place(Vector3 bottom)
        {
            int row = 0;
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                var entry = _entries[i];
                bool visible = entry.Visible == null || entry.Visible();
                if (entry.Button.gameObject.activeSelf != visible) entry.Button.gameObject.SetActive(visible);
                if (!visible) continue;
                entry.Button.transform.localPosition = new Vector3(0, row++ * RowHeight, 0);
            }
            _panel.position = bottom;
            var cam = Camera.main;
            if (cam != null)
            {
                var toPanel = bottom - cam.transform.position;
                toPanel.y = 0f;
                if (toPanel.sqrMagnitude > 1e-6f) _panel.rotation = Quaternion.LookRotation(toPanel, Vector3.up);
            }
            if (!_panel.gameObject.activeSelf) _panel.gameObject.SetActive(true);
        }
    }
}
