using System;
using DrMole.Application;
using TMPro;
using UnityEngine;

namespace DrMole.Presentation
{
    // Start screen: the game's title with New Lab, Load Lab and Settings. It opens in front of the user at
    // launch and from the hand menu's Main menu; the lab stays empty and the hand menu hidden while it is up.
    public sealed class TitleScreen : MonoBehaviour
    {
        public const string GameTitle = "Dr. Mole's Lab";
        const float Width = 0.5f;
        const float Height = 0.38f;
        static readonly Vector2 MainButton = new Vector2(0.2f, 0.045f);
        static readonly Vector2 ValueButton = new Vector2(0.14f, 0.031f);
        static readonly Vector2 StepButton = new Vector2(0.04f, 0.031f);
        const float LoadY = -0.03f;
        const float SavedLabelY = -0.069f;

        LabContext _ctx;
        LabSettings _settings;
        Func<string> _savedLab;
        GameObject _main;
        GameObject _settingsPage;
        GameObject _accessPage;
        GameObject _soundPage;
        GameObject _logPage;
        PokeButton _logButton;
        TextMeshPro _logSummary;
        readonly TextMeshPro[] _logEntries = new TextMeshPro[LogPerPage];
        TextMeshPro _logPageLabel;
        int _logPageIndex;
        const int LogPerPage = 12;
        GameObject _aboutPage;
        TextMeshPro _aboutBody;
        TextMeshPro _aboutPageLabel;
        GameObject _aboutPaging;
        string _aboutTab = "Help";
        int _sourcePage;
        const int SourcesPerPage = 7;
        DrMole.Content.CreditsData _credits;
        string _creditsProblem;
        TextMeshPro _effects;
        TextMeshPro _voice;
        TextMeshPro _ambience;
        TextMeshPro _music;
        PokeButton _mute;
        PokeButton _haptics;
        PokeButton _celebrations;
        PokeButton _textSize;
        PokeButton _motion;
        PokeButton _posture;
        PokeButton _reach;
        PokeButton _hints;
        PokeButton _surroundings;
        TextMeshPro _workHeight;
        GameObject _roomPage;
        PokeButton _captions;
        PokeButton _occlusion;
        PokeButton _rememberSpot;
        TextMeshPro _spotStatus;
        GameObject _confirm;
        GameObject _naming;
        GameObject _mode;
        PokeKeyboard _nameKeyboard;
        TextMeshPro _modeName;
        string _pendingName;
        PokeButton _load;
        TextMeshPro _savedLabel;
        TextMeshPro _message;
        PokeButton _workbench;
        PokeButton _hand;
        PokeButton _names;
        PokeButton _electrons;
        PokeButton _titleLanguage;
        PokeButton _languageRow;
        TextMeshPro _volume;

        public event Action<string, bool> NewLabChosen;
        public event Action LoadLabChosen;
        // F17: Room and view > Forget saved spot.
        public event Action ForgetSpotChosen;
        // F17: one line about the lab's saved place in the room (set by the lab; empty when not known).
        public Func<string> SpotStatus;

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
            VillageUI.Primitive(PrimitiveType.Cube, "Wooden frame", go.transform, new Vector3(0, -.002f, .013f),
                new Vector3(Width + .012f, Height + .012f, .014f), VillageUI.Wood(ctx.Theme));
            VillageUI.Primitive(PrimitiveType.Cube, "Board", go.transform, new Vector3(0, 0, 0.008f), new Vector3(Width, Height, 0.01f), VillageUI.Paper(ctx.Theme));
            VillageUI.Primitive(PrimitiveType.Cube, "Top Trim", go.transform, new Vector3(0, Height / 2f, 0.006f), new Vector3(Width + 0.01f, 0.01f, 0.014f), VillageUI.Wood(ctx.Theme));
            screen.BuildMain();
            screen.BuildSettings();
            screen.BuildAccess();
            screen.BuildRoom();
            screen.BuildSound();
            screen.BuildLog();
            screen.BuildAbout();
            screen.BuildConfirm();
            screen.BuildNewLab();
            settings.Changed += screen.Refresh;
            return screen;
        }

        void BuildMain()
        {
            _main = Shapes.Empty("Main", transform);
            // Chinese glyphs stand taller than Latin at the same size; the box holds either at Normal.
            Shapes.Fit(VillageUI.Label("Title", _main.transform, new Vector3(0, 0.122f, 0), "<b>" + GameTitle + "</b>", 0.32f, Width - 0.04f),
                new Vector2(Width - 0.04f, 0.05f));
            Shapes.Fit(VillageUI.Label("Subtitle", _main.transform, new Vector3(0, 0.08f, 0), "Build molecules with your hands and see what they do.", 0.11f, Width - 0.06f),
                new Vector2(Width - 0.06f, 0.03f));
            var create = VillageUI.Button("Title New Lab", _main.transform, new Vector3(0, 0.025f, -0.01f), MainButton, "New Lab", _ctx.Theme);
            create.Pressed += OnNewLab;
            _load = VillageUI.Button("Title Load Lab", _main.transform, new Vector3(0, LoadY, -0.01f), MainButton, "Load Lab", _ctx.Theme);
            _load.Pressed += () => LoadLabChosen?.Invoke();
            _savedLabel = Shapes.Fit(VillageUI.Label("Saved Lab", _main.transform, new Vector3(0, SavedLabelY, 0), "", 0.085f, Width - 0.06f),
                new Vector2(Width - 0.06f, 0.022f));
            LabText.Attach(_savedLabel, translate: false);
            _savedLabel.richText = false;
            var settings = VillageUI.Button("Title Settings", _main.transform, new Vector3(-0.16f, -0.115f, -0.01f), ThirdButton, "Settings", _ctx.Theme);
            settings.Pressed += () => Show(_settingsPage);
            var about = VillageUI.Button("Title About", _main.transform, new Vector3(0.16f, -0.115f, -0.01f), ThirdButton, "Help and about", _ctx.Theme);
            about.Pressed += () => OpenAbout("Help");
            _logButton = VillageUI.Button("Title Compound Log", _main.transform, new Vector3(0f, -0.115f, -0.01f), ThirdButton, "Compound log", _ctx.Theme);
            _logButton.Pressed += () =>
            {
                _logPageIndex = 0;
                Show(_logPage);
            };
            _message = Shapes.Fit(VillageUI.Label("Message", transform, new Vector3(0, -0.162f, 0), "", 0.09f, Width - 0.06f),
                new Vector2(Width - 0.06f, 0.04f));
            // Interface language, in the top corner of the start screen and named in both languages, so it can be
            // found by someone who reads only one of them.
            _titleLanguage = VillageUI.Button("Title Language", _main.transform, new Vector3(-0.178f, 0.163f, -0.01f),
                new Vector2(0.12f, 0.026f), "", _ctx.Theme);
            _titleLanguage.Pressed += NextLanguage;
        }

        public string LanguageText => _titleLanguage.Text;

        void NextLanguage()
        {
            int next = (Array.IndexOf(LabText.Languages, _settings.ActiveLanguage) + 1) % LabText.Languages.Length;
            _settings.Language = LabText.Languages[next];
        }

        // Each language by its own name, so it reads the same in every language.
        static string LanguageName(string language) => language == LabText.ChineseSimplified ? "简体中文" : "English";

        void BuildSettings()
        {
            _settingsPage = Shapes.Empty("Settings", transform);
            Heading(_settingsPage.transform, "<b>Settings</b>", 0.14f);
            // F20 language (also on the start screen) and F15 text size come first.
            _languageRow = Row("Language", "Menus, tips and chemistry text", RowY(0));
            _languageRow.Pressed += NextLanguage;
            _textSize = Row("Text size", "Size of labels, cards and tips", RowY(1));
            _textSize.Pressed += () => _settings.TextSize = (_settings.TextSize + 1) % LabSettings.TextScales.Length;
            _workbench = Row("Workbench", "Start labs with the workbench", RowY(2));
            _workbench.Pressed += () => _settings.Workbench = !_settings.Workbench;
            _hand = Row("Menu hand", "Hand that opens the lab menu", RowY(3));
            _hand.Pressed += () => _settings.LeftHanded = !_settings.LeftHanded;
            _names = Row("Name labels", "Names above molecules and atoms", RowY(4));
            _names.Pressed += () => _settings.NameLabels = !_settings.NameLabels;
            _electrons = Row("Electrons", "Electron clouds on every model", RowY(5));
            _electrons.Pressed += () => _settings.ElectronView = !_settings.ElectronView;

            var back = VillageUI.Button("Settings Back", _settingsPage.transform, new Vector3(-0.16f, FooterY, -0.01f), FooterButton, "Back", _ctx.Theme);
            back.Pressed += () => Show(_main);
            var sound = VillageUI.Button("Settings Sound", _settingsPage.transform, new Vector3(0f, FooterY, -0.01f), FooterButton, "Sound", _ctx.Theme);
            sound.Pressed += () => Show(_soundPage);
            var access = VillageUI.Button("Settings Access", _settingsPage.transform, new Vector3(0.16f, FooterY, -0.01f), FooterButton, "Access", _ctx.Theme);
            access.Pressed += () => Show(_accessPage);
        }

        // F14: separate effects, ambience, music and voice levels, mute and the new-compound chime. Vibration is on
        // the Access page so this page keeps seven rows.
        void BuildSound()
        {
            _soundPage = Shapes.Empty("Sound", transform);
            var page = _soundPage.transform;
            Heading(page, "<b>Sound and feel</b>", 0.14f);
            _volume = LevelRow(page, "Volume", "Volume of all lab sound", RowY(0), "Settings Volume",
                () => _settings.Volume, v => _settings.Volume = v);
            _effects = LevelRow(page, "Effects", "Joins, breaks, samples and buttons", RowY(1), "Sound Effects",
                () => _settings.EffectsVolume, v => _settings.EffectsVolume = v);
            _ambience = LevelRow(page, "Ambience", "The lab's quiet room tone", RowY(2), "Sound Ambience",
                () => _settings.AmbienceVolume, v => _settings.AmbienceVolume = v);
            _music = LevelRow(page, "Music", "Gentle background music", RowY(3), "Sound Music",
                () => _settings.MusicVolume, v => _settings.MusicVolume = v);
            _mute = Row(page, "Mute", "Silence all sound; everything is also shown", RowY(4));
            _mute.Pressed += () => _settings.Muted = !_settings.Muted;
            _celebrations = Row(page, "New compounds", "A chime the first time you build each one", RowY(5));
            _celebrations.Pressed += () => _settings.Celebrations = !_settings.Celebrations;
            _voice = LevelRow(page, "Voice", "Dr. Mole's speaking sounds", RowY(6), "Sound Voice",
                () => _settings.VoiceVolume, v => _settings.VoiceVolume = v);
            var back = VillageUI.Button("Sound Back", page, new Vector3(0, FooterY, -0.01f), new Vector2(MainButton.x, FooterButton.y), "Back", _ctx.Theme);
            back.Pressed += () => Show(_settingsPage);
        }

        // A level with - and + buttons named prefix + " Down" / " Up"; returns the value label.
        TextMeshPro LevelRow(Transform page, string name, string hint, float y, string prefix, Func<float> get, Action<float> set,
            float step = LabSettings.VolumeStep)
        {
            RowLabel(page, name, hint, y);
            var quieter = VillageUI.Button(prefix + " Down", page, new Vector3(0.07f, y, -0.01f), StepButton, "-", _ctx.Theme);
            quieter.Pressed += () => set(get() - step);
            var value = Shapes.Fit(VillageUI.Label(name + " Level", page, new Vector3(0.13f, y, 0), "", 0.1f, 0.07f), new Vector2(0.07f, 0.03f));
            var louder = VillageUI.Button(prefix + " Up", page, new Vector3(0.19f, y, -0.01f), StepButton, "+", _ctx.Theme);
            louder.Pressed += () => set(get() + step);
            return value;
        }

        // F15: comfort and access settings, plus F09 hints.
        void BuildAccess()
        {
            _accessPage = Shapes.Empty("Access", transform);
            var page = _accessPage.transform;
            Heading(page, "<b>Access and comfort</b>", 0.14f);
            _motion = Row(page, "Reduced motion", "Less settling, bobbing and particle motion", RowY(0));
            _motion.Pressed += () => _settings.ReducedMotion = !_settings.ReducedMotion;
            _posture = Row(page, "Posture", "Seated places tools higher and closer to you", RowY(1));
            _posture.Pressed += () => _settings.Seated = !_settings.Seated;
            _reach = Row(page, "Reach", "Short reach brings new tools closer", RowY(2));
            _reach.Pressed += () => _settings.ShortReach = !_settings.ShortReach;
            _hints = Row(page, "Hints", "Silent pointers to tools in Sandbox", RowY(3));
            _hints.Pressed += () => _settings.Hints = !_settings.Hints;
            _surroundings = Row(page, "Surroundings", "Your room (passthrough) or Dr. Mole's virtual lab", RowY(4));
            _surroundings.Pressed += () => _settings.VirtualLab = !_settings.VirtualLab;
            _workHeight = LevelRow(page, "Work height", "Raise or lower the lab around you", RowY(5), "Access Height",
                () => _settings.WorkHeight, v => _settings.WorkHeight = v, LabSettings.WorkHeightStep);
            _haptics = Row(page, "Vibration", "Controller pulses on joins and breaks", RowY(6));
            _haptics.Pressed += () => _settings.Haptics = !_settings.Haptics;
            var back = VillageUI.Button("Access Back", page, new Vector3(-0.11f, FooterY, -0.01f), new Vector2(0.2f, FooterButton.y), "Back", _ctx.Theme);
            back.Pressed += () => Show(_settingsPage);
            var room = VillageUI.Button("Access Room", page, new Vector3(0.11f, FooterY, -0.01f), new Vector2(0.2f, FooterButton.y), "Room and view", _ctx.Theme);
            room.Pressed += () => Show(_roomPage);
        }

        // F15 caption size and F17 room integration: depth occlusion and the lab's saved spot in the room.
        void BuildRoom()
        {
            _roomPage = Shapes.Empty("Room", transform);
            var page = _roomPage.transform;
            Heading(page, "<b>Room and view</b>", 0.14f);
            _captions = Row(page, "Captions", "Size of Dr. Mole's tips and lab status", 0.095f);
            _captions.Pressed += () => _settings.CaptionSize = (_settings.CaptionSize + 1) % LabSettings.CaptionScales.Length;
            _occlusion = Row(page, "Real things in front", "Your hands and furniture hide models behind them (room view)", 0.052f);
            _occlusion.Pressed += () => _settings.Occlusion = !_settings.Occlusion;
            _rememberSpot = Row(page, "Remember spot", "Load Lab puts the lab back where it was in this room", 0.009f);
            _rememberSpot.Pressed += () => _settings.RememberSpot = !_settings.RememberSpot;
            var forget = Row(page, "Forget spot", "Erase the lab's saved place in this room", -0.034f);
            forget.Text = "Forget";
            forget.Pressed += () =>
            {
                ForgetSpotChosen?.Invoke();
                Refresh();
            };
            _spotStatus = Shapes.Fit(VillageUI.Label("Spot Status", page, new Vector3(0, -0.085f, 0), "", 0.085f, Width - 0.06f),
                new Vector2(Width - 0.06f, 0.045f));
            var back = VillageUI.Button("Room Back", page, new Vector3(0, -0.14f, -0.01f), MainButton, "Back", _ctx.Theme);
            back.Pressed += () => Show(_accessPage);
        }

        public void OpenRoom() => Show(_roomPage);
        public string SpotText => _spotStatus.text;
        public void RefreshSpot() => _spotStatus.text = SpotStatus?.Invoke() ?? "";

        static readonly Vector2 ThirdButton = new Vector2(0.145f, 0.045f);
        // Settings pages: up to seven rows under the heading, then a row of page buttons.
        static readonly Vector2 FooterButton = new Vector2(0.145f, 0.032f);
        const float FooterY = -0.162f;
        static float RowY(int row) => 0.1f - row * 0.037f;

        // F18 help, privacy, software credits and chemistry sources, all readable without a network.
        const string HelpText =
            "<b>Take an atom:</b> pinch a bright tile on the periodic table and pull. With a controller, point and hold grip.\n" +
            "<b>Join:</b> hold one model and bring an atom near another; dashed lines show a fit. Let go to bond.\n" +
            "<b>Take apart:</b> rest a model on the cradle, then pull one atom away until its bond turns red, and let go.\n" +
            "<b>Lab menu:</b> turn the back of your menu hand toward you, like checking a watch (or poke Menu on the guide panel), for Toolkit, Undo, Redo and more. It ignores a hand that is holding something.\n" +
            "<b>Tools:</b> the sample chamber makes samples and shows their supported conditions. The Why Lens explains shape and polarity. " +
            "Compare structures on the stand or rearrange atoms at the reaction station. Save and browse discoveries from the lab menu.\n" +
            "<b>Controllers:</b> point at a button and pull the trigger to press it; grip grabs; the menu button opens the lab menu; the thumbstick turns a held model.";

        const string PrivacyText =
            "Dr. Mole's Lab has no account and sends nothing over the internet; release builds do not ask for network access.\n" +
            "Your discoveries, compound log, saved lab and settings stay in the app's private storage on this headset. " +
            "Uninstalling the app deletes them.\n" +
            "Hand tracking, passthrough, room depth and (on PICO) table detection come from the headset for live interaction only. " +
            "The lab does not record or keep camera images, hand data or room data. With Remember spot on, the headset keeps one " +
            "anchor for the lab's place in your room; Settings, Access, Room and view, Forget spot erases it.";

        void BuildAbout()
        {
            _aboutPage = Shapes.Empty("About", transform);
            var page = _aboutPage.transform;
            string[] tabs = { "Help", "Privacy", "Credits", "Sources" };
            for (int i = 0; i < tabs.Length; i++)
            {
                var tab = tabs[i];
                var button = VillageUI.Button("About " + tab, page, new Vector3(-0.165f + i * 0.11f, 0.15f, -0.01f), new Vector2(0.1f, 0.036f), tab, _ctx.Theme);
                button.Pressed += () => OpenAbout(tab);
            }
            _aboutBody = VillageUI.Label("Body", page, new Vector3(0, 0.0f, 0), "", 0.11f, Width - 0.05f, TextAlignmentOptions.TopLeft);
            Shapes.Fit(_aboutBody, new Vector2(Width - 0.05f, 0.24f));
            _aboutBody.transform.localPosition = new Vector3(0, 0.005f, 0);

            _aboutPaging = Shapes.Empty("Paging", page);
            var previous = VillageUI.Button("About Previous", _aboutPaging.transform, new Vector3(-0.17f, -0.155f, -0.01f), StepButton, "<", _ctx.Theme);
            previous.Pressed += () => TurnSourcePage(-1);
            _aboutPageLabel = Shapes.Fit(VillageUI.Label("Page", _aboutPaging.transform, new Vector3(-0.1f, -0.155f, 0), "", 0.08f, 0.08f),
                new Vector2(0.08f, 0.025f));
            var next = VillageUI.Button("About Next", _aboutPaging.transform, new Vector3(-0.03f, -0.155f, -0.01f), StepButton, ">", _ctx.Theme);
            next.Pressed += () => TurnSourcePage(1);
            var back = VillageUI.Button("About Back", page, new Vector3(0.12f, -0.155f, -0.01f), new Vector2(0.15f, 0.04f), "Back", _ctx.Theme);
            back.Pressed += () => Show(_main);
            try { _credits = DrMole.Content.CreditsData.LoadBundled(); }
            catch (DrMole.Content.ContentException e) { _creditsProblem = e.Message; }
        }

        public string AboutText => _aboutBody.text;

        public void OpenAbout(string tab)
        {
            _aboutTab = tab;
            _sourcePage = 0;
            Show(_aboutPage);
        }

        int SourcePages => _credits == null ? 1 : Mathf.Max(1, (_credits.sources.Length + SourcesPerPage - 1) / SourcesPerPage);

        public void TurnSourcePage(int delta)
        {
            _sourcePage = Mathf.Clamp(_sourcePage + delta, 0, SourcePages - 1);
            Refresh();
        }

        void RefreshAbout()
        {
            _aboutPaging.SetActive(_aboutTab == "Sources");
            switch (_aboutTab)
            {
                case "Privacy": _aboutBody.text = PrivacyText; return;
                case "Credits": _aboutBody.text = CreditsText(); return;
                case "Sources": _aboutBody.text = SourcesText(); return;
                default: _aboutBody.text = HelpText; return;
            }
        }

        string CreditsText()
        {
            if (_credits == null) return "Credits could not be loaded. " + _creditsProblem;
            var text = new System.Text.StringBuilder("<b>" + GameTitle + "</b>\n" + _credits.art + "\n\n<b>Software</b>\n");
            foreach (var s in _credits.software)
                text.Append($"{s.name}. {s.by.TrimEnd('.')}. <size=80%>{s.license}{(string.IsNullOrEmpty(s.target) ? "" : " (" + s.target + " build only)")}</size>\n");
            text.Append("\n<size=85%>Chemistry facts and parameters were checked against the public references under Sources.</size>");
            return text.ToString();
        }

        string SourcesText()
        {
            if (_credits == null) return "Sources could not be loaded. " + _creditsProblem;
            _aboutPageLabel.text = $"{_sourcePage + 1}/{SourcePages}";
            var text = new System.Text.StringBuilder($"<b>Sources</b> <size=80%>({_credits.sources.Length})</size>\n");
            for (int i = _sourcePage * SourcesPerPage; i < Mathf.Min(_credits.sources.Length, (_sourcePage + 1) * SourcesPerPage); i++)
            {
                var s = _credits.sources[i];
                var title = s.title.Length > 110 ? s.title.Substring(0, 107) + "..." : s.title;
                text.Append($"<size=85%><b>{s.id}</b> {title} <color=#536348>{Host(s.url)}</color></size>\n");
            }
            return text.ToString();
        }

        static string Host(string url)
        {
            if (!System.Uri.TryCreate(url ?? "", System.UriKind.Absolute, out var uri)) return "";
            return uri.Host.StartsWith("www.") ? uri.Host.Substring(4) : uri.Host;
        }

        // F12: what the user has built so far, without blocking anything. Found compounds show their names; the rest
        // show only a formula to aim for. Twelve per page, in catalog order.
        void BuildLog()
        {
            _logPage = Shapes.Empty("Compound Log", transform);
            var page = _logPage.transform;
            Heading(page, "<b>Compound log</b>", 0.15f);
            _logSummary = Shapes.Fit(VillageUI.Label("Summary", page, new Vector3(0, 0.118f, 0), "", 0.09f, Width - 0.06f),
                new Vector2(Width - 0.06f, 0.02f));
            for (int i = 0; i < LogPerPage; i++)
            {
                float x = i < LogPerPage / 2 ? -0.115f : 0.115f;
                float y = 0.08f - (i % (LogPerPage / 2)) * 0.032f;
                _logEntries[i] = VillageUI.Label("Entry " + i, page, new Vector3(x, y, 0), "", 0.085f, 0.22f, TextAlignmentOptions.MidlineLeft);
                Shapes.Fit(_logEntries[i], new Vector2(0.22f, 0.03f));
            }
            var previous = VillageUI.Button("Log Previous", page, new Vector3(-0.17f, -0.135f, -0.01f), StepButton, "<", _ctx.Theme);
            previous.Pressed += () => TurnLogPage(-1);
            _logPageLabel = Shapes.Fit(VillageUI.Label("Page", page, new Vector3(-0.1f, -0.135f, 0), "", 0.08f, 0.08f), new Vector2(0.08f, 0.025f));
            var next = VillageUI.Button("Log Next", page, new Vector3(-0.03f, -0.135f, -0.01f), StepButton, ">", _ctx.Theme);
            next.Pressed += () => TurnLogPage(1);
            var back = VillageUI.Button("Log Back", page, new Vector3(0.12f, -0.135f, -0.01f), new Vector2(0.15f, 0.045f), "Back", _ctx.Theme);
            back.Pressed += () => Show(_main);
        }

        int LogPages => Mathf.Max(1, (_ctx.Content.Catalog.Compounds.Count + LogPerPage - 1) / LogPerPage);

        public void TurnLogPage(int delta)
        {
            _logPageIndex = Mathf.Clamp(_logPageIndex + delta, 0, LogPages - 1);
            Refresh();
        }

        public string LogSummary => _logSummary.text;

        void RefreshLog()
        {
            var compounds = _ctx.Content.Catalog.Compounds;
            var discoveries = _ctx.Discoveries;
            int found = 0;
            foreach (var c in compounds) if (discoveries != null && discoveries.IsFound(c.Id)) found++;
            int saved = discoveries?.Entries.Count ?? 0;
            _logButton.Text = $"Compound log\n<size=70%>{found} of {compounds.Count}</size>";
            _logSummary.text = $"{found} of {compounds.Count} compounds built · {saved} {(saved == 1 ? "discovery" : "discoveries")} saved";
            for (int i = 0; i < LogPerPage; i++)
            {
                int index = _logPageIndex * LogPerPage + i;
                if (index >= compounds.Count) { _logEntries[i].text = ""; continue; }
                var compound = compounds[index];
                var formula = new DrMole.Domain.ModelSnapshot(compound.Graph.Atoms, compound.Graph.Bonds).Formula();
                _logEntries[i].text = discoveries != null && discoveries.IsFound(compound.Id)
                    ? $"<b>{compound.DisplayName}</b> <size=80%>{formula}</size>"
                    : $"<color=#536348>Not yet built</color> <size=80%>{formula}</size>";
            }
            _logPageLabel.text = $"{_logPageIndex + 1}/{LogPages}";
        }

        PokeButton Row(string name, string hint, float y) => Row(_settingsPage.transform, name, hint, y);

        // A page heading, kept above the first row at any text size.
        void Heading(Transform page, string text, float y) =>
            Shapes.Fit(VillageUI.Label("Heading", page, new Vector3(0, y, 0), text, 0.16f, Width - 0.04f), new Vector2(Width - 0.04f, 0.03f));

        PokeButton Row(Transform page, string name, string hint, float y)
        {
            RowLabel(page, name, hint, y);
            return VillageUI.Button("Settings " + name, page, new Vector3(0.13f, y, -0.01f), ValueButton, "", _ctx.Theme);
        }

        void RowLabel(Transform page, string name, string hint, float y)
        {
            var label = VillageUI.Label(name, page, new Vector3(-0.09f, y, 0),
                $"<b>{name}</b>\n<size=75%>{hint}</size>", 0.115f, 0.26f, TextAlignmentOptions.MidlineLeft);
            // Rows sit 0.037 apart; the name and hint keep to their own row at any text size, close together so each
            // hint reads with its own name.
            label.lineSpacing = -18f;
            Shapes.Fit(label, new Vector2(0.26f, 0.033f));
        }

        void BuildConfirm()
        {
            _confirm = Shapes.Empty("Confirm New Lab", transform);
            Shapes.Fit(VillageUI.Label("Question", _confirm.transform, new Vector3(0, 0.08f, 0),
                "<b>Start a new lab?</b>\n<size=75%>Your saved lab will be replaced once you start working in the new one.</size>", 0.15f, Width - 0.08f),
                new Vector2(Width - 0.08f, 0.08f));
            var start = VillageUI.Button("Confirm Start New", _confirm.transform, new Vector3(0, -0.01f, -0.01f), MainButton, "Start new lab", _ctx.Theme);
            start.Pressed += OpenNaming;
            var cancel = VillageUI.Button("Confirm Cancel", _confirm.transform, new Vector3(0, -0.07f, -0.01f), MainButton, "Cancel", _ctx.Theme);
            cancel.Pressed += () => Show(_main);
        }

        void BuildNewLab()
        {
            _naming = Shapes.Empty("Name New Lab", transform);
            _mode = Shapes.Empty("New Lab Mode", transform);
            _modeName = Shapes.Fit(VillageUI.Label("Lab Name", _mode.transform, new Vector3(0, 0.125f, 0),
                "", 0.19f, Width - 0.06f), new Vector2(Width - 0.06f, 0.04f));
            LabText.Attach(_modeName, translate: false);
            _modeName.richText = false;
            var tutorial = VillageUI.Button("New Lab Tutorial", _mode.transform, new Vector3(0, 0.060f, -0.01f),
                MainButton, "Tutorial", _ctx.Theme);
            tutorial.Pressed += () => NewLabChosen?.Invoke(_pendingName, true);
            Shapes.Fit(VillageUI.Label("Tutorial Description", _mode.transform, new Vector3(0, 0.021f, 0),
                "Learn the lab with Dr. Mole.", 0.09f, Width - 0.06f), new Vector2(Width - 0.06f, 0.026f));
            var sandbox = VillageUI.Button("New Lab Sandbox", _mode.transform, new Vector3(0, -0.027f, -0.01f),
                MainButton, "Sandbox", _ctx.Theme);
            sandbox.Pressed += () => NewLabChosen?.Invoke(_pendingName, false);
            Shapes.Fit(VillageUI.Label("Sandbox Description", _mode.transform, new Vector3(0, -0.066f, 0),
                "Explore on your own.", 0.09f, Width - 0.06f), new Vector2(Width - 0.06f, 0.026f));
            var back = VillageUI.Button("New Lab Back", _mode.transform, new Vector3(0, -0.134f, -0.01f),
                new Vector2(0.12f, 0.036f), "Back", _ctx.Theme);
            back.Pressed += OpenNaming;
        }

        void OpenNaming()
        {
            Show(_naming);
            if (_nameKeyboard == null)
                _nameKeyboard = PokeKeyboard.Create(_ctx, _naming.transform, new Vector3(0, 0.025f, -0.02f));
            _nameKeyboard.Open("Name your lab", _pendingName, LabSessionRecord.MaxNameLength, name =>
            {
                _pendingName = name.Trim();
                if (_pendingName.Length == 0)
                {
                    OpenNaming();
                    SetMessage("Enter a name to continue.");
                    return;
                }
                _modeName.text = _pendingName;
                Show(_mode);
            }, () => Show(_main));
        }

        void OnNewLab()
        {
            _pendingName = "";
            if (_savedLab() != null) Show(_confirm);
            else OpenNaming();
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

        // The head pose can still be settling (or the runtime can recenter) when the start screen opens, which
        // left it off to the side and far away. Until the user has looked at it for a moment it follows the head;
        // after that it only comes back if it ends up well out of view or out of reach.
        const float FollowAngle = 40f, FollowMin = 0.3f, FollowMax = 1.0f, SettleSeconds = 1.5f;
        float _seenFor;

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var toPanel = transform.position - cam.transform.position;
            var flat = Vector3.ProjectOnPlane(toPanel, Vector3.up);
            var forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            bool lost = flat.sqrMagnitude < 1e-6f || forward.sqrMagnitude < 1e-6f || Vector3.Angle(flat, forward) > FollowAngle
                        || toPanel.magnitude < FollowMin || toPanel.magnitude > FollowMax;
            if (_seenFor < SettleSeconds)
            {
                PlaceInFront();
                if (!lost) _seenFor += Time.unscaledDeltaTime;
                return;
            }
            if (lost) PlaceInFront();
        }

        void OnEnable() => _seenFor = 0f;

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
            if (page != null && !page.activeSelf && gameObject.activeInHierarchy)
                LabAudio.Play(SoundCue.PageTurn, transform.position);
            _main.SetActive(page == _main);
            _settingsPage.SetActive(page == _settingsPage);
            _accessPage.SetActive(page == _accessPage);
            _roomPage.SetActive(page == _roomPage);
            _soundPage.SetActive(page == _soundPage);
            _logPage.SetActive(page == _logPage);
            _aboutPage.SetActive(page == _aboutPage);
            _confirm.SetActive(page == _confirm);
            _naming.SetActive(page == _naming);
            _mode.SetActive(page == _mode);
            if (page != _main) SetMessage(null);
            Refresh();
        }

        void Refresh()
        {
            var saved = _savedLab();
            _load.gameObject.SetActive(saved != null);
            _savedLabel.text = saved ?? LabText.T("No saved lab yet");
            // Without a save the note takes the Load Lab button's place.
            _savedLabel.transform.localPosition = new Vector3(0, saved != null ? SavedLabelY : LoadY, 0);
            _workbench.Text = _settings.Workbench ? "On" : "Off";
            _hand.Text = _settings.LeftHanded ? "Right hand" : "Left hand";
            _names.Text = _settings.NameLabels ? "On" : "Off";
            _electrons.Text = _settings.ElectronView ? "On" : "Off";
            _titleLanguage.Text = LabText.Current == LabText.English ? "<b>English</b> · 中文" : "English · <b>中文</b>";
            _languageRow.Text = LanguageName(LabText.Current);
            _volume.text = Mathf.RoundToInt(_settings.Volume * 100f) + "%";
            _effects.text = Mathf.RoundToInt(_settings.EffectsVolume * 100f) + "%";
            _voice.text = Mathf.RoundToInt(_settings.VoiceVolume * 100f) + "%";
            _ambience.text = Mathf.RoundToInt(_settings.AmbienceVolume * 100f) + "%";
            _music.text = Mathf.RoundToInt(_settings.MusicVolume * 100f) + "%";
            _mute.Text = _settings.Muted ? "Muted" : "Off";
            _haptics.Text = _settings.Haptics ? "On" : "Off";
            _celebrations.Text = _settings.Celebrations ? "On" : "Off";
            RefreshLog();
            RefreshAbout();
            _textSize.Text = LabSettings.TextSizeNames[_settings.TextSize];
            _motion.Text = _settings.ReducedMotion ? "On" : "Off";
            _posture.Text = _settings.Seated ? "Seated" : "Standing";
            _reach.Text = _settings.ShortReach ? "Short" : "Normal";
            _hints.Text = _settings.Hints ? "On" : "Off";
            _surroundings.Text = _settings.VirtualLab ? "Virtual lab" : "My room";
            _captions.Text = LabSettings.CaptionNames[_settings.CaptionSize];
            _occlusion.Text = _settings.Occlusion ? "Hide models" : "Off";
            _rememberSpot.Text = _settings.RememberSpot ? "On" : "Off";
            _spotStatus.text = SpotStatus?.Invoke() ?? "";
            _workHeight.text = _settings.WorkHeight == 0f ? "0 cm" : $"{_settings.WorkHeight * 100f:+0;-0} cm";
        }
    }
}
