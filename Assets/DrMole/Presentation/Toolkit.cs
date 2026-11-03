using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace DrMole.Presentation
{
    public enum ToolId { Guide, PeriodicTable, Cradle, MatterMaker, ThermalChamber, WhyLens, ComparisonStand, DiscoveryCabinet, RecoveryTray, ReactionStation }

    // A lab tool that can be taken out, carried by its grip bar and set down anywhere. Released over a
    // confirmed workbench it rests on the surface and rides along with the bench; elsewhere it floats.
    // Tools stay upright and turn to face the user when let go.
    public sealed class ToolBody : MonoBehaviour
    {
        const float SettleSpeed = 1.2f;

        Toolkit _kit;
        XRGrabInteractable _grab;
        bool _releasePending;
        Vector3? _settleTarget;
        readonly List<GameObject> _companions = new List<GameObject>();

        public ToolId Id { get; private set; }
        public string Title { get; private set; }
        public string Blurb { get; private set; }
        // Where the guide puts the tool, relative to the workspace frame (the old bench layout).
        public Vector3 DefaultSlot { get; private set; }
        public bool Snaps { get; private set; }
        // Half the tool's horizontal footprint, for keeping spawned tools apart.
        public float Radius { get; private set; }
        public bool IsOut => gameObject.activeSelf;
        public bool IsHeld => _grab != null && _grab.isSelected;

        // Called before the tool is put away (e.g. the Why Lens returns to its dock).
        public event Action Stowing;

        public static ToolBody Attach(LabContext ctx, Toolkit kit, GameObject root, ToolId id, string title, string blurb,
            Vector3 defaultSlot, Vector3 gripLocal, float gripWidth, bool snaps = true)
        {
            // Measured while built at the origin, before the grip is added.
            var bounds = new Bounds(root.transform.position, Vector3.zero);
            foreach (var r in root.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);

            // Inactive while adding the grab so it registers only the grip collider, never the tool's own parts.
            root.SetActive(false);
            var tool = root.AddComponent<ToolBody>();
            tool._kit = kit;
            tool.Id = id;
            tool.Title = title;
            tool.Blurb = blurb;
            tool.DefaultSlot = defaultSlot;
            tool.Snaps = snaps;
            tool.Radius = Mathf.Max(bounds.extents.x, bounds.extents.z, 0.05f);

            var grip = Shapes.Primitive(PrimitiveType.Cube, "Grip", root.transform, gripLocal,
                new Vector3(gripWidth, 0.012f, 0.014f), ctx.Theme.trim, keepCollider: true);
            var body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            tool._grab = root.AddComponent<XRGrabInteractable>();
            tool._grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            tool._grab.throwOnDetach = false;
            tool._grab.trackRotation = false;
            tool._grab.useDynamicAttach = true;
            tool._grab.colliders.Add(grip.GetComponent<Collider>());
            tool._grab.selectEntered.AddListener(_ => tool.OnGrabbed());
            tool._grab.selectExited.AddListener(_ => tool._releasePending = true);
            root.SetActive(true);
            kit.Register(tool);
            return tool;
        }

        // Objects that live outside the tool's hierarchy but appear and disappear with it.
        public void AddCompanion(GameObject companion) => _companions.Add(companion);

        public void Show(Vector3 position, Quaternion rotation)
        {
            _settleTarget = null;
            transform.SetParent(_kit.FloatParent, true);
            transform.SetPositionAndRotation(position, rotation);
            SetVisible(true);
        }

        public void Stow()
        {
            if (!IsOut) return;
            Stowing?.Invoke();
            _settleTarget = null;
            transform.SetParent(_kit.FloatParent, true);
            SetVisible(false);
        }

        public void SetVisible(bool visible)
        {
            gameObject.SetActive(visible);
            foreach (var c in _companions) c.SetActive(visible);
        }

        void OnGrabbed()
        {
            _settleTarget = null;
            _releasePending = false;
        }

        void Update()
        {
            // Deferred: XRI restores the original parent on release, after selectExited.
            if (_releasePending && !_grab.isSelected)
            {
                _releasePending = false;
                transform.rotation = _kit.FacingUser(transform.position);
                _kit.Rest(this);
            }
            if (_settleTarget == null || _grab.isSelected) return;
            transform.position = Vector3.MoveTowards(transform.position, _settleTarget.Value, SettleSpeed * Time.deltaTime);
            if ((transform.position - _settleTarget.Value).sqrMagnitude < 1e-8f) _settleTarget = null;
        }

        // World position of the bottom of the tool (root origin sits on the tool's base).
        public Vector3 BasePoint => transform.position;

        public void SettleTo(Vector3 worldPosition, Transform surface)
        {
            transform.SetParent(surface, true);
            _settleTarget = worldPosition;
        }

        public void Float() => transform.SetParent(_kit.FloatParent, true);
    }

    // Owns one tool per ToolId and decides where tools appear and whether they rest on the workbench.
    public sealed class Toolkit
    {
        const float SpawnDistance = 0.45f;
        const float SpawnDrop = 0.3f;
        // F15 seated and short-reach use: tools appear higher relative to the head and closer.
        const float SeatedDrop = 0.2f;
        public const float ShortReachScale = 0.75f;

        readonly LabContext _ctx;
        readonly Dictionary<ToolId, ToolBody> _tools = new Dictionary<ToolId, ToolBody>();
        readonly List<ToolBody> _order = new List<ToolBody>();
        readonly HashSet<ToolId> _pausedOut = new HashSet<ToolId>();
        bool _paused;

        public Transform FloatParent => _ctx.LabRoot;
        public Transform Frame { get; }
        public BenchController Bench { get; set; }
        // Left-handed layout: default slots mirror across the frame's center line.
        public bool Mirrored { get; set; }
        public bool Seated { get; set; }
        public bool ShortReach { get; set; }
        public IReadOnlyList<ToolBody> All => _order;

        public event Action Changed;

        public Toolkit(LabContext ctx, Transform frame)
        {
            _ctx = ctx;
            Frame = frame;
        }

        public void Register(ToolBody tool)
        {
            _tools[tool.Id] = tool;
            _order.Add(tool);
        }

        public ToolBody Get(ToolId id) => _tools.TryGetValue(id, out var tool) ? tool : null;

        public bool IsOut(ToolId id) => _paused ? _pausedOut.Contains(id) : Get(id)?.IsOut == true;

        // Toolkit "Take out" / "Bring here": in front of the user, clear of other tools.
        public void TakeOut(ToolId id)
        {
            var tool = Get(id);
            if (tool == null || _paused) return;
            var position = SpawnPoint(tool);
            tool.Show(position, FacingUser(position));
            Rest(tool);
            Changed?.Invoke();
        }

        // Guide and restores: shows a stored tool at its default slot; a tool already out stays where it is.
        public void Ensure(ToolId id)
        {
            var tool = Get(id);
            if (tool == null || IsOut(id)) return;
            if (_paused)
            {
                _pausedOut.Add(id);
                return;
            }
            var slot = tool.DefaultSlot;
            if (Mirrored) slot.x = -slot.x;
            tool.Show(Frame.TransformPoint(slot), Frame.rotation);
            Rest(tool);
            Changed?.Invoke();
        }

        // Load Lab: shows a tool where it was saved, relative to the frame; it rests on the bench if over it.
        public void Place(ToolId id, Vector3 framePosition, float frameYaw)
        {
            var tool = Get(id);
            if (tool == null) return;
            var rotation = Frame.rotation * Quaternion.Euler(0, frameYaw, 0);
            if (_paused)
            {
                _pausedOut.Add(id);
                tool.transform.SetPositionAndRotation(Frame.TransformPoint(framePosition), rotation);
                return;
            }
            tool.Show(Frame.TransformPoint(framePosition), rotation);
            Rest(tool);
            Changed?.Invoke();
        }

        // Start screen: every tool goes back in the toolkit.
        public void StowAll()
        {
            _pausedOut.Clear();
            foreach (var tool in _order) tool.Stow();
            Changed?.Invoke();
        }

        public void PutAway(ToolId id)
        {
            var tool = Get(id);
            if (tool == null) return;
            if (_paused) _pausedOut.Remove(id);
            else tool.Stow();
            Changed?.Invoke();
        }

        // Missing passthrough hides every tool except the guide, which explains the pause.
        public void SetPaused(bool paused)
        {
            if (paused == _paused) return;
            _paused = paused;
            foreach (var tool in _order)
            {
                if (tool.Id == ToolId.Guide) continue;
                if (paused)
                {
                    if (tool.IsOut) _pausedOut.Add(tool.Id);
                    tool.SetVisible(false);
                }
                else if (_pausedOut.Contains(tool.Id)) tool.SetVisible(true);
            }
            if (!paused) _pausedOut.Clear();
            Changed?.Invoke();
        }

        // Rests the tool on the workbench when it is over it; otherwise it floats where it is.
        public void Rest(ToolBody tool)
        {
            if (tool.Snaps && Bench != null && Bench.TryRest(tool.BasePoint, out var y))
            {
                var p = tool.BasePoint;
                tool.SettleTo(new Vector3(p.x, y, p.z), Bench.transform);
                return;
            }
            tool.Float();
        }

        // The bench is going away: tools resting on it stay where they are, floating.
        public void LiftOffBench()
        {
            if (Bench == null) return;
            foreach (var tool in _order)
                if (tool.transform.parent == Bench.transform) tool.Float();
        }

        // Recenter: moves the frame and floating tools together so the lab stays where the user expects.
        public void Shift(Vector3 delta)
        {
            Frame.position += delta;
            foreach (var tool in _order)
                if (tool.transform.parent == FloatParent) tool.transform.position += delta;
        }

        public Quaternion FacingUser(Vector3 position)
        {
            var head = Head;
            var away = head != null ? Vector3.ProjectOnPlane(position - head.position, Vector3.up) : Vector3.zero;
            if (away.sqrMagnitude < 1e-4f && head != null) away = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            return away.sqrMagnitude < 1e-4f ? Frame.rotation : Quaternion.LookRotation(away.normalized, Vector3.up);
        }

        // In front of the user at working height; slides sideways until it clears tools already out.
        public Vector3 SpawnPoint(ToolBody tool = null)
        {
            var head = Head;
            if (head == null) return Frame.position;
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f) forward = Frame.forward;
            forward.Normalize();
            var right = Vector3.Cross(Vector3.up, forward);
            var center = head.position + forward * (SpawnDistance * (ShortReach ? ShortReachScale : 1f))
                         + Vector3.down * (Seated ? SeatedDrop : SpawnDrop);
            float radius = tool != null ? tool.Radius : 0.05f;
            for (int i = 0; i < 9; i++)
            {
                float step = (i + 1) / 2 * (i % 2 == 1 ? 1f : -1f) * 0.12f;
                var candidate = center + right * step;
                if (Clear(candidate, radius, tool)) return candidate;
            }
            return center;
        }

        bool Clear(Vector3 point, float radius, ToolBody self)
        {
            foreach (var other in _order)
            {
                if (other == self || !other.IsOut || other.Id == ToolId.Guide) continue;
                var d = other.transform.position - point;
                d.y = 0f;
                if (d.magnitude < radius + other.Radius) return false;
            }
            return true;
        }

        static Transform Head => Camera.main != null ? Camera.main.transform : null;
    }

    // F03/F09 toolkit: a card for each tool with Take out / Bring here and Put away. Opened from the palm
    // menu in front of the user; carry it by its title bar.
    public sealed class ToolkitPanel : MonoBehaviour
    {
        const int Columns = 3;
        static readonly Vector2 CardSize = new Vector2(0.17f, 0.105f);
        static readonly Vector2 ButtonSize = new Vector2(0.075f, 0.026f);
        const float Gap = 0.008f;

        Toolkit _kit;
        float _height;
        readonly List<Card> _cards = new List<Card>();
        XRGrabInteractable _grab;
        bool _releasePending;

        sealed class Card
        {
            public ToolBody Tool;
            public PokeButton Take;
            public PokeButton Away;
        }

        public static ToolkitPanel Create(LabContext ctx, Toolkit kit)
        {
            var go = Shapes.Empty("Toolkit Panel", ctx.LabRoot);
            go.SetActive(false);
            var panel = go.AddComponent<ToolkitPanel>();
            panel._kit = kit;

            int rows = Mathf.CeilToInt(kit.All.Count / (float)Columns);
            float width = Columns * CardSize.x + (Columns + 1) * Gap;
            float height = rows * CardSize.y + (rows + 1) * Gap;
            panel._height = height;
            Shapes.Primitive(PrimitiveType.Cube, "Board", go.transform, new Vector3(0, -height / 2f, 0.008f),
                new Vector3(width, height, 0.008f), ctx.Theme.trim);

            var bar = Shapes.Primitive(PrimitiveType.Cube, "Title Bar", go.transform, new Vector3(0, 0.02f, 0.006f),
                new Vector3(width, 0.04f, 0.012f), ctx.Theme.enamel, keepCollider: true);
            var title = Shapes.Label("Title", go.transform, new Vector3(-0.04f, 0.02f, -0.001f),
                "<b>Toolkit</b>  <size=70%>grab this bar to move</size>", 0.1f, width - 0.1f, TextAlignmentOptions.MidlineLeft);
            title.rectTransform.sizeDelta = new Vector2(width - 0.1f, 0.04f);
            var close = PokeButton.Create("Toolkit Close", go.transform, new Vector3(width / 2f - 0.04f, 0.02f, -0.006f),
                new Vector2(0.06f, 0.028f), "Close", ctx.Theme);
            close.Pressed += panel.Close;

            for (int i = 0; i < kit.All.Count; i++)
            {
                int col = i % Columns, row = i / Columns;
                var center = new Vector3(-width / 2f + Gap + CardSize.x / 2f + col * (CardSize.x + Gap),
                    -Gap - CardSize.y / 2f - row * (CardSize.y + Gap), 0);
                panel._cards.Add(panel.BuildCard(ctx, go.transform, center, kit.All[i]));
            }

            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            panel._grab = go.AddComponent<XRGrabInteractable>();
            panel._grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            panel._grab.throwOnDetach = false;
            panel._grab.trackRotation = false;
            panel._grab.useDynamicAttach = true;
            panel._grab.colliders.Add(bar.GetComponent<Collider>());
            panel._grab.selectExited.AddListener(_ => panel._releasePending = true);
            kit.Changed += panel.Refresh;
            return panel;
        }

        Card BuildCard(LabContext ctx, Transform parent, Vector3 center, ToolBody tool)
        {
            var root = Shapes.Empty("Card " + tool.Id, parent, center).transform;
            Shapes.Primitive(PrimitiveType.Cube, "Back", root, new Vector3(0, 0, 0.002f), new Vector3(CardSize.x, CardSize.y, 0.004f), ctx.Theme.enamel);
            var name = Shapes.Label("Name", root, new Vector3(-0.012f, 0.036f, -0.001f), "<b>" + tool.Title + "</b>", 0.09f,
                CardSize.x - 0.04f, TextAlignmentOptions.MidlineLeft);
            name.rectTransform.sizeDelta = new Vector2(CardSize.x - 0.04f, 0.02f);
            var blurb = Shapes.Label("Blurb", root, new Vector3(0, 0.006f, -0.001f), tool.Blurb, 0.07f,
                CardSize.x - 0.012f, TextAlignmentOptions.TopLeft);
            blurb.rectTransform.sizeDelta = new Vector2(CardSize.x - 0.012f, 0.035f);
            BuildIcon(ctx, root, new Vector3(CardSize.x / 2f - 0.016f, 0.034f, -0.008f), tool.Id);

            var card = new Card { Tool = tool };
            card.Take = PokeButton.Create("Take " + tool.Id, root, new Vector3(-0.042f, -0.033f, -0.008f), ButtonSize, "Take out", ctx.Theme);
            card.Take.Pressed += () => _kit.TakeOut(tool.Id);
            card.Away = PokeButton.Create("Away " + tool.Id, root, new Vector3(0.042f, -0.033f, -0.008f), ButtonSize, "Put away", ctx.Theme);
            card.Away.Pressed += () => _kit.PutAway(tool.Id);
            return card;
        }

        // Small primitive sketch of each tool so cards read at a glance (shape, not color alone).
        static void BuildIcon(LabContext ctx, Transform card, Vector3 at, ToolId id)
        {
            var icon = Shapes.Empty("Icon", card, at).transform;
            var t = ctx.Theme;
            switch (id)
            {
                case ToolId.Guide:
                    Shapes.Primitive(PrimitiveType.Cube, "Board", icon, Vector3.zero, new Vector3(0.022f, 0.014f, 0.002f), t.trim);
                    break;
                case ToolId.PeriodicTable:
                    for (int i = 0; i < 3; i++)
                        Shapes.Primitive(PrimitiveType.Cube, "Tile", icon, new Vector3((i - 1) * 0.008f, 0, 0), Vector3.one * 0.007f, i == 1 ? t.button : t.trim);
                    break;
                case ToolId.Cradle:
                    Shapes.Primitive(PrimitiveType.Cylinder, "Base", icon, new Vector3(0, -0.008f, 0), new Vector3(0.02f, 0.001f, 0.02f), t.trim);
                    Shapes.Primitive(PrimitiveType.Cylinder, "Post", icon, Vector3.zero, new Vector3(0.003f, 0.008f, 0.003f), t.trim);
                    break;
                case ToolId.MatterMaker:
                    Shapes.Primitive(PrimitiveType.Cylinder, "Pad", icon, Vector3.zero, new Vector3(0.022f, 0.002f, 0.022f), t.button)
                        .transform.localRotation = Quaternion.Euler(-70f, 0, 0);
                    break;
                case ToolId.ThermalChamber:
                    Shapes.Primitive(PrimitiveType.Cylinder, "Glass", icon, Vector3.zero, new Vector3(0.012f, 0.011f, 0.012f), t.trim);
                    break;
                case ToolId.WhyLens:
                    Shapes.Primitive(PrimitiveType.Cylinder, "Rim", icon, new Vector3(0, 0.003f, 0), new Vector3(0.016f, 0.001f, 0.016f), t.trim)
                        .transform.localRotation = Quaternion.Euler(-90f, 0, 0);
                    Shapes.Primitive(PrimitiveType.Capsule, "Handle", icon, new Vector3(0, -0.01f, 0), new Vector3(0.003f, 0.005f, 0.003f), t.trim);
                    break;
                case ToolId.ComparisonStand:
                    Shapes.Primitive(PrimitiveType.Cylinder, "Vial A", icon, new Vector3(-0.005f, 0, 0), new Vector3(0.006f, 0.009f, 0.006f), t.trim);
                    Shapes.Primitive(PrimitiveType.Cylinder, "Vial B", icon, new Vector3(0.005f, 0, 0), new Vector3(0.006f, 0.009f, 0.006f), t.button);
                    break;
                case ToolId.DiscoveryCabinet:
                    for (int i = 0; i < 4; i++)
                        Shapes.Primitive(PrimitiveType.Cube, "Card", icon, new Vector3(i % 2 == 0 ? -0.005f : 0.005f, i < 2 ? 0.004f : -0.004f, 0),
                            new Vector3(0.008f, 0.006f, 0.002f), t.trim);
                    break;
                case ToolId.RecoveryTray:
                    Shapes.Primitive(PrimitiveType.Cube, "Tray", icon, Vector3.zero, new Vector3(0.022f, 0.003f, 0.014f), t.trim)
                        .transform.localRotation = Quaternion.Euler(-60f, 0, 0);
                    break;
            }
        }

        public bool IsOpen => gameObject.activeSelf;

        // Opens in front of the user, centered a little below eye level and above the working height.
        public void Open()
        {
            var cam = Camera.main;
            if (cam != null)
            {
                var forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
                if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
                forward.Normalize();
                var position = cam.transform.position + forward * 0.42f + Vector3.up * (_height / 2f - 0.1f);
                transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, Vector3.up));
            }
            gameObject.SetActive(true);
            Refresh();
        }

        public void Close() => gameObject.SetActive(false);

        void Refresh()
        {
            if (!IsOpen) return;
            foreach (var card in _cards)
            {
                bool isOut = _kit.IsOut(card.Tool.Id);
                card.Take.Text = isOut ? "Bring here" : "Take out";
                if (card.Away.gameObject.activeSelf != isOut) card.Away.gameObject.SetActive(isOut);
            }
        }

        void Update()
        {
            if (!_releasePending || _grab.isSelected) return;
            _releasePending = false;
            transform.rotation = _kit.FacingUser(transform.position);
        }
    }
}
