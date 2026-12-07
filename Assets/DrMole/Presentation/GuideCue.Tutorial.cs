using DrMole.Application;
using DrMole.Domain;
using UnityEngine;
using UnityEngine.Rendering;

namespace DrMole.Presentation
{
    public sealed partial class GuideCue
    {
        LineRenderer _halo, _arrow;
        readonly Vector3[] _circle = new Vector3[32];
        ToolkitPanel _toolbox;
        Transform _menuToggle, _toolkitBubble, _menuNext, _hydrogenTile, _oxygenTile, _lensHandle, _pad, _dial;
        AtomView _hydrogen, _oxygen, _spare, _anchorAtom, _pullAtom, _anyAtom, _sampleAtom;
        int _modelRevision = -1;
        int _modelRefreshFrame = -1;
        bool _showHalo, _showArrow;
        Transform _eye;

        void BuildTutorialCues()
        {
            _toolbox = _ctx.LabRoot.GetComponentInChildren<ToolkitPanel>(true);
            _menuToggle = _ctx.Toolkit.Get(ToolId.Guide).transform.Find("Menu Toggle");
            _toolkitBubble = _menu.transform.Find("Panel/Menu Toolkit");
            _menuNext = _menu.transform.Find("Panel/Menu Next page");
            var board = _ctx.Toolkit.Get(ToolId.PeriodicTable).transform.Find("Board");
            _hydrogenTile = board.Find("Tile H");
            _oxygenTile = board.Find("Tile O");
            _lensHandle = _ctx.LabRoot.Find("Why Lens/Handle");
            _pad = _ctx.Toolkit.Get(ToolId.MatterMaker)?.transform.Find("Pad Top");
            _dial = _ctx.Toolkit.Get(ToolId.ThermalChamber)?.transform.Find("Dial Mount/Temperature Dial");

            _halo = CueLine("Tutorial focus", _circle.Length);
            _halo.loop = true;
            _halo.useWorldSpace = false;
            for (int i = 0; i < _halo.positionCount; i++)
            {
                float angle = 2f * Mathf.PI * i / _halo.positionCount;
                _circle[i] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
            }
            _arrow = CueLine("Gesture path", 12);
        }

        LineRenderer CueLine(string name, int points)
        {
            var line = Shapes.Empty(name, transform).AddComponent<LineRenderer>();
            line.sharedMaterial = _ctx.Theme.tether;
            line.positionCount = points;
            line.widthMultiplier = .002f;
            line.numCornerVertices = 2;
            line.numCapVertices = 2;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            return line;
        }

        void HideTutorialCues()
        {
            _halo.enabled = _arrow.enabled = false;
            _ghost.localScale = Vector3.one * LabMetrics.AtomRadius(Element.H) * 2f;
        }

        void DrawTutorial()
        {
            _showHalo = _showArrow = false;
            _ring.gameObject.SetActive(false);
            _marker.gameObject.SetActive(false);
            if (_eye == null && Camera.main != null) _eye = Camera.main.transform;

            // The workspace builds its views in LateUpdate. Wait a frame after each edit before resolving
            // its atoms, then follow the stored transforms as they move, without repeatedly scanning chemistry.
            if (_step >= GuideStep.MakeBond && _step <= GuideStep.TryMaker)
            {
                if (_modelRevision != _ctx.Editor.Current.Revision)
                {
                    _modelRevision = _ctx.Editor.Current.Revision;
                    _modelRefreshFrame = Time.frameCount + 1;
                }
                if (_modelRefreshFrame >= 0 && Time.frameCount >= _modelRefreshFrame)
                {
                    RefreshTutorialModels();
                    _modelRefreshFrame = -1;
                }
            }

            switch (_step)
            {
                case GuideStep.WelcomeMenu:
                case GuideStep.OpenToolkit:
                    PointToMenu();
                    break;
                case GuideStep.OpenTable:
                    PointToTool(ToolId.PeriodicTable);
                    break;
                case GuideStep.PullAtom:
                    TileGesture(_hydrogenTile, take: true);
                    break;
                case GuideStep.ReadElement:
                    TileGesture(_oxygenTile, take: false);
                    break;
                case GuideStep.MakeBond:
                case GuideStep.MakeWater:
                    ShowWaterJoin();
                    break;
                case GuideStep.BreakBond:
                    if (_anchorAtom != null && _pullAtom != null)
                    {
                        var end = _pullAtom.transform.position;
                        var away = (end - _anchorAtom.transform.position).normalized;
                        AtomFocus(_anchorAtom);
                        Arrow(end, end + away * .14f, Vector3.zero);
                    }
                    else ShowWaterJoin();
                    break;
                case GuideStep.TrashAtom:
                    var held = _ctx.Workspace.HeldModel;
                    if (held != null && held.HeldAtom != null && _ctx.Trash.IsVisible)
                    {
                        var bin = _ctx.Trash.TargetPosition;
                        Focus(bin, .04f);
                        Arrow(held.HeldAtom.transform.position, bin, Vector3.up * .025f);
                    }
                    else if (_spare != null) AtomFocus(_spare);
                    else TileGesture(_hydrogenTile, take: true);
                    break;
                case GuideStep.TryLens:
                    if (PointToTool(ToolId.WhyLens))
                    {
                        if (_anyAtom == null) TileGesture(_hydrogenTile, take: true);
                        else
                        {
                            Focus(_lensHandle.position, .04f);
                            Arrow(_lensHandle.position, _anyAtom.transform.position, Vector3.up * .035f);
                        }
                    }
                    break;
                case GuideStep.TryMaker:
                    if (_pad != null && PointToTool(ToolId.MatterMaker))
                    {
                        Focus(_pad.position, .069f);
                        if (_sampleAtom != null) Arrow(_sampleAtom.transform.position, _pad.position, Vector3.up * .045f);
                        else ShowWaterJoin();
                    }
                    break;
                case GuideStep.TryChamber:
                    if (_dial != null && PointToTool(ToolId.ThermalChamber))
                    {
                        var center = _dial.position - _dial.forward * .022f;
                        Focus(center, .052f);
                        Arrow(center - _dial.right * .045f, center + _dial.right * .045f, _dial.up * .05f);
                    }
                    break;
            }

            _halo.enabled = _showHalo;
            _arrow.enabled = _showArrow;
            _ghost.gameObject.SetActive(_showArrow && !LabMotion.Reduced);
        }

        // Use the player's current menu page and toolbox selection, including when a tool was put away mid-step.
        void PointToMenu()
        {
            if (_menu.IsOpen)
            {
                var control = _toolkitBubble.gameObject.activeInHierarchy ? _toolkitBubble : _menuNext;
                Focus(control.position, .039f);
                return;
            }
            bool left = !_menu.LeftHanded;
            if (!HandPoses.IsHolding(left))
            {
                // Controllers open the menu with the menu button: point at the controller itself.
                if (LabInput.UsingControllers && HandPoses.TryGetController(left, out var controller))
                {
                    Focus(controller.position, .035f);
                    return;
                }
                if (HandPoses.TryGetPalm(left, out var palm, out var normal))
                {
                    Focus(palm - normal * .022f, .035f);
                    return;
                }
            }
            if (_menuToggle.gameObject.activeInHierarchy) Focus(_menuToggle.position, .043f);
        }

        bool PointToTool(ToolId id)
        {
            if (_ctx.Toolkit.IsOut(id) && _step != GuideStep.OpenTable) return true;
            var target = _toolbox.ControlForTaking(id);
            if (target == null) PointToMenu();
            else Focus(target.position, .047f);
            return false;
        }

        void TileGesture(Transform tile, bool take)
        {
            if (!PointToTool(ToolId.PeriodicTable)) return;
            var socket = tile.position;
            Focus(socket, .018f);
            var outside = socket - tile.forward * (take ? .14f : .047f);
            Arrow(take ? socket : outside, take ? outside : socket, take ? Vector3.up * .018f : Vector3.zero);
        }

        void ShowWaterJoin()
        {
            if (_oxygen == null || _hydrogen == null)
            {
                TileGesture(_oxygen == null ? _oxygenTile : _hydrogenTile, take: true);
                return;
            }
            AtomFocus(_oxygen);
            // During a grab the workspace owns the chemically validated join preview and rejection feedback.
            if (_ctx.Workspace.HeldModel == null)
                Arrow(_hydrogen.transform.position, _oxygen.transform.position, Vector3.up * .024f);
        }

        void AtomFocus(AtomView atom) => Focus(atom.transform.position, LabMetrics.AtomRadius(atom.Element) + .006f);

        void Focus(Vector3 point, float radius)
        {
            _showHalo = true;
            Quaternion facing = _eye != null ? _eye.rotation : Quaternion.identity;
            _halo.transform.SetPositionAndRotation(point - facing * Vector3.forward * .012f, facing);
            float pulse = 1f + .055f * LabMotion.Bob * Mathf.Sin(Time.unscaledTime * 3.2f);
            // Keep a constant world-space stroke width even on the 18 mm tile cue.
            for (int i = 0; i < _circle.Length; i++) _halo.SetPosition(i, _circle[i] * (radius * pulse));
        }

        // One continuous arrow keeps the start, direction and destination visible in both eyes, even when
        // the player turns off the moving bead. None of these shapes has colliders or enters the workspace.
        void Arrow(Vector3 from, Vector3 to, Vector3 bend)
        {
            if (Vector3.Distance(from, to) < .025f) return;
            _showArrow = true;
            const int segments = 8;
            Vector3 Path(float k) => Vector3.Lerp(from, to, k) + bend * Mathf.Sin(k * Mathf.PI);
            for (int i = 0; i <= segments; i++) _arrow.SetPosition(i, Path(i / (float)segments));
            var direction = (to - Path(.94f)).normalized;
            var towardEye = _eye != null ? (_eye.position - to).normalized : Vector3.back;
            var side = Vector3.Cross(direction, towardEye);
            if (side.sqrMagnitude < .001f) side = Vector3.Cross(direction, Vector3.up);
            side = side.normalized * .007f;
            var heel = to - direction * .014f;
            _arrow.SetPosition(9, heel + side);
            _arrow.SetPosition(10, to);
            _arrow.SetPosition(11, heel - side);
            if (LabMotion.Reduced) return;
            _ghost.localScale = Vector3.one * .014f;
            _ghost.position = Path(Mathf.SmoothStep(0, 1, Mathf.Repeat(Time.unscaledTime, DemoSeconds) / DemoSeconds));
        }

        void RefreshTutorialModels()
        {
            _hydrogen = _oxygen = _spare = _anchorAtom = _pullAtom = _anyAtom = _sampleAtom = null;
            var ws = _ctx.Editor.Current;
            foreach (var model in _ctx.Workspace.Models)
            {
                if (model == null || model.Atoms.Count == 0) continue;
                var first = model.Atoms[0];
                if (first == null || ws.FindAtom(first.AtomId) == null) continue;
                if (_anyAtom == null) _anyAtom = first;
                if (model.Atoms.Count == 1)
                {
                    if (!model.Docked) _spare = first;
                    if (ws.FindAtom(first.AtomId).Charge != 0) continue;
                    if (first.Element == Element.H) _hydrogen = first;
                    if (first.Element == Element.O && _oxygen == null) _oxygen = first;
                }
                if (model.Atoms.Count == 2)
                {
                    var second = model.Atoms[1];
                    if (second == null || ws.FindAtom(second.AtomId) == null) continue;
                    var o = first.Element == Element.O ? first : second;
                    var h = o == first ? second : first;
                    if (o.Element == Element.O && h.Element == Element.H && ws.FindAtom(o.AtomId).Charge == 0
                        && ws.FindAtom(h.AtomId).Charge == 0 && ws.FreeConnections(o.AtomId) == 1) _oxygen = o;
                }
                if (_step == GuideStep.BreakBond && _pullAtom == null) FindPullPair(model, ws);
                if (_step == GuideStep.TryMaker && _sampleAtom == null && model.Atoms.Count == 3)
                {
                    var recognition = _ctx.Content.Catalog.Recognize(ws.ComponentOf(first.AtomId));
                    if (recognition.Compound?.Id == "water") _sampleAtom = first;
                }
            }
        }

        // A terminal atom always has an unambiguous connection to pull, including in larger player-made models.
        void FindPullPair(ModelView model, MolecularGraph graph)
        {
            if (model.Atoms.Count < 2) return;
            foreach (var end in model.Atoms)
            {
                string neighbor = null;
                foreach (var bond in graph.Bonds)
                {
                    if (!bond.Touches(end.AtomId)) continue;
                    if (neighbor != null) { neighbor = null; break; }
                    neighbor = bond.Other(end.AtomId);
                }
                if (neighbor == null) continue;
                foreach (var atom in model.Atoms)
                {
                    if (atom.AtomId != neighbor) continue;
                    _anchorAtom = atom;
                    _pullAtom = end;
                    return;
                }
            }
        }
    }
}
