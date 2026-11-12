using System;
using System.Collections.Generic;
using System.Globalization;
using DrMole.Application;
using DrMole.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace DrMole.Presentation
{
    // F08: save the bench (models, samples, conditions, observation, sources) as a specimen card; pull a card
    // out of its slot to reopen it. A card appears only after the save succeeded; restoring offers to keep
    // unsaved work first (EXPERIENCE <interaction_contract>). Six cards per page, newest first; Find filters
    // with the poke keyboard; in Edit mode pulling a card offers Rename or Delete (with confirmation).
    public sealed class DiscoveryCabinet : MonoBehaviour
    {
        static readonly Vector2 CardSize = new Vector2(0.07f, 0.045f);
        static readonly Vector2 ControlSize = new Vector2(0.03f, 0.022f);
        public const int ShelfSize = 6;

        LabContext _ctx;
        MatterMaker _maker;
        ComparisonStand _stand;
        Tooltip _tip;
        string _status = "Open the hand menu (back of your hand toward you) and choose Save discovery to keep this experiment as a card.";
        Transform[] _slots;
        readonly List<SpecimenCard> _cards = new List<SpecimenCard>();
        GameObject _prompt;
        TextMeshPro _promptText;
        PokeButton[] _promptButtons;
        Action[] _promptActions;
        int _cleanRevision;
        bool _samplesChanged;
        bool _restoring;
        int _page;
        string _query = "";
        bool _editMode;
        PokeButton _previous;
        PokeButton _next;
        PokeButton _find;
        PokeButton _edit;
        TextMeshPro _pageLabel;
        PokeKeyboard _keyboard;
        List<DiscoveryRecord> _shown = new List<DiscoveryRecord>();

        public static DiscoveryCabinet Create(LabContext ctx, Transform parent, MatterMaker maker, ComparisonStand stand)
        {
            var go = Shapes.Empty("Discovery Cabinet", parent);
            var cabinet = go.AddComponent<DiscoveryCabinet>();
            cabinet._ctx = ctx;
            cabinet._maker = maker;
            cabinet._stand = stand;

            var back = VillageUI.Primitive(PrimitiveType.Cube, "Back", go.transform, new Vector3(0, 0.12f, 0.012f), new Vector3(0.18f, 0.24f, 0.01f), VillageUI.Paper(ctx.Theme), keepCollider: true);
            back.GetComponent<MeshRenderer>().enabled = false;
            cabinet._tip = Tooltip.Add(back, () => "<b>Discovery Cabinet</b>\n" + cabinet._status);
            var trim = VillageUI.Primitive(PrimitiveType.Cube, "Top Trim", go.transform, new Vector3(0, 0.243f, 0), new Vector3(0.19f, 0.008f, 0.03f), VillageUI.Wood(ctx.Theme));
            trim.GetComponent<MeshRenderer>().enabled = false;
            cabinet._slots = new Transform[ShelfSize];
            for (int i = 0; i < cabinet._slots.Length; i++)
            {
                var p = new Vector3(i % 2 == 0 ? -0.042f : 0.042f, 0.18f - (i / 2) * 0.055f, 0);
                cabinet._slots[i] = Shapes.Empty("Slot " + (i + 1), go.transform, p).transform;
                var rail = VillageUI.Primitive(PrimitiveType.Cube, "Rail", cabinet._slots[i], new Vector3(0, -CardSize.y / 2f - 0.003f, 0.004f),
                    new Vector3(CardSize.x + 0.006f, 0.003f, 0.012f), VillageUI.Wood(ctx.Theme));
                rail.GetComponent<MeshRenderer>().enabled = false;
            }
            ChemistryToolAssets.Create("DiscoveryCabinet", go.transform);
            cabinet.BuildPrompt();
            cabinet.BuildControls();
            cabinet._keyboard = PokeKeyboard.Create(ctx, go.transform, new Vector3(0, 0.2f, -0.08f));

            ctx.Samples.SampleChanged += cabinet.OnSampleChanged;
            ctx.Discoveries.EntriesChanged += cabinet.RebuildCards;
            cabinet.MarkClean();
            cabinet.RebuildCards();
            if (ctx.Discoveries.OpenProblem != null) cabinet.Say(ctx.Discoveries.OpenProblem);
            return cabinet;
        }

        void OnDestroy()
        {
            if (_ctx == null) return;
            _ctx.Samples.SampleChanged -= OnSampleChanged;
            _ctx.Discoveries.EntriesChanged -= RebuildCards;
        }

        void OnSampleChanged(string id)
        {
            if (!_restoring) _samplesChanged = true;
        }

        void MarkClean()
        {
            _cleanRevision = _ctx.Editor.Current.Revision;
            _samplesChanged = false;
        }

        // Unsaved work: edits since the last save/restore that left something on the bench.
        bool HasUnsavedWork()
        {
            bool anything = !_ctx.Editor.Current.IsEmpty || CurrentSamples().Count > 0;
            return anything && (_ctx.Editor.Current.Revision != _cleanRevision || _samplesChanged);
        }

        // ---------- Save ----------

        void Say(string text)
        {
            _status = text;
            _tip.Flash(text);
        }

        // Hand menu: Save discovery.
        public void RequestSave()
        {
            if (!_ctx.Discoveries.CanSave)
            {
                Say(_ctx.Discoveries.ReadOnlyReason);
                return;
            }
            if (_ctx.Editor.Current.IsEmpty && CurrentSamples().Count == 0)
            {
                Say("Build a model or make a sample first.");
                return;
            }
            if (_ctx.Discoveries.IsFull)
            {
                ShowPrompt($"The cabinet is full ({DiscoveryService.Capacity} discoveries). Replace the oldest, or delete some in Edit mode?",
                    ("Replace oldest", () => Save(replaceOldest: true, then: null)), ("Cancel", null));
                return;
            }
            Save(replaceOldest: false, then: null);
        }

        bool Save(bool replaceOldest, Action then)
        {
            var result = _ctx.Discoveries.Save(BuildRecord(), replaceOldest);
            if (!result.Ok)
            {
                Say(result.Detail);
                return false;
            }
            MarkClean();
            RebuildCards();
            Say("Saved. Pull a card out of the cabinet to reopen it.");
            LabAudio.Play(SoundCue.Save, transform.position);
            then?.Invoke();
            return true;
        }

        // Lab session autosave: the current experiment in discovery form.
        public DiscoveryRecord Capture() => BuildRecord();

        DiscoveryRecord BuildRecord()
        {
            var ws = _ctx.Editor.Current;
            var record = new DiscoveryRecord
            {
                CreatedUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                Workspace = DiscoveryService.ToRecord(ws, id =>
                {
                    var p = _ctx.Workspace.FramePose(id);
                    return (p.x, p.y, p.z);
                }),
            };
            var names = new List<string>();
            var observations = new List<string>();
            var sources = new HashSet<string>();
            foreach (var (station, sample) in CurrentSamples())
            {
                var compound = _ctx.Content.Catalog.Find(sample.CompoundId);
                var profile = _ctx.Samples.ProfileFor(sample);
                record.Samples.Add(new SampleRecord
                {
                    Station = station, CompoundId = sample.CompoundId, ProfileId = sample.ProfileId,
                    ProfileVersion = sample.ProfileVersion, TemperatureK = sample.Conditions.TemperatureK,
                    PressurePa = sample.Conditions.PressurePa, Model = DiscoveryService.ToRecord(sample.Model),
                });
                names.Add(compound.DisplayName);
                observations.Add(Observe(sample, compound, profile));
                foreach (var s in compound.SourceRefs) sources.Add(s);
                if (profile != null) foreach (var s in profile.SourceRefs) sources.Add(s);
            }
            record.Title = names.Count > 0 ? string.Join(" vs ", names) : "Models: " + Formulas(ws);
            record.Observation = observations.Count > 0 ? string.Join(" ", observations) : "Models only, no sample.";
            record.SourceRefs.AddRange(sources);
            return record;
        }

        // Observation text reuses the profile's sourced facts; no new claims.
        static string Observe(SampleSnapshot sample, CompoundDefinition compound, BehaviorProfile profile)
        {
            string phase = sample.BehaviorState.Phase == Phase.Liquid ? "liquid"
                : sample.BehaviorState.Phase == Phase.Boiling ? "boiling"
                : sample.BehaviorState.Phase == Phase.Solid ? "solid" : "gas";
            string fact = profile?.FindFact(profile.Adjustable ? "molecules-intact" : "normal-boiling-point")?.Text ?? "";
            return $"{compound.DisplayName} at {sample.Conditions.TemperatureC:0.0} °C: {phase}. {fact}";
        }

        static string Formulas(MolecularGraph ws)
        {
            var list = new List<string>();
            foreach (var model in ws.Components()) list.Add(model.Formula());
            return string.Join(", ", list);
        }

        List<(SampleStation, SampleSnapshot)> CurrentSamples()
        {
            var list = new List<(SampleStation, SampleSnapshot)>();
            void Add(SampleStation station, string id)
            {
                var sample = _ctx.Samples.Find(id);
                if (sample != null) list.Add((station, sample));
            }
            Add(SampleStation.Chamber, _maker.SampleId);
            Add(SampleStation.StandA, _stand.SampleIds[0]);
            Add(SampleStation.StandB, _stand.SampleIds[1]);
            return list;
        }

        // ---------- Open ----------

        void OnCardPulled(SpecimenCard card)
        {
            if (_editMode)
            {
                EditCard(card.EntryId);
                return;
            }
            var load = _ctx.Discoveries.Load(card.EntryId);
            if (!load.Ok)
            {
                Say(load.Detail);
                return;
            }
            if (HasUnsavedWork())
            {
                var actions = new List<(string, Action)>();
                if (_ctx.Discoveries.CanSave)
                    actions.Add(("Save, then open", () => { if (SaveBeforeOpen()) Restore(load.Entry); }));
                actions.Add(("Open anyway", () => Restore(load.Entry)));
                actions.Add(("Cancel", null));
                ShowPrompt("Your bench has unsaved work. Keep it before opening this discovery?", actions.ToArray());
                return;
            }
            Restore(load.Entry);
        }

        bool SaveBeforeOpen()
        {
            if (!_ctx.Discoveries.IsFull) return Save(replaceOldest: false, then: null);
            Say("The cabinet is full: open without saving, or cancel and replace the oldest first.");
            return false;
        }

        void Restore(DiscoveryRecord entry)
        {
            if (TryRestore(entry, out var detail))
                Say($"Opened: {entry.Title}.\n<size=80%>{entry.Observation}</size>");
            else
                Say("Could not open this discovery: " + detail);
        }

        // Validated session transaction: samples are rebuilt first, then the workspace is replaced in one
        // revision; if either fails, the current bench stays as it was. Also used by Load Lab.
        public bool TryRestore(DiscoveryRecord entry, out string detail)
        {
            detail = null;
            _ctx.Gate.InvalidateSpace();
            _restoring = true;
            var made = new List<(SampleStation station, string id)>();
            try
            {
                foreach (var record in entry.Samples)
                {
                    var created = _ctx.Samples.Create(DiscoveryService.ToSnapshot(record.Model), "room");
                    if (created.Ok && _ctx.Samples.ProfileFor(created.Sample)?.Adjustable == true
                        && Math.Abs(created.Sample.Conditions.TemperatureK - record.TemperatureK) > 1e-6)
                        created = _ctx.Samples.SetTemperature(created.Sample.Id, record.TemperatureK);
                    // F05: a saved reduced-pressure sample comes back at its pressure.
                    if (created.Ok && _ctx.Samples.ProfileFor(created.Sample)?.PressureAdjustable == true
                        && Math.Abs(created.Sample.Conditions.PressurePa - record.PressurePa) > 0.5)
                        created = _ctx.Samples.SetPressure(created.Sample.Id, record.PressurePa);
                    if (!created.Ok)
                    {
                        Abort(made);
                        detail = created.Detail;
                        return false;
                    }
                    made.Add((record.Station, created.Sample.Id));
                }

                var graph = DiscoveryService.ToSnapshot(entry.Workspace);
                var restored = _ctx.Editor.Apply(new GraphCommand.Restore(graph), _ctx.Editor.Current.Revision);
                if (!restored.Ok)
                {
                    Abort(made);
                    detail = restored.Detail;
                    return false;
                }
                var frame = _ctx.Toolkit.Frame;
                foreach (var atom in entry.Workspace.Atoms)
                    _ctx.Workspace.SetPose(restored.IdMap[atom.Id], frame.TransformPoint(new Vector3((float)atom.X, (float)atom.Y, (float)atom.Z)));

                string chamber = null, standA = null, standB = null;
                foreach (var (station, id) in made)
                {
                    if (station == SampleStation.Chamber) chamber = id;
                    else if (station == SampleStation.StandA) standA = id;
                    else standB = id;
                }
                // Restored samples need their stations out.
                if (chamber != null) _ctx.Toolkit.Ensure(ToolId.ThermalChamber);
                if (standA != null || standB != null) _ctx.Toolkit.Ensure(ToolId.ComparisonStand);
                _maker.Adopt(chamber);
                _stand.Adopt(0, standA);
                _stand.Adopt(1, standB);
            }
            finally
            {
                _restoring = false;
            }
            MarkClean();
            return true;
        }

        // Start screen: an empty lab with no samples and nothing unsaved.
        public void Clear()
        {
            _restoring = true;
            try
            {
                _maker.Adopt(null);
                _stand.Adopt(0, null);
                _stand.Adopt(1, null);
                foreach (var sample in new List<SampleSnapshot>(_ctx.Samples.Samples)) _ctx.Samples.Remove(sample.Id);
            }
            finally
            {
                _restoring = false;
            }
            _prompt.SetActive(false);
            MarkClean();
        }

        void Abort(List<(SampleStation station, string id)> made)
        {
            foreach (var (_, id) in made) _ctx.Samples.Remove(id);
        }

        // ---------- Cards ----------

        void RebuildCards()
        {
            foreach (var card in _cards) if (card != null) Destroy(card.gameObject);
            _cards.Clear();
            _shown = _ctx.Discoveries.Search(_query);
            _page = Mathf.Clamp(_page, 0, PageCount - 1);
            for (int i = 0; i < ShelfSize && _page * ShelfSize + i < _shown.Count; i++)
            {
                var card = SpecimenCard.Create(_ctx, _slots[i], _shown[_page * ShelfSize + i], CardSize);
                card.Pulled += OnCardPulled;
                _cards.Add(card);
            }
            RefreshControls();
        }

        // ---------- Pages, find and edit ----------

        public int Page => _page;
        public int PageCount => Mathf.Max(1, (_shown.Count + ShelfSize - 1) / ShelfSize);
        public string Query => _query;
        public bool EditMode => _editMode;
        public PokeKeyboard Keyboard => _keyboard;
        public string PromptText => _prompt.activeSelf ? _promptText.text : "";
        public List<string> VisibleEntryIds()
        {
            var ids = new List<string>();
            foreach (var card in _cards) if (card != null) ids.Add(card.EntryId);
            return ids;
        }

        void BuildControls()
        {
            const float y = 0.018f;
            _previous = VillageUI.Button("Cabinet Previous", transform, new Vector3(-0.072f, y, -0.01f), ControlSize, "<", _ctx.Theme);
            _previous.Pressed += PreviousPage;
            _pageLabel = Shapes.Fit(VillageUI.Label("Page", transform, new Vector3(-0.042f, y, -0.002f), "", 0.06f, 0.03f), new Vector2(0.03f, 0.02f));
            _next = VillageUI.Button("Cabinet Next", transform, new Vector3(-0.012f, y, -0.01f), ControlSize, ">", _ctx.Theme);
            _next.Pressed += NextPage;
            _find = VillageUI.Button("Cabinet Find", transform, new Vector3(0.026f, y, -0.01f), new Vector2(0.034f, 0.022f), "Find", _ctx.Theme);
            _find.Pressed += OnFind;
            _edit = VillageUI.Button("Cabinet Edit", transform, new Vector3(0.068f, y, -0.01f), new Vector2(0.034f, 0.022f), "Edit", _ctx.Theme);
            _edit.Pressed += ToggleEdit;
        }

        void RefreshControls()
        {
            if (_pageLabel == null) return;
            _pageLabel.text = $"{_page + 1}/{PageCount}";
            _previous.gameObject.SetActive(_page > 0);
            _next.gameObject.SetActive(_page < PageCount - 1);
            _find.Text = _query.Length > 0 ? "Clear" : "Find";
            _edit.Text = _editMode ? "Done" : "Edit";
        }

        public void NextPage()
        {
            if (_page >= PageCount - 1) return;
            _page++;
            RebuildCards();
        }

        public void PreviousPage()
        {
            if (_page <= 0) return;
            _page--;
            RebuildCards();
        }

        void OnFind()
        {
            if (_query.Length > 0) { Find(""); return; }
            _keyboard.Open("<b>Find discoveries</b>\n<size=75%>Part of a name, compound or observation.</size>", "", 24, Find);
        }

        // Filters the shelf; an empty query shows everything again.
        public void Find(string query)
        {
            _query = (query ?? "").Trim();
            _page = 0;
            RebuildCards();
            if (_query.Length == 0) Say("Showing all discoveries.");
            else Say(_shown.Count == 0 ? $"No discoveries match \"{_query}\"." : $"{_shown.Count} discover{(_shown.Count == 1 ? "y matches" : "ies match")} \"{_query}\".");
        }

        void ToggleEdit()
        {
            _editMode = !_editMode;
            RefreshControls();
            Say(_editMode ? "Edit mode: pull a card out to rename or delete it. Press Done when finished." : "Pull a card out to reopen it.");
        }

        // Edit mode: one discovery's choices.
        public void EditCard(string entryId)
        {
            DiscoveryRecord entry = null;
            foreach (var e in _ctx.Discoveries.Entries) if (e.Id == entryId) entry = e;
            if (entry == null) { Say("That discovery is no longer in the cabinet."); return; }
            ShowPrompt($"<b>{entry.Title}</b>", ("Rename", () => Rename(entry)), ("Delete", () => ConfirmDelete(entry)), ("Cancel", null));
        }

        void Rename(DiscoveryRecord entry) =>
            _keyboard.Open("<b>Rename discovery</b>", entry.Title, DiscoveryService.MaxTitleLength, title =>
            {
                var result = _ctx.Discoveries.Rename(entry.Id, title);
                Say(result.Ok ? $"Renamed to {title.Trim()}." : result.Detail);
            });

        void ConfirmDelete(DiscoveryRecord entry) =>
            ShowPrompt($"Delete \"{entry.Title}\"? This cannot be undone.", ("Delete", () =>
            {
                var result = _ctx.Discoveries.Delete(entry.Id);
                Say(result.Ok ? $"Deleted {entry.Title}." : result.Detail);
            }), ("Cancel", null));

        // Tests and the controller path press prompt choices by label.
        public bool ChoosePrompt(string label)
        {
            if (!_prompt.activeSelf) return false;
            for (int i = 0; i < _promptButtons.Length; i++)
                if (_promptButtons[i].gameObject.activeSelf && _promptButtons[i].Text == label) { Choose(i); return true; }
            return false;
        }

        // ---------- Prompt ----------

        void BuildPrompt()
        {
            _prompt = Shapes.Empty("Prompt", transform, new Vector3(0.2f, 0.12f, -0.03f));
            VillageUI.Primitive(PrimitiveType.Cube, "Board", _prompt.transform, new Vector3(0, 0, 0.006f), new Vector3(0.2f, 0.13f, 0.01f), VillageUI.Paper(_ctx.Theme));
            _promptText = Shapes.Fit(VillageUI.Label("Text", _prompt.transform, new Vector3(0, 0.035f, 0), "", 0.07f, 0.18f), new Vector2(0.18f, 0.04f));
            _promptButtons = new PokeButton[3];
            _promptActions = new Action[3];
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                _promptButtons[i] = VillageUI.Button("Choice " + (i + 1), _prompt.transform, new Vector3(0, -0.012f - i * 0.038f, -0.01f),
                    new Vector2(0.15f, 0.032f), "", _ctx.Theme);
                _promptButtons[i].Pressed += () => Choose(index);
            }
            _prompt.SetActive(false);
        }

        void ShowPrompt(string text, params (string label, Action action)[] choices)
        {
            _promptText.text = text;
            for (int i = 0; i < _promptButtons.Length; i++)
            {
                bool used = i < choices.Length;
                _promptButtons[i].gameObject.SetActive(used);
                _promptActions[i] = used ? choices[i].action : null;
                if (used) _promptButtons[i].Text = choices[i].label;
            }
            _prompt.SetActive(true);
        }

        void Choose(int index)
        {
            var action = _promptActions[index];
            _prompt.SetActive(false);
            action?.Invoke();
        }
    }

    // A saved discovery. Grab it and pull it out of its slot to reopen; it always returns to its slot.
    public sealed class SpecimenCard : MonoBehaviour
    {
        const float PullOutDistance = 0.08f;

        Transform _slot;
        XRGrabInteractable _grab;
        public string EntryId { get; private set; }
        public event Action<SpecimenCard> Pulled;

        public static SpecimenCard Create(LabContext ctx, Transform slot, DiscoveryRecord entry, Vector2 size)
        {
            var go = Shapes.Empty("Card " + entry.Id, slot.parent);
            go.SetActive(false);
            var card = go.AddComponent<SpecimenCard>();
            card._slot = slot;
            card.EntryId = entry.Id;
            var face = VillageUI.Primitive(PrimitiveType.Cube, "Face", go.transform, Vector3.zero, new Vector3(size.x, size.y, 0.004f), VillageUI.Mint(ctx.Theme), keepCollider: true);
            DateTime.TryParse(entry.CreatedUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var created);
            string date = created == default ? "" : created.ToLocalTime().ToString("MMM d, HH:mm", CultureInfo.InvariantCulture);
            Shapes.Fit(VillageUI.Label("Text", go.transform, new Vector3(0, 0, -0.003f), $"<b>{entry.Title}</b>\n<size=75%>{date}</size>", 0.055f, size.x * 0.92f),
                new Vector2(size.x * 0.92f, size.y * 0.9f));

            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            card._grab = go.AddComponent<XRGrabInteractable>();
            card._grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            card._grab.throwOnDetach = false;
            card._grab.useDynamicAttach = true;
            card._grab.colliders.Add(face.GetComponent<Collider>());
            card._grab.selectExited.AddListener(_ => card.OnReleased());
            go.SetActive(true);
            card.Snap();
            return card;
        }

        void OnReleased()
        {
            bool pulled = Vector3.Distance(transform.position, _slot.position) > PullOutDistance;
            Snap();
            if (pulled) Pulled?.Invoke(this);
        }

        // Cards follow the cabinet when it is carried, and never stay lost.
        void LateUpdate()
        {
            if (!_grab.isSelected) Snap();
        }

        void Snap() => transform.SetPositionAndRotation(_slot.position, _slot.rotation);
    }
}
