using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DrMole.Presentation
{
    // Isolated art-review scene only. Does not open a lab session or own menu/gameplay actions.
    public sealed class BubbleArtPreview : MonoBehaviour
    {
        [SerializeField] Camera _camera;
        [SerializeField] BubbleVisual[] _bubbles;
        [SerializeField] string[] _names;
        [SerializeField] Transform _labels;
        readonly List<GameObject> _temporary = new List<GameObject>();
        BubbleVisual _hovered;
        TextMeshPro _tooltip;
        TextMeshPro _homeCaption, _trashCaption;
        bool _reduced;
        int _mode, _page;
        float _resetAt;
        public Camera PreviewCamera => _camera;

        static readonly string[] Labels =
        {
            "Home", "Toolkit", "Confirm bench", "Experiments", "Hint", "End experiment",
            "Workbench", "Electrons", "Undo", "Redo", "Reset", "Undock", "Compare",
            "Save discovery", "Skip tour", "Water tour", "Hints", "Move bench", "Swap hands", "Trash"
        };

        public void Configure(Camera camera, BubbleVisual[] bubbles, string[] names)
        {
            _camera = camera;
            _bubbles = bubbles;
            _names = names;
        }

        void Clear()
        {
            _hovered = null;
            foreach (var item in _temporary) Remove(item);
            _temporary.Clear();
            if (_labels != null) Remove(_labels.gameObject);
            _labels = new GameObject("Review captions").transform;
            _labels.SetParent(transform, false);
            foreach (var bubble in _bubbles)
            {
                bubble.gameObject.SetActive(false);
                bubble.PreviewIdle();
                bubble.ReducedMotionOverride = _reduced;
            }
            _tooltip = null;
        }

        static void Remove(GameObject go)
        {
            if (go == null) return;
            go.SetActive(false);
            if (UnityEngine.Application.isPlaying) Destroy(go); else DestroyImmediate(go);
        }

        TextMeshPro Label(string text, Vector3 position, float size, Color color, float width = 0.8f)
        {
            var go = new GameObject("Caption " + text);
            go.transform.SetParent(_labels, false);
            go.transform.localPosition = position;
            var label = go.AddComponent<TextMeshPro>();
            LabText.Attach(label);
            label.text = text;
            label.fontSize = size * 0.16f;
            label.alignment = TextAlignmentOptions.Center;
            label.color = color;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.rectTransform.sizeDelta = new Vector2(width, 0.08f);
            return label;
        }

        void Place(BubbleVisual bubble, Vector3 position, float diameter)
        {
            bubble.transform.localPosition = position;
            bubble.transform.localRotation = Quaternion.Euler(-12, -16, 0);
            bubble.transform.localScale = Vector3.one * diameter;
            bubble.gameObject.SetActive(true);
            bubble.PreviewIdle();
        }

        public void ShowCatalog()
        {
            if (_bubbles == null) return;
            _mode = 0;
            Clear();
            _camera.orthographicSize = 0.34f;
            Label("DR. MOLE'S LAB  /  BUBBLE COLLECTION", new Vector3(0, .294f, 0), .95f, new Color(.62f, .94f, .86f));
            Label("20 sculpted miniatures  ·  animated parts  ·  shared PICO / Quest art", new Vector3(0, .264f, 0), .57f, new Color(.72f, .79f, .82f));
            for (int i = 0; i < _bubbles.Length; i++)
            {
                float x = (i % 5 - 2) * .145f;
                float y = .18f - (i / 5) * .128f;
                Place(_bubbles[i], new Vector3(x, y, 0), .091f);
                Label(Labels[i], new Vector3(x, y - .057f, -.02f), .65f, Color.white, .14f);
            }
            Label("Hover to explore   /   click to pop   /   artwork preview", new Vector3(0, -.306f, 0), .54f, new Color(.58f, .70f, .75f));
        }

        public void ShowCircle()
        {
            _mode = 1;
            Clear();
            _camera.orthographicSize = .32f;
            Label("ABOVE THE PALM", new Vector3(0, .271f, 0), .95f, new Color(.62f, .94f, .86f));
            Label("A circle of tactile little worlds", new Vector3(0, .243f, 0), .62f, new Color(.72f, .79f, .82f));
            int[][] pages =
            {
                new[] { 0, 1, 13, 8, 9, 6, 7, 16 },
                new[] { 2, 10, 11, 12, 14, 15, 17, 18 },
                new[] { 3, 4, 5 }
            };
            var indices = pages[_page % pages.Length];
            for (int i = 0; i < indices.Length; i++)
            {
                float angle = Mathf.PI * .5f - i * Mathf.PI * 2 / indices.Length;
                var position = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * .164f;
                Place(_bubbles[indices[i]], position, .083f);
                Label(Labels[indices[i]], position + new Vector3(0, -.054f, -.01f), .59f, Color.white, .13f);
            }
            Label("PALM\nMENU", new Vector3(0, .015f, 0), 1.0f, new Color(.8f, .89f, .92f));
            Label("Page " + (_page % 3 + 1) + " / 3", new Vector3(0, -.025f, 0), .55f, new Color(.48f, .68f, .72f));
            Label("Teal hover  ·  tooltip after 2 seconds  ·  pop on selection", new Vector3(0, -.264f, 0), .56f, new Color(.72f, .79f, .82f));
            _tooltip = Label("", new Vector3(0, -.075f, -.06f), .6f, Color.white, .26f);
        }

        public void ShowTrashSequence()
        {
            _mode = 2;
            Clear();
            _camera.orthographicSize = .19f;
            Label("A LITTLE CAN WITH A BIG JOB", new Vector3(0, .145f, 0), .9f, new Color(.62f, .94f, .86f));
            Label("Approach opens it. Retreat cancels. Confirmed release starts the intake.", new Vector3(0, .114f, 0), .53f, new Color(.72f, .79f, .82f));
            string[] captions = { "REST", "READY", "CANCEL", "INTAKE", "CLOSE + POP" };
            for (int i = 0; i < 5; i++)
            {
                var copy = Instantiate(_bubbles[19].gameObject, transform);
                copy.name = "Trash review " + captions[i];
                _temporary.Add(copy);
                var bubble = copy.GetComponent<BubbleVisual>();
                bubble.enabled = false;
                bubble.ReducedMotionOverride = _reduced;
                Place(bubble, new Vector3((i - 2) * .14f, .005f, 0), .105f);
                bubble.Advance(.5f);
                if (i > 0) { bubble.SetTrashReady(true); bubble.Advance(.35f); }
                if (i == 2) { bubble.SetTrashReady(false); bubble.Advance(.35f); }
                if (i >= 3)
                {
                    bubble.PlayDisposal();
                    bubble.Advance(i == 3 ? (_reduced ? .025f : .22f) : (_reduced ? .11f : .80f));
                }
                Label(captions[i], new Vector3((i - 2) * .14f, -.075f, 0), .67f, Color.white, .14f);
            }
            Label("Cosmetic study using a dummy object  ·  no lab data is deleted", new Vector3(0, -.133f, 0), .52f, new Color(.58f, .70f, .75f));
        }

        public void SampleAll(float seconds)
        {
            for (int i = 0; i < _bubbles.Length; i++)
            {
                if (!_bubbles[i].gameObject.activeSelf) continue;
                _bubbles[i].PreviewIdle();
                if (i == 0) _bubbles[i].SetHovered(true);
                _bubbles[i].Advance(seconds);
            }
        }

        // Deterministic animation reel, rendered by the same Unity camera/shaders as the prefabs.
        public void PrepareMotionReview()
        {
            Clear();
            _mode = 3;
            _camera.orthographicSize = .23f;
            Label("BUBBLES WITH PERSONALITY", new Vector3(0, .187f, 0), 1.05f, new Color(.62f, .94f, .86f));
            Label("Paper-fold miniatures  /  model and motion study", new Vector3(0, .158f, 0), .58f, new Color(.72f, .79f, .82f));
            Place(_bubbles[0], new Vector3(-.15f, .005f, 0), .19f);
            Place(_bubbles[19], new Vector3(.15f, .005f, 0), .19f);
            _homeCaption = Label("HOME", new Vector3(-.15f, -.124f, 0), .82f, Color.white, .25f);
            _trashCaption = Label("TRASH", new Vector3(.15f, -.124f, 0), .82f, Color.white, .25f);
            _tooltip = Label("", new Vector3(-.15f, .123f, -.06f), .57f, Color.white, .18f);
            Label("Hover grows + glows  ·  retreat cancels  ·  release closes + pops", new Vector3(0, -.182f, 0), .55f, new Color(.58f, .70f, .75f));
        }

        public void SampleMotionReview(float time)
        {
            var home = _bubbles[0];
            var trash = _bubbles[19];
            home.PreviewIdle();
            trash.PreviewIdle();
            if (time < .4f) { home.Advance(time); _homeCaption.text = "HOME / IDLE"; }
            else if (time < 3.15f)
            {
                home.Advance(.4f);
                home.SetHovered(true); home.Advance(time - .4f);
                _homeCaption.text = "HOME / HOVER";
            }
            else if (time < 3.65f)
            {
                home.Advance(.4f); home.SetHovered(true); home.Advance(2.75f); home.Pop(); home.Advance(time - 3.15f);
                _homeCaption.text = "HOME / SELECT + POP";
            }
            else { home.Advance(time - 3.65f); _homeCaption.text = "HOME / IDLE"; }
            _tooltip.text = time > 2.4f && time < 3.15f ? "Return to Home" : "";
            if (time < .7f) { trash.Advance(time); _trashCaption.text = "TRASH / IDLE"; }
            else if (time < 1.5f)
            {
                trash.Advance(.7f);
                trash.SetTrashReady(true); trash.Advance(time - .7f); _trashCaption.text = "TRASH / READY";
            }
            else if (time < 2.35f)
            {
                trash.Advance(.7f); trash.SetTrashReady(true); trash.Advance(.8f); trash.SetTrashReady(false); trash.Advance(time - 1.5f);
                _trashCaption.text = "TRASH / RETREAT = CANCEL";
            }
            else if (time < 3.25f)
            {
                trash.Advance(.7f); trash.SetTrashReady(true); trash.Advance(.8f); trash.SetTrashReady(false); trash.Advance(.85f);
                trash.SetTrashReady(true); trash.Advance(time - 2.35f); _trashCaption.text = "TRASH / READY";
            }
            else if (time < 4.6f)
            {
                trash.Advance(.7f); trash.SetTrashReady(true); trash.Advance(.8f); trash.SetTrashReady(false); trash.Advance(.85f);
                trash.SetTrashReady(true); trash.Advance(.9f); trash.PlayDisposal(); trash.Advance(time - 3.25f);
                _trashCaption.text = time < 3.70f ? "TRASH / INTAKE" : time < 4f ? "TRASH / LID CLOSES" : "TRASH / POP";
            }
            else { trash.Advance(time - 4.6f); _trashCaption.text = "TRASH / IDLE"; }
        }

        public void PrepareArrowReview()
        {
            Clear();
            _mode = 4;
            _camera.orthographicSize = .23f;
            Label("UNDO, REDO & RESET", new Vector3(0, .187f, 0), 1.05f, new Color(.62f, .94f, .86f));
            Label("Three folded arrows, each with its own motion", new Vector3(0, .158f, 0), .58f, new Color(.72f, .79f, .82f));
            for (int i = 0; i < 3; i++)
            {
                int index = 8 + i;
                float x = (i - 1) * .25f;
                Place(_bubbles[index], new Vector3(x, .005f, 0), .21f);
                Label(Labels[index], new Vector3(x, -.132f, 0), .82f, Color.white, .22f);
            }
            Label("Idle  ·  hover  ·  return to rest", new Vector3(0, -.182f, 0), .55f, new Color(.58f, .70f, .75f));
        }

        public void SampleArrowReview(float time)
        {
            for (int index = 8; index <= 10; index++)
            {
                var bubble = _bubbles[index];
                bubble.PreviewIdle();
                if (time < .5f) bubble.Advance(time);
                else if (time < 2.5f)
                {
                    bubble.Advance(.5f);
                    bubble.SetHovered(true);
                    bubble.Advance(time - .5f);
                }
                else bubble.Advance(time - 2.5f);
            }
        }

        void Update()
        {
            if (_mode >= 2 || _camera == null || Mouse.current == null) return;
            var mouse = Mouse.current.position.ReadValue();
            BubbleVisual target = null;
            if (Physics.Raycast(_camera.ScreenPointToRay(mouse), out var hit, 5f)) target = hit.collider.GetComponent<BubbleVisual>();
            if (target != _hovered)
            {
                if (_hovered != null) _hovered.SetHovered(false);
                _hovered = target;
                if (_hovered != null) _hovered.SetHovered(true);
            }
            if (_hovered != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                if (_hovered.name.Contains("Trash")) { _hovered.SetTrashReady(true); _hovered.PlayDisposal(); }
                else _hovered.Pop();
                _resetAt = Time.unscaledTime + 1.8f;
            }
            if (_resetAt > 0 && Time.unscaledTime >= _resetAt)
            {
                foreach (var bubble in _bubbles) if (bubble.gameObject.activeSelf && bubble.IsPopped) bubble.PreviewIdle();
                _hovered = null;
                _resetAt = 0;
            }
            if (_tooltip != null)
            {
                int index = _hovered == null ? -1 : Array.IndexOf(_bubbles, _hovered);
                _tooltip.text = index >= 0 && _hovered.HoverSeconds > 2f ? Labels[index] : "";
                if (index >= 0) _tooltip.transform.position = _hovered.transform.position + new Vector3(0, .070f, -.06f);
            }
        }

        void OnGUI()
        {
            GUILayout.BeginArea(new Rect(12, 12, 700, 42));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("All 20 models")) ShowCatalog();
            if (GUILayout.Button("Palm circle")) ShowCircle();
            if (GUILayout.Button("Next page")) { _page++; ShowCircle(); }
            if (GUILayout.Button("Trash sequence")) ShowTrashSequence();
            bool reduced = GUILayout.Toggle(_reduced, "Reduced motion");
            if (reduced != _reduced)
            {
                _reduced = reduced;
                if (_mode == 0) ShowCatalog(); else if (_mode == 1) ShowCircle(); else ShowTrashSequence();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }
    }
}
