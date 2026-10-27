using System;
using TMPro;
using UnityEngine;

namespace DrMole.Presentation
{
    // Start screen: the game's title with New Lab, Load Lab and Settings. It opens in front of the user at
    // launch and from the palm menu's Main menu; the lab stays empty and the palm menu hidden while it is up.
    public sealed class TitleScreen : MonoBehaviour
    {
        public const string GameTitle = "Dr. Mole's Lab";
        const float Width = 0.5f;
        const float Height = 0.38f;
        static readonly Vector2 MainButton = new Vector2(0.2f, 0.045f);
        static readonly Vector2 ValueButton = new Vector2(0.14f, 0.036f);
        static readonly Vector2 StepButton = new Vector2(0.04f, 0.036f);
        const float LoadY = -0.03f;
        const float SavedLabelY = -0.069f;

        LabContext _ctx;
        LabSettings _settings;
        Func<string> _savedLab;
        GameObject _main;
        GameObject _settingsPage;
        GameObject _confirm;
        PokeButton _load;
        TextMeshPro _savedLabel;
        TextMeshPro _message;
        PokeButton _workbench;
        PokeButton _hand;
        PokeButton _intro;
        PokeButton _names;
        TextMeshPro _volume;

        public event Action NewLabChosen;
        public event Action LoadLabChosen;

        public bool IsOpen => gameObject.activeSelf;

        // savedLab describes the saved lab session for the Load Lab button, or returns null when there is none.
        public static TitleScreen Create(LabContext ctx, LabSettings settings, Func<string> savedLab)
        {
            var go = Shapes.Empty("Title Screen", ctx.LabRoot);
            go.SetActive(false);
            var screen = go.AddComponent<TitleScreen>();
            screen._ctx = ctx;
            screen._settings = settings;
            screen._savedLab = savedLab;
            Shapes.Primitive(PrimitiveType.Cube, "Board", go.transform, new Vector3(0, 0, 0.008f), new Vector3(Width, Height, 0.01f), ctx.Theme.enamel);
            Shapes.Primitive(PrimitiveType.Cube, "Top Trim", go.transform, new Vector3(0, Height / 2f, 0.006f), new Vector3(Width + 0.01f, 0.01f, 0.014f), ctx.Theme.trim);
            screen.BuildMain();
            screen.BuildSettings();
            screen.BuildConfirm();
            settings.Changed += screen.Refresh;
            return screen;
        }

        void BuildMain()
        {
            _main = Shapes.Empty("Main", transform);
            Shapes.Label("Title", _main.transform, new Vector3(0, 0.125f, 0), "<b>" + GameTitle + "</b>", 0.32f, Width - 0.04f);
            Shapes.Label("Subtitle", _main.transform, new Vector3(0, 0.08f, 0), "Build molecules with your hands and see what they do.", 0.11f, Width - 0.06f);
            var create = PokeButton.Create("Title New Lab", _main.transform, new Vector3(0, 0.025f, -0.01f), MainButton, "New Lab", _ctx.Theme);
            create.Pressed += OnNewLab;
            _load = PokeButton.Create("Title Load Lab", _main.transform, new Vector3(0, LoadY, -0.01f), MainButton, "Load Lab", _ctx.Theme);
            _load.Pressed += () => LoadLabChosen?.Invoke();
            _savedLabel = Shapes.Label("Saved Lab", _main.transform, new Vector3(0, SavedLabelY, 0), "", 0.085f, Width - 0.06f);
            var settings = PokeButton.Create("Title Settings", _main.transform, new Vector3(0, -0.115f, -0.01f), MainButton, "Settings", _ctx.Theme);
            settings.Pressed += () => Show(_settingsPage);
            _message = Shapes.Label("Message", transform, new Vector3(0, -0.162f, 0), "", 0.09f, Width - 0.06f);
        }

        void BuildSettings()
        {
            _settingsPage = Shapes.Empty("Settings", transform);
            Shapes.Label("Heading", _settingsPage.transform, new Vector3(0, 0.14f, 0), "<b>Settings</b>", 0.16f, Width - 0.04f);
            _workbench = Row("Workbench", "Start labs with the workbench", 0.095f);
            _workbench.Pressed += () => _settings.Workbench = !_settings.Workbench;
            _hand = Row("Menu hand", "Palm that opens the lab menu", 0.052f);
            _hand.Pressed += () => _settings.LeftHanded = !_settings.LeftHanded;
            _intro = Row("Guided intro", "Dr. Mole walks you through New Lab", 0.009f);
            _intro.Pressed += () => _settings.SetIntro(!IntroOn);
            _names = Row("Name labels", "Names above molecules and atoms", -0.034f);
            _names.Pressed += () => _settings.NameLabels = !_settings.NameLabels;

            const float soundY = -0.077f;
            RowLabel("Sound", "Volume of lab sounds", soundY);
            var quieter = PokeButton.Create("Settings Volume Down", _settingsPage.transform, new Vector3(0.07f, soundY, -0.01f), StepButton, "-", _ctx.Theme);
            quieter.Pressed += () => _settings.Volume -= LabSettings.VolumeStep;
            _volume = Shapes.Label("Volume", _settingsPage.transform, new Vector3(0.13f, soundY, 0), "", 0.1f, 0.07f);
            var louder = PokeButton.Create("Settings Volume Up", _settingsPage.transform, new Vector3(0.19f, soundY, -0.01f), StepButton, "+", _ctx.Theme);
            louder.Pressed += () => _settings.Volume += LabSettings.VolumeStep;

            var back = PokeButton.Create("Settings Back", _settingsPage.transform, new Vector3(0, -0.135f, -0.01f), MainButton, "Back", _ctx.Theme);
            back.Pressed += () => Show(_main);
        }

        PokeButton Row(string name, string hint, float y)
        {
            RowLabel(name, hint, y);
            return PokeButton.Create("Settings " + name, _settingsPage.transform, new Vector3(0.13f, y, -0.01f), ValueButton, "", _ctx.Theme);
        }

        void RowLabel(string name, string hint, float y)
        {
            var label = Shapes.Label(name, _settingsPage.transform, new Vector3(-0.09f, y, 0),
                $"<b>{name}</b>\n<size=75%>{hint}</size>", 0.115f, 0.26f, TextAlignmentOptions.MidlineLeft);
            label.rectTransform.sizeDelta = new Vector2(0.26f, 0.05f);
        }

        void BuildConfirm()
        {
            _confirm = Shapes.Empty("Confirm New Lab", transform);
            Shapes.Label("Question", _confirm.transform, new Vector3(0, 0.08f, 0),
                "<b>Start a new lab?</b>\n<size=75%>Your saved lab will be replaced once you start working in the new one.</size>", 0.15f, Width - 0.08f);
            var start = PokeButton.Create("Confirm Start New", _confirm.transform, new Vector3(0, -0.01f, -0.01f), MainButton, "Start new lab", _ctx.Theme);
            start.Pressed += () => NewLabChosen?.Invoke();
            var cancel = PokeButton.Create("Confirm Cancel", _confirm.transform, new Vector3(0, -0.07f, -0.01f), MainButton, "Cancel", _ctx.Theme);
            cancel.Pressed += () => Show(_main);
        }

        bool IntroOn => _settings.Intro(_ctx.Discoveries != null && _ctx.Discoveries.IntroCompleted);

        void OnNewLab()
        {
            if (_savedLab() != null) Show(_confirm);
            else NewLabChosen?.Invoke();
        }

        // Opens on the main page, in front of the user a little below eye level.
        public void Open(string message = null)
        {
            PlaceInFront();
            gameObject.SetActive(true);
            Show(_main);
            SetMessage(message);
        }

        public void Close() => gameObject.SetActive(false);

        public void SetMessage(string text) => _message.text = text ?? "";

        public void PlaceInFront()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            forward.Normalize();
            transform.SetPositionAndRotation(cam.transform.position + forward * 0.55f + Vector3.down * 0.08f,
                Quaternion.LookRotation(forward, Vector3.up));
        }

        void Show(GameObject page)
        {
            _main.SetActive(page == _main);
            _settingsPage.SetActive(page == _settingsPage);
            _confirm.SetActive(page == _confirm);
            if (page != _main) SetMessage(null);
            Refresh();
        }

        void Refresh()
        {
            var saved = _savedLab();
            _load.gameObject.SetActive(saved != null);
            _savedLabel.text = saved ?? "No saved lab yet";
            // Without a save the note takes the Load Lab button's place.
            _savedLabel.transform.localPosition = new Vector3(0, saved != null ? SavedLabelY : LoadY, 0);
            _workbench.Text = _settings.Workbench ? "On" : "Off";
            _hand.Text = _settings.LeftHanded ? "Right palm" : "Left palm";
            _intro.Text = IntroOn ? "On" : "Off";
            _names.Text = _settings.NameLabels ? "On" : "Off";
            _volume.text = Mathf.RoundToInt(_settings.Volume * 100f) + "%";
        }
    }
}
