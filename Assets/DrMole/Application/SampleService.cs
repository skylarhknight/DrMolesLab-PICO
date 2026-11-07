using System;
using System.Collections.Generic;
using DrMole.Domain;

namespace DrMole.Application
{
    // Dev builds may run Draft content; release builds require Verified (docs/CONTRACTS.md).
    public sealed class ContentPolicy
    {
        public bool AllowDraft { get; }
        public ContentPolicy(bool allowDraft) { AllowDraft = allowDraft; }

        public bool Allows(ReviewState state) => state == ReviewState.Verified || AllowDraft;
    }

    public sealed class SampleSnapshot
    {
        public string Id { get; }
        public string CompoundId { get; }
        // Deep copy of the model at creation; later workspace edits never reach it.
        public ModelSnapshot Model { get; }
        public Conditions Conditions { get; }
        public BehaviorState BehaviorState { get; }
        public string ProfileId { get; }
        public int ProfileVersion { get; }

        public SampleSnapshot(string id, string compoundId, ModelSnapshot model, Conditions conditions,
            BehaviorState state, string profileId, int profileVersion)
        {
            Id = id;
            CompoundId = compoundId;
            Model = model;
            Conditions = conditions;
            BehaviorState = state;
            ProfileId = profileId;
            ProfileVersion = profileVersion;
        }

        public SampleSnapshot With(Conditions conditions, BehaviorState state) =>
            new SampleSnapshot(Id, CompoundId, Model, conditions, state, ProfileId, ProfileVersion);
    }

    public sealed class SampleResult
    {
        public bool Ok => Error == ErrorCode.None;
        public ErrorCode Error { get; }
        public string Detail { get; }
        public SampleSnapshot Sample { get; }

        SampleResult(ErrorCode error, string detail, SampleSnapshot sample)
        {
            Error = error;
            Detail = detail;
            Sample = sample;
        }

        public static SampleResult Success(SampleSnapshot sample) => new SampleResult(ErrorCode.None, null, sample);
        public static SampleResult Fail(ErrorCode error, string detail) => new SampleResult(error, detail, null);
    }

    public sealed class SampleService
    {
        readonly CompoundCatalog _catalog;
        readonly IReadOnlyDictionary<string, BehaviorProfile> _profiles;
        readonly ContentPolicy _policy;
        readonly Dictionary<string, SampleSnapshot> _samples = new Dictionary<string, SampleSnapshot>();
        int _next = 1;

        public event Action<string> SampleChanged;

        public SampleService(CompoundCatalog catalog, IEnumerable<BehaviorProfile> profiles, ContentPolicy policy)
        {
            _catalog = catalog;
            var map = new Dictionary<string, BehaviorProfile>();
            foreach (var p in profiles) map[p.Id] = p;
            _profiles = map;
            _policy = policy;
        }

        public IEnumerable<SampleSnapshot> Samples => _samples.Values;

        public SampleSnapshot Find(string id) => id != null && _samples.TryGetValue(id, out var s) ? s : null;

        public BehaviorProfile ProfileFor(SampleSnapshot sample) =>
            sample != null && _profiles.TryGetValue(sample.ProfileId, out var p) ? p : null;

        public SampleResult Create(ModelSnapshot model, string presetId)
        {
            if (model == null || model.IsEmpty)
                return SampleResult.Fail(ErrorCode.InvalidGraph, "Place one connected model first.");

            var recognition = _catalog.Recognize(model);
            if (recognition.Status == RecognitionStatus.Incomplete)
                return SampleResult.Fail(ErrorCode.UnsupportedStructure, "This model still has open connection sites.");
            if (recognition.Status == RecognitionStatus.Unsupported)
                return SampleResult.Fail(ErrorCode.UnsupportedStructure, "This structure is not in the lab's catalog.");
            if (recognition.Status == RecognitionStatus.StereoUnspecified)
                return SampleResult.Fail(ErrorCode.UnsupportedStructure, "Tap the model's stereocentre to choose which isomer it is.");

            var compound = recognition.Compound;
            if (compound.BehaviorProfileId == null
                || !_profiles.TryGetValue(compound.BehaviorProfileId, out var profile))
                return SampleResult.Fail(ErrorCode.UnsupportedStructure, $"{compound.DisplayName} has no sample profile yet.");
            if (!_policy.Allows(compound.ReviewState) || !_policy.Allows(profile.ReviewState))
                return SampleResult.Fail(ErrorCode.UnverifiedContent, $"{compound.DisplayName} content is not verified.");
            if (presetId == null || !profile.Presets.TryGetValue(presetId, out var conditions))
                return SampleResult.Fail(ErrorCode.NotFound, $"No condition preset '{presetId}'.");
            if (!profile.InEnvelope(conditions))
                return SampleResult.Fail(ErrorCode.OutOfRange, "Preset lies outside the profile's operating range.");

            var copy = new ModelSnapshot(CopyAtoms(model), CopyBonds(model), model.Stereo);
            var sample = new SampleSnapshot("s" + _next++, compound.Id, copy, conditions,
                profile.Evaluate(conditions), profile.Id, profile.Version);
            _samples[sample.Id] = sample;
            SampleChanged?.Invoke(sample.Id);
            return SampleResult.Success(sample);
        }

        public SampleResult SetTemperature(string sampleId, double temperatureK)
        {
            var sample = Find(sampleId);
            if (sample == null) return SampleResult.Fail(ErrorCode.NotFound, $"Sample {sampleId} not found.");
            var profile = ProfileFor(sample);
            if (profile == null) return SampleResult.Fail(ErrorCode.UnsupportedOperation, "Sample has no profile.");
            if (!profile.Adjustable)
                return SampleResult.Fail(ErrorCode.UnsupportedOperation, "Comparison samples stay at their reference conditions (25 °C, 101.325 kPa).");

            var conditions = new Conditions(temperatureK, sample.Conditions.PressurePa);
            if (!profile.InEnvelope(conditions))
                return SampleResult.Fail(ErrorCode.OutOfRange,
                    $"Supported range is {profile.MinTemperatureK:0.##}-{profile.MaxTemperatureK:0.##} K.");

            var updated = sample.With(conditions, profile.Evaluate(conditions));
            _samples[sampleId] = updated;
            SampleChanged?.Invoke(sampleId);
            return SampleResult.Success(updated);
        }

        // F05: the gas pressure over a variable-pressure sample, at its current temperature.
        public SampleResult SetPressure(string sampleId, double pressurePa)
        {
            var sample = Find(sampleId);
            if (sample == null) return SampleResult.Fail(ErrorCode.NotFound, $"Sample {sampleId} not found.");
            var profile = ProfileFor(sample);
            if (profile == null) return SampleResult.Fail(ErrorCode.UnsupportedOperation, "Sample has no profile.");
            if (!profile.PressureAdjustable)
                return SampleResult.Fail(ErrorCode.UnsupportedOperation, $"This sample stays at {profile.PressurePa / 1000.0:0.###} kPa.");
            var conditions = new Conditions(sample.Conditions.TemperatureK, pressurePa);
            if (!profile.InEnvelope(conditions))
                return SampleResult.Fail(ErrorCode.OutOfRange,
                    $"Supported pressure is {profile.Pressure.MinPa / 1000.0:0.###}-{profile.Pressure.MaxPa / 1000.0:0.###} kPa.");
            var updated = sample.With(conditions, profile.Evaluate(conditions));
            _samples[sampleId] = updated;
            SampleChanged?.Invoke(sampleId);
            return SampleResult.Success(updated);
        }

        public bool Remove(string sampleId)
        {
            if (!_samples.Remove(sampleId)) return false;
            SampleChanged?.Invoke(sampleId);
            return true;
        }

        static List<Atom> CopyAtoms(MolecularGraph graph)
        {
            var list = new List<Atom>();
            foreach (var a in graph.Atoms) list.Add(new Atom(a.Id, a.Element, a.Charge));
            return list;
        }

        static List<Bond> CopyBonds(MolecularGraph graph)
        {
            var list = new List<Bond>();
            foreach (var b in graph.Bonds) list.Add(new Bond(b.Id, b.AtomA, b.AtomB, b.Order, b.Kind));
            return list;
        }
    }
}
