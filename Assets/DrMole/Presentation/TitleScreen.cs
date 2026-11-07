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
        GameObject _accessPage;
        GameObject _soundPage;
        TextMeshPro _effects;
        TextMeshPro _ambience;
        PokeButton _mute;
        PokeButton _haptics;
        PokeButton _textSize;
        PokeButton _motion;
        PokeButton _posture;
        PokeButton _reach;
        PokeButton _hints;
        GameObject _confirm;
        PokeButton _load;
        TextMeshPro _savedLabel;
        TextMeshPro _message;
        PokeButton _workbench;
        PokeButton _hand;
        PokeButton _intro;
        PokeButton _names;
        PokeButton _electrons;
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
            screen.BuildAccess();
            screen.BuildSound();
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
            _intro = Row("Water tour", "New Lab starts with Dr. Mole's water tour", 0.009f);
            _intro.Pressed += () => _settings.SetIntro(!IntroOn);
            _names = Row("Name labels", "Names above molecules and atoms", -0.034f);
            _names.Pressed += () => _settings.NameLabels = !_settings.NameLabels;
            _electrons = Row("Electrons", "Electron clouds on every model", -0.077f);
            _electrons.Pressed += () => _settings.ElectronView = !_settings.ElectronView;

            const float soundY = -0.12f;
            _volume = LevelRow(_settingsPage.transform, "Sound", "Volume of all lab sound", soundY, "Settings Volume",
                () => _settings.Volume, v => _settings.Volume = v);

            var back = PokeButton.Create("Settings Back", _settingsPage.transform, new Vector3(-0.16f, -0.165f, -0.01f), ThirdButton, "Back", _ctx.Theme);
            back.Pressed += () => Show(_main);
            var sound = PokeButton.Create("Settings Sound", _settingsPage.transform, new Vector3(0f, -0.165f, -0.01f), ThirdButton, "Sound", _ctx.Theme);
            sound.Pressed += () => Show(_soundPage);
            var access = PokeButton.Create("Settings Access", _settingsPage.transform, new Vector3(0.16f, -0.165f, -0.01f), ThirdButton, "Access", _ctx.Theme);
            access.Pressed += () => Show(_accessPage);
        }

        // F14: separate effects and ambience levels, mute and controller haptics.
        void BuildSound()
        {
            _soundPage = Shapes.Empty("Sound", transform);
            var page = _soundPage.transform;
            Shapes.Label("Heading", page, new Vector3(0, 0.14f, 0), "<b>Sound and feel</b>", 0.16f, Width - 0.04f);
            _effects = LevelRow(page, "Effects", "Joins, breaks, samples and buttons", 0.095f, "Sound Effects",
                () => _settings.EffectsVolume, v => _settings.EffectsVolume = v);
            _ambience = LevelRow(page, "Ambience", "The lab's quiet room tone", 0.052f, "Sound Ambience",
                () => _settings.AmbienceVolume, v => _settings.AmbienceVolume = v);
            _mute = Row(page, "Mute", "Silence all sound; everything is also shown", 0.009f);
            _mute.Pressed += () => _settings.Muted = !_settings.Muted;
            _haptics = Row(page, "Vibration", "Controller pulses on joins and breaks", -0.034f);
            _haptics.Pressed += () => _settings.Haptics = !_settings.Haptics;
            var back = PokeButton.Create("Sound Back", page, new Vector3(0, -0.135f, -0.01f), MainButton, "Back", _ctx.Theme);
            back.Pressed += () => Show(_settingsPage);
        }

        // A level with - and + buttons named prefix + " Down" / " Up"; returns the value label.
        TextMeshPro LevelRow(Transform page, string name, string hint, float y, string prefix, Func<float> get, Action<float> set)
        {
            RowLabel(page, name, hint, y);
            var quieter = PokeButton.Create(prefix + " Down", page, new Vector3(0.07f, y, -0.01f), StepButton, "-", _ctx.Theme);
            quieter.Pressed += () => set(get() - LabSettings.VolumeStep);
            var value = Shapes.Label(name + " Level", page, new Vector3(0.13f, y, 0), "", 0.1f, 0.07f);
            var louder = PokeButton.Create(prefix + " Up", page, new Vector3(0.19f, y, -0.01f), StepButton, "+", _ctx.Theme);
            louder.Pressed += () => set(get() + LabSettings.VolumeStep);
            return value;
        }

        // F15: comfort and access settings, plus F09 hints.
        void BuildAccess()
        {
            _accessPage = Shapes.Empty("Access", transform);
            var page = _accessPage.transform;
            Shapes.Label("Heading", page, new Vector3(0, 0.14f, 0), "<b>Access and comfort</b>", 0.16f, Width - 0.04f);
            _textSize = Row(page, "Text size", "Size of labels, cards and tips", 0.095f);
            _textSize.Pressed += () => _settings.LargeText = !_settings.LargeText;
            _motion = Row(page, "Reduced motion", "Less settling, bobbing and particle motion", 0.052f);
            _motion.Pressed += () => _settings.ReducedMotion = !_settings.ReducedMotion;
            _posture = Row(page, "Posture", "Seated places tools higher and closer to you", 0.009f);
            _posture.Pressed += () => _settings.Seated = !_settings.Seated;
            _reach = Row(page, "Reach", "Short reach brings new tools closer", -0.034f);
            _reach.Pressed += () => _settings.ShortReach = !_settings.ShortReach;
            _hints = Row(page, "Hints", "Dr. Mole's tips for taking, joining and moving", -0.077f);
            _hints.Pressed += () => _settings.Hints = !_settings.Hints;
            var back = PokeButton.Create("Access Back", page, new Vector3(0, -0.135f, -0.01f), MainButton, "Back", _ctx.Theme);
            back.Pressed += () => Show(_settingsPage);
        }

        static readonly Vector2 ThirdButton = new Vector2(0.145f, 0.045f);

        PokeButton Row(string name, string hint, float y) => Row(_settingsPage.transform, name, hint, y);

        PokeButton Row(Transform page, string name, string hint, float y)
        {
            RowLabel(page, name, hint, y);
            return PokeButton.Create("Settings " + name, page, new Vector3(0.13f, y, -0.01f), ValueButton, "", _ctx.Theme);
        }

        void RowLabel(Transform page, string name, string hint, float y)
        {
            var label = Shapes.Label(name, page, new Vector3(-0.09f, y, 0),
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
            _accessPage.SetActive(page == _accessPage);
            _soundPage.SetActive(page == _soundPage);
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
            _electrons.Text = _settings.ElectronView ? "On" : "Off";
            _volume.text = Mathf.RoundToInt(_settings.Volume * 100f) + "%";
            _effects.text = Mathf.RoundToInt(_settings.EffectsVolume * 100f) + "%";
            _ambience.text = Mathf.RoundToInt(_settings.AmbienceVolume * 100f) + "%";
            _mute.Text = _settings.Muted ? "Muted" : "Off";
            _haptics.Text = _settings.Haptics ? "On" : "Off";
            _textSize.Text = _settings.LargeText ? "Large" : "Normal";
            _motion.Text = _settings.ReducedMotion ? "On" : "Off";
            _posture.Text = _settings.Seated ? "Seated" : "Standing";
            _reach.Text = _settings.ShortReach ? "Short" : "Normal";
            _hints.Text = _settings.Hints ? "On" : "Off";
        }
    }
}
