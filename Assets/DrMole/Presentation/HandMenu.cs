using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace DrMole.Presentation
{
    // Hand menu, in two deliberate steps (the look-then-pinch pattern of visionOS and MRTK's gaze-activated hand
    // menus): turn the back of the menu hand toward your face like checking a watch AND look at it, and a small
    // Menu bubble appears above it; pinch or poke that bubble to open the ring of lab actions. Glancing past a
    // turned hand, or turning it while looking elsewhere, never opens anything. Gaze is eye gaze when the headset
    // reports it, otherwise head direction. The back of the hand keeps clear of the headset's own palm-facing system
    // gesture (PICO and Quest show their system menu button over a palm turned toward you). The gesture is
    // ignored while that hand is holding something and briefly after it lets go.
    // Controllers: the menu button toggles the same menu, and turning the controller's palm side toward
    // your face opens it. A small Menu button on the bench opens it for any input, including runtimes
    // without hand joints (PICO Emulator) or controllers.
    public sealed class HandMenu : MonoBehaviour
    {
        const float OpenDot = 0.6f;
        const float CloseDot = 0.35f;
        // A tracked hand opens the menu only while it is raised in view, not resting on a table.
        const float GlanceAngle = 35f;
        const float GlanceReach = 0.6f;
        // After the menu hand lets go of a tool or molecule, the gesture waits this long.
        const float HoldGrace = 0.6f;
        const float LogInterval = 3f;
        const float OpenDelay = 0.25f;
        // Gaze must fall within this angle of the hand (eye gaze is more precise than the head ray).
        const float EyeGazeAngle = 12f;
        const float HeadGazeAngle = 22f;
        const float SummonLift = 0.06f;
        const float SummonHide = 0.35f;
        const float CloseDelay = 0.3f;
        const float Lift = 0.09f;
        const float ToggleClearance = 0.12f;
        const int ActionsPerPage = 8;
        const float RingRadius = 0.115f;

        LabContext _ctx;
        Transform _panel;
        readonly List<Entry> _entries = new List<Entry>();
        readonly List<Entry> _visible = new List<Entry>();
        BubbleButton _previous;
        BubbleButton _next;
        BubbleButton _pending;
        BubbleButton _summon;
        float _summonLostSince = -1f;
        TextMeshPro _pageLabel;
        int _pageIndex;
        int _pageCount = 1;
        int _labelPage = -1;
        int _labelPageCount = -1;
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
        bool _focused = true;
        bool _paused;
        float _busyUntil = -1f;
        float _nextLog;

        public bool LeftHanded { get; set; }
        public bool IsOpen => _panel.gameObject.activeSelf;
        public bool SummonShown => _summon != null && _summon.gameObject.activeSelf;
        public BubbleButton Summon => _summon;
        public int PageIndex => _pageIndex;
        public int PageCount => _pageCount;

        sealed class Entry
        {
            public BubbleButton Button;
            public Func<bool> Visible;
            public bool ClosesMenu;
        }

        public static HandMenu Create(LabContext ctx)
        {
            var go = Shapes.Empty("Hand Menu", ctx.LabRoot);
            go.SetActive(false);
            var menu = go.AddComponent<HandMenu>();
            menu._ctx = ctx;
            menu._panel = Shapes.Empty("Panel", go.transform).transform;
            menu._panel.gameObject.SetActive(false);
            menu._previous = BubbleButton.Create("Menu Previous page", menu._panel, new Vector3(-0.034f, 0, 0),
                "Previous page", "Undo", 0.05f);
            menu._next = BubbleButton.Create("Menu Next page", menu._panel, new Vector3(0.034f, 0, 0),
                "Next page", "Redo", 0.05f);
            menu._pageLabel = Shapes.Label("Menu Page", menu._panel, new Vector3(0, -0.049f, -0.012f), "", 0.07f, 0.13f);
            menu._previous.PressStarted += () => menu.BeginPress(menu._previous);
            menu._next.PressStarted += () => menu.BeginPress(menu._next);
            menu._summon = BubbleButton.Create("Menu Summon", go.transform, Vector3.zero, "Menu", "Home", 0.045f);
            menu._summon.Pressed += menu.OpenFromSummon;
            menu._summon.gameObject.SetActive(false);
            menu._previous.Pressed += () => menu.CompletePagePress(menu._previous, -1);
            menu._next.Pressed += () => menu.CompletePagePress(menu._next, 1);
            go.SetActive(true);
            return menu;
        }

        // Adds an action. `visible` hides entries that do not apply right now (e.g. Skip after the intro).
        // The menu stays open after most actions; `closesMenu` is for actions that hand the user something
        // else to look at or do (a panel, the title screen, moving the bench).
        public void Add(string label, Action action, Func<bool> visible = null, bool closesMenu = false)
        {
            var button = BubbleButton.Create("Menu " + label, _panel, Vector3.zero, label, IconFor(label));
            var entry = new Entry { Button = button, Visible = visible, ClosesMenu = closesMenu };
            button.PressStarted += () => BeginPress(button);
            button.Pressed += () =>
            {
                if (_pending != button) return;
                bool stillAvailable = entry.Visible == null || entry.Visible();
                if (closesMenu)
                {
                    Close();
                    _palmRearm = true;
                }
                else ReleasePress();
                if (!stillAvailable) return;
                Debug.Log("[DrMole] Hand menu: " + label);
                action();
                // Toggles swap entries (Electrons on/off); the open ring shows the new set at once.
                if (!closesMenu && IsOpen) LayoutPage();
            };
            _entries.Add(entry);
            LayoutPage();
        }

        static string IconFor(string label) => label switch
        {
            "Main menu" or "Home" => "Home",
            "Toolkit" => "Toolkit",
            "Confirm bench" => "ConfirmBench",
            "Experiments" => "Experiments",
            "Hint" or "Ask Dr. Mole" => "Hint",
            "End experiment" => "EndExperiment",
            "Workbench on" or "Workbench off" => "Workbench",
            "Electrons on" or "Electrons off" => "Electrons",
            "Undo" or "Bring back models" => "Undo",
            "Redo" => "Redo",
            "Reset" => "Reset",
            "Undock" => "Undock",
            "Load comparison" => "Compare",
            "Save discovery" or "Browse discoveries" => "SaveDiscovery",
            "Skip tour" or "Skip tutorial" => "SkipTour",
            "Water tour" or "Replay tutorial" => "WaterTour",
            "Hide hints" or "Show hints" => "Hints",
            "Move bench" => "MoveBench",
            "Swap hands" => "SwapHands",
            _ => throw new ArgumentException("No bubble icon is mapped for hand-menu action: " + label, nameof(label)),
        };

        void OnEnable()
        {
            if (_ctx?.Tracking != null) _ctx.Tracking.TrackingLost += Suspend;
        }

        void OnDisable()
        {
            if (_ctx?.Tracking != null) _ctx.Tracking.TrackingLost -= Suspend;
            Suspend();
        }

        void OnApplicationFocus(bool focused)
        {
            _focused = focused;
            if (!focused) Suspend();
        }
        void OnApplicationPause(bool paused)
        {
            _paused = paused;
            if (paused) Suspend();
        }

        void Suspend()
        {
            Close();
            _palmRearm = true;
            // A controller button held through suspension must be released before reopening.
            _menuWasDown = true;
        }

        void BeginPress(BubbleButton button)
        {
            _pending = button;
            foreach (var entry in _entries) entry.Button.SetInputEnabled(false);
            _previous.SetInputEnabled(false);
            _next.SetInputEnabled(false);
        }

        void CompletePagePress(BubbleButton button, int direction)
        {
            if (_pending != button) return;
            _pending = null;
            ChangePage(direction);
        }

        // The popped bubble returns and every bubble takes presses again, on the same page.
        void ReleasePress()
        {
            _pending = null;
            foreach (var entry in _entries) entry.Button.ResetForReuse();
            _previous.ResetForReuse();
            _next.ResetForReuse();
        }

        public void NextPage() { if (_pending == null) ChangePage(1); }
        public void PreviousPage() { if (_pending == null) ChangePage(-1); }

        void ChangePage(int direction)
        {
            LayoutPage();
            _pageIndex = (_pageIndex + direction + _pageCount) % _pageCount;
            LabAudio.Play(SoundCue.PageTurn, _panel.position);
            foreach (var entry in _entries) entry.Button.ResetForReuse();
            _previous.ResetForReuse();
            _next.ResetForReuse();
            LayoutPage();
        }

        // Bench-anchored Menu button: toggles the menu above itself.
        public void AddToggle(Transform parent, Vector3 localPos)
        {
            var button = PokeButton.Create("Menu Toggle", parent, localPos, new Vector2(0.07f, 0.03f), "Menu", _ctx.Theme);
            button.Pressed += () =>
            {
                if (!_focused || _paused || !isActiveAndEnabled) return;
                bool open = !_toggleOpen;
                Close();
                _toggleOpen = open;
                if (open) Debug.Log("[DrMole] Hand menu opened by bench button");
            };
            _toggle = button.transform;
        }

        void OpenFromSummon()
        {
            HideSummon();
            if (_palmRearm || !_focused || _paused) return;
            _palmOpen = true;
            _palmDownSince = -1f;
            Debug.Log("[DrMole] Hand menu opened by Menu bubble");
        }

        void ShowSummon(Vector3 palm)
        {
            _summonLostSince = -1f;
            _summon.transform.position = palm + Vector3.up * SummonLift;
            var cam = Camera.main;
            if (cam != null)
            {
                var away = _summon.transform.position - cam.transform.position;
                if (away.sqrMagnitude > 1e-6f) _summon.transform.rotation = Quaternion.LookRotation(away, Vector3.up);
            }
            if (!_summon.gameObject.activeSelf) _summon.gameObject.SetActive(true);
        }

        void HideSummon()
        {
            _summonLostSince = -1f;
            if (_summon != null && _summon.gameObject.activeSelf && !_summon.IsPressing) _summon.gameObject.SetActive(false);
        }

        static bool LookingAt(Vector3 point)
        {
            if (!HandPoses.TryGetGaze(out var gaze, out bool eyes)) return false;
            return Vector3.Angle(gaze.direction, point - gaze.origin) < (eyes ? EyeGazeAngle : HeadGazeAngle);
        }

        public void Close()
        {
            _pending = null;
            HideSummon();
            _palmOpen = false;
            _controllerOpen = false;
            _toggleOpen = false;
            _palmUpSince = -1f;
            _palmDownSince = -1f;
            _pageIndex = 0;
            Hide();
        }

        void LateUpdate()
        {
            if (!_focused || _paused) return;
            // Hold the selected bubble still and visible until the pop completes. Tracking/focus
            // loss and explicit Close still cancel the pending action immediately.
            if (_pending != null) return;
            bool menuHandLeft = !LeftHanded;
            UpdateController(menuHandLeft);
            if (_controllerOpen && HandPoses.TryGetController(menuHandLeft, out var controller))
            {
                HideSummon();
                Place(controller.position + controller.rotation * new Vector3(0, 0.05f, 0.04f));
                return;
            }
            _controllerOpen = false;
            if (_toggleOpen && _toggle != null && _toggle.gameObject.activeInHierarchy)
            {
                HideSummon();
                // The fallback button lives on the guide. Bring the entire ring in front of
                // that tilted board so the lower bubbles are visible and reachable.
                var viewer = Camera.main;
                var towardViewer = viewer != null
                    ? Vector3.ProjectOnPlane(viewer.transform.position - _toggle.position, Vector3.up)
                    : -_toggle.forward;
                if (towardViewer.sqrMagnitude < 1e-6f) towardViewer = -_toggle.forward;
                Place(_toggle.position + Vector3.up * 0.05f + towardViewer.normalized * ToggleClearance);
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

        // The side of the hand that opens the menu, and whether it is a tracked hand. Tracked hands use the
        // back of the hand (away from the palm); controllers use the grip pose's palm side: OpenXR grip +X
        // leaves the left palm and enters the right palm.
        static bool TryGetFacing(bool left, out Vector3 palm, out Vector3 normal, out bool hand)
        {
            hand = HandPoses.TryGetPalm(left, out palm, out normal);
            if (hand)
            {
                normal = -normal;
                return true;
            }
            if (!HandPoses.TryGetController(left, out var controller)) return false;
            palm = controller.position;
            normal = controller.rotation * (left ? Vector3.right : Vector3.left);
            return true;
        }

        void UpdatePalm(bool left)
        {
            var cam = Camera.main;
            float now = Time.unscaledTime;
            // Working with the menu hand (or the headset's own gesture) never opens or keeps the menu.
            if (HandPoses.IsHolding(left) || HandPoses.SystemGesture(left)) _busyUntil = now + HoldGrace;
            if (now < _busyUntil)
            {
                if (_palmOpen) Close();
                _palmRearm = true;
                HideSummon();
                Hide();
                return;
            }
            if (cam == null || !TryGetFacing(left, out var palm, out var normal, out bool hand))
            {
                if (Time.unscaledTime >= _nextLog)
                {
                    _nextLog = Time.unscaledTime + LogInterval;
                    Debug.Log($"[DrMole] Hand menu palm: not found ({HandPoses.Describe()})");
                }
                _palmRearm = true;
                HideSummon();
                Hide();
                return;
            }
            var toHand = palm - cam.transform.position;
            float dot = Vector3.Dot(normal, -toHand.normalized);
            bool inView = !hand || (toHand.magnitude < GlanceReach && Vector3.Angle(cam.transform.forward, toHand) < GlanceAngle);
            if (now >= _nextLog)
            {
                _nextLog = now + LogInterval;
                Debug.Log($"[DrMole] Hand menu palm: {HandPoses.Describe()} {(left ? "left" : "right")} dot={dot:0.00} open={_palmOpen}");
            }
            if (!_palmOpen && _palmRearm)
            {
                HideSummon();
                if (dot < CloseDot) _palmRearm = false;
                _palmUpSince = -1f;
            }
            else if (!_palmOpen)
            {
                if (dot > OpenDot && inView && LookingAt(palm))
                {
                    if (_palmUpSince < 0f) _palmUpSince = now;
                    if (now - _palmUpSince >= OpenDelay) ShowSummon(palm);
                }
                else
                {
                    _palmUpSince = -1f;
                    // A short grace so the bubble does not flicker while the other hand reaches for it.
                    if (SummonShown && !_summon.IsPressing)
                    {
                        if (_summonLostSince < 0f) _summonLostSince = now;
                        if (now - _summonLostSince >= SummonHide) HideSummon();
                        else if (dot > CloseDot) _summon.transform.position = palm + Vector3.up * SummonLift;
                    }
                }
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
            if (_palmOpen) { HideSummon(); Place(palm + Vector3.up * Lift); }
            else Hide();
        }

        void Hide()
        {
            if (_panel == null || !_panel.gameObject.activeSelf) return;
            _panel.gameObject.SetActive(false);
            LabAudio.Play(SoundCue.MenuClose, _panel.position);
        }

        void Place(Vector3 bottom)
        {
            LayoutPage();
            _panel.position = bottom + Vector3.up * RingRadius;
            var cam = Camera.main;
            if (cam != null)
            {
                var toPanel = bottom - cam.transform.position;
                toPanel.y = 0f;
                if (toPanel.sqrMagnitude > 1e-6f) _panel.rotation = Quaternion.LookRotation(toPanel, Vector3.up);
            }
            if (!_panel.gameObject.activeSelf)
            {
                _panel.gameObject.SetActive(true);
                LabAudio.Play(SoundCue.MenuOpen, _panel.position);
                _ctx.Guide?.NotifyMenuOpened();
            }
        }

        void LayoutPage()
        {
            _visible.Clear();
            foreach (var entry in _entries)
                if (entry.Visible == null || entry.Visible()) _visible.Add(entry);
            _pageCount = Mathf.Max(1, Mathf.CeilToInt(_visible.Count / (float)ActionsPerPage));
            _pageIndex = Mathf.Clamp(_pageIndex, 0, _pageCount - 1);
            int first = _pageIndex * ActionsPerPage;
            int count = Mathf.Min(ActionsPerPage, _visible.Count - first);
            foreach (var entry in _entries)
            {
                int index = _visible.IndexOf(entry) - first;
                bool shown = index >= 0 && index < count;
                if (entry.Button.gameObject.activeSelf != shown) entry.Button.gameObject.SetActive(shown);
                if (!shown) continue;
                float angle = (90f - index * 360f / count) * Mathf.Deg2Rad;
                entry.Button.transform.localPosition = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * RingRadius;
            }
            bool paged = _pageCount > 1;
            _previous.gameObject.SetActive(paged);
            _next.gameObject.SetActive(paged);
            _pageLabel.gameObject.SetActive(paged);
            if (_labelPage != _pageIndex || _labelPageCount != _pageCount)
            {
                _labelPage = _pageIndex;
                _labelPageCount = _pageCount;
                _pageLabel.text = (_pageIndex + 1) + " / " + _pageCount;
            }
        }
    }
}
