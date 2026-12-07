using System;
using System.Collections.Generic;
using DrMole.Application;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace DrMole.Presentation
{
    // F10 experiment library: one card per investigation with its question, progress and Start/Replay.
    // Opened from the hand menu like the Toolkit panel; a grab bar moves it. Prerequisites only suggest an
    // order, so every card can start, and closing the panel always leaves the open sandbox.
    public sealed class ExperimentLibrary : MonoBehaviour
    {
        const int Columns = 2;
        static readonly Vector2 CardSize = new Vector2(0.21f, 0.085f);
        static readonly Vector2 ButtonSize = new Vector2(0.06f, 0.026f);
        const float Gap = 0.008f;

        LabContext _ctx;
        Toolkit _kit;
        float _height;
        readonly List<Card> _cards = new List<Card>();
        XRGrabInteractable _grab;
        bool _releasePending;

        // Raised with the experiment id when a card's Start/Replay is pressed.
        public event Action<string> StartRequested;

        sealed class Card
        {
            public Experiment Experiment;
            public TextMeshPro Status;
            public GameObject DoneMark;
            public PokeButton Start;
        }

        public static ExperimentLibrary Create(LabContext ctx, Toolkit kit)
        {
            var go = Shapes.Empty("Experiment Library", ctx.LabRoot);
            go.SetActive(false);
            var panel = go.AddComponent<ExperimentLibrary>();
            panel._ctx = ctx;
            panel._kit = kit;

            var experiments = new System.Collections.Generic.List<Experiment>();
            foreach (var experiment in ctx.Content.Experiments)
                if (ctx.Experiments == null || ctx.Experiments.IsSupported(experiment)) experiments.Add(experiment);
            int rows = Mathf.Max(1, Mathf.CeilToInt(experiments.Count / (float)Columns));
            float width = Columns * CardSize.x + (Columns + 1) * Gap;
            float height = rows * CardSize.y + (rows + 1) * Gap;
            panel._height = height;
            VillageUI.Primitive(PrimitiveType.Cube, "Board", go.transform, new Vector3(0, -height / 2f, 0.008f),
                new Vector3(width, height, 0.008f), VillageUI.Wood(ctx.Theme));

            var bar = VillageUI.Primitive(PrimitiveType.Cube, "Title Bar", go.transform, new Vector3(0, 0.02f, 0.006f),
                new Vector3(width, 0.04f, 0.012f), VillageUI.Paper(ctx.Theme), keepCollider: true);
            var title = VillageUI.Label("Title", go.transform, new Vector3(-0.04f, 0.02f, -0.001f),
                "<b>Experiments</b>  <size=70%>grab this bar to move</size>", 0.1f, width - 0.1f, TextAlignmentOptions.MidlineLeft);
            Shapes.Fit(title, new Vector2(width - 0.1f, 0.04f));
            var close = VillageUI.Button("Library Close", go.transform, new Vector3(width / 2f - 0.04f, 0.02f, -0.006f),
                new Vector2(0.06f, 0.028f), "Close", ctx.Theme);
            close.Pressed += panel.Close;

            for (int i = 0; i < experiments.Count; i++)
            {
                int col = i % Columns, row = i / Columns;
                var center = new Vector3(-width / 2f + Gap + CardSize.x / 2f + col * (CardSize.x + Gap),
                    -Gap - CardSize.y / 2f - row * (CardSize.y + Gap), 0);
                panel._cards.Add(panel.BuildCard(go.transform, center, experiments[i]));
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
            ctx.Experiments.Changed += panel.Refresh;
            return panel;
        }

        void OnDestroy()
        {
            if (_ctx?.Experiments != null) _ctx.Experiments.Changed -= Refresh;
        }

        Card BuildCard(Transform parent, Vector3 center, Experiment experiment)
        {
            var root = Shapes.Empty("Card " + experiment.Id, parent, center).transform;
            VillageUI.Primitive(PrimitiveType.Cube, "Back", root, new Vector3(0, 0, 0.002f), new Vector3(CardSize.x, CardSize.y, 0.004f), VillageUI.Paper(_ctx.Theme));
            float textWidth = CardSize.x - 0.03f;
            var name = VillageUI.Label("Name", root, new Vector3(-0.01f, 0.03f, -0.001f), "<b>" + experiment.Title + "</b>", 0.085f,
                textWidth, TextAlignmentOptions.MidlineLeft);
            Shapes.Fit(name, new Vector2(textWidth, 0.02f));
            var question = VillageUI.Label("Question", root, new Vector3(-0.01f, 0.004f, -0.001f), experiment.Question, 0.065f,
                textWidth, TextAlignmentOptions.TopLeft);
            Shapes.Fit(question, new Vector2(textWidth, 0.03f));

            var card = new Card { Experiment = experiment };
            card.Status = VillageUI.Label("Status", root, new Vector3(-0.03f, -0.03f, -0.001f), "", 0.06f,
                CardSize.x - 0.08f, TextAlignmentOptions.MidlineLeft);
            Shapes.Fit(card.Status, new Vector2(CardSize.x - 0.08f, 0.02f));
            // A shape, not only a word or a color, marks finished experiments.
            card.DoneMark = VillageUI.Primitive(PrimitiveType.Sphere, "Done Mark", root,
                new Vector3(CardSize.x / 2f - 0.012f, 0.03f, -0.004f), Vector3.one * 0.012f, VillageUI.Mint(_ctx.Theme));
            card.Start = VillageUI.Button("Start " + experiment.Id, root, new Vector3(CardSize.x / 2f - 0.038f, -0.03f, -0.008f),
                ButtonSize, "Start", _ctx.Theme);
            card.Start.Pressed += () =>
            {
                Close();
                StartRequested?.Invoke(experiment.Id);
            };
            return card;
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
            var runner = _ctx.Experiments;
            foreach (var card in _cards)
            {
                var e = card.Experiment;
                bool done = runner.IsCompleted(e.Id);
                bool current = runner.IsRunning && runner.Current == e;
                card.Start.Text = current ? "Restart" : done ? "Replay" : "Start";
                if (card.DoneMark.activeSelf != done) card.DoneMark.SetActive(done);
                card.Status.text = StatusText(e, done, current, runner);
            }
        }

        string StatusText(Experiment e, bool done, bool current, ExperimentRunner runner)
        {
            var parts = new List<string>();
            if (current) parts.Add("<b>In progress</b>");
            else if (done) parts.Add("<b>Done</b>");
            if (e.Challenge) parts.Add("Challenge");
            if (!done && !current)
                foreach (var pre in e.Prerequisites)
                    if (!runner.IsCompleted(pre))
                    {
                        var before = _ctx.Content.FindExperiment(pre);
                        parts.Add("Suggested after: " + (before != null ? before.Title : pre));
                        break;
                    }
            if (parts.Count == 0) parts.Add($"{e.Objectives.Count} step{(e.Objectives.Count == 1 ? "" : "s")}");
            return "<size=90%>" + string.Join(" · ", parts) + "</size>";
        }

        void Update()
        {
            if (!_releasePending || _grab.isSelected) return;
            _releasePending = false;
            transform.rotation = _kit.FacingUser(transform.position);
        }
    }
}
