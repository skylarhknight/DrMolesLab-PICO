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
    // unsaved work first (EXPERIENCE <interaction_contract>).
    public sealed class DiscoveryCabinet : MonoBehaviour
    {
        static readonly Vector2 CardSize = new Vector2(0.07f, 0.045f);

        LabContext _ctx;
        MatterMaker _maker;
        ComparisonStand _stand;
        Tooltip _tip;
        string _status = "Turn your palm up and choose Save discovery to keep this experiment as a card.";
        Transform[] _slots;
        readonly List<SpecimenCard> _cards = new List<SpecimenCard>();
        GameObject _prompt;
        TextMeshPro _promptText;
        PokeButton[] _promptButtons;
        Action[] _promptActions;
        int _cleanRevision;
        bool _samplesChanged;
        bool _restoring;

        public static DiscoveryCabinet Create(LabContext ctx, Transform parent, MatterMaker maker, ComparisonStand stand)
        {
            var go = Shapes.Empty("Discovery Cabinet", parent);
            var cabinet = go.AddComponent<DiscoveryCabinet>();
            cabinet._ctx = ctx;
            cabinet._maker = maker;
            cabinet._stand = stand;

            var back = Shapes.Primitive(PrimitiveType.Cube, "Back", go.transform, new Vector3(0, 0.12f, 0.012f), new Vector3(0.18f, 0.24f, 0.01f), ctx.Theme.enamel, keepCollider: true);
            cabinet._tip = Tooltip.Add(back, () => "<b>Discovery Cabinet</b>\n" + cabinet._status);
            Shapes.Primitive(PrimitiveType.Cube, "Top Trim", go.transform, new Vector3(0, 0.243f, 0), new Vector3(0.19f, 0.008f, 0.03f), ctx.Theme.trim);
            cabinet._slots = new Transform[DiscoveryService.Capacity];
            for (int i = 0; i < cabinet._slots.Length; i++)
            {
                var p = new Vector3(i % 2 == 0 ? -0.042f : 0.042f, 0.18f - (i / 2) * 0.055f, 0);
                cabinet._slots[i] = Shapes.Empty("Slot " + (i + 1), go.transform, p).transform;
                Shapes.Primitive(PrimitiveType.Cube, "Rail", cabinet._slots[i], new Vector3(0, -CardSize.y / 2f - 0.003f, 0.004f),
                    new Vector3(CardSize.x + 0.006f, 0.003f, 0.012f), ctx.Theme.trim);
            }
            cabinet.BuildPrompt();

            ctx.Samples.SampleChanged += cabinet.OnSampleChanged;
            cabinet.MarkClean();
            cabinet.RebuildCards();
            if (ctx.Discoveries.OpenProblem != null) cabinet.Say(ctx.Discoveries.OpenProblem);
            return cabinet;
        }

        void OnDestroy()
        {
            if (_ctx != null) _ctx.Samples.SampleChanged -= OnSampleChanged;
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
                ShowPrompt("The cabinet is full. Replace the oldest discovery?",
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
            var entries = _ctx.Discoveries.Entries;
            for (int i = 0; i < entries.Count && i < _slots.Length; i++)
            {
                var card = SpecimenCard.Create(_ctx, _slots[i], entries[i], CardSize);
                card.Pulled += OnCardPulled;
                _cards.Add(card);
            }
        }

        // ---------- Prompt ----------

        void BuildPrompt()
        {
            _prompt = Shapes.Empty("Prompt", transform, new Vector3(0.2f, 0.12f, -0.03f));
            Shapes.Primitive(PrimitiveType.Cube, "Board", _prompt.transform, new Vector3(0, 0, 0.006f), new Vector3(0.2f, 0.13f, 0.01f), _ctx.Theme.enamel);
            _promptText = Shapes.Label("Text", _prompt.transform, new Vector3(0, 0.035f, 0), "", 0.07f, 0.18f);
            _promptButtons = new PokeButton[3];
            _promptActions = new Action[3];
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                _promptButtons[i] = PokeButton.Create("Choice " + (i + 1), _prompt.transform, new Vector3(0, -0.012f - i * 0.038f, -0.01f),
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
            var face = Shapes.Primitive(PrimitiveType.Cube, "Face", go.transform, Vector3.zero, new Vector3(size.x, size.y, 0.004f), ctx.Theme.button, keepCollider: true);
            DateTime.TryParse(entry.CreatedUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var created);
            string date = created == default ? "" : created.ToLocalTime().ToString("MMM d, HH:mm", CultureInfo.InvariantCulture);
            Shapes.Label("Text", go.transform, new Vector3(0, 0, -0.003f), $"<b>{entry.Title}</b>\n<size=75%>{date}</size>", 0.055f, size.x * 0.92f);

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
