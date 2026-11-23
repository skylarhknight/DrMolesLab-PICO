using System;
using System.Collections.Generic;
using DrMole.Application;
using DrMole.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace DrMole.Presentation
{
    // F04: generate a separate sample from one recognized connected model resting on the pad.
    public sealed class MatterMaker : MonoBehaviour
    {
        const string Preset = "room";
        const float RestSeconds = 0.75f;

        LabContext _ctx;
        Transform _padTop;
        Tooltip _tip;
        TextMeshPro _readiness;
        PokeButton _resample;
        ToolBody _tool;
        bool _instrumentMoved;
        bool _poseKnown;
        Vector3 _previousPosition;
        Quaternion _previousRotation;
        string _status = "Rest one connected model on the pad to make a sample.";
        ModelView _observedModel;
        ModelSnapshot _restingComponent;
        float _restingSince;
        ModelSnapshot _triedComponent;
        ModelSnapshot _adoptedModel;
        int _observedRevision = -1;
        int _spaceRevision;

        // The sample this station made; other stations' samples are never touched here.
        public string SampleId { get; private set; }
        public event Action<string> SampleMade;
        // Appended after a sample is made, e.g. where to find the chamber when it is put away.
        public Func<string> AfterMakeHint { get; set; }

        public static MatterMaker Create(LabContext ctx, Transform parent)
        {
            var go = Shapes.Empty("Matter Maker", parent);
            var maker = go.AddComponent<MatterMaker>();
            maker._ctx = ctx;
            var pad = Shapes.Primitive(PrimitiveType.Cylinder, "Pad", go.transform, new Vector3(0, 0.005f, 0), new Vector3(0.14f, 0.005f, 0.14f), ctx.Theme.enamel, keepCollider: true);
            pad.GetComponent<MeshRenderer>().enabled = false;
            var ring = Shapes.Primitive(PrimitiveType.Cylinder, "Pad Ring", go.transform, new Vector3(0, 0.002f, 0), new Vector3(0.155f, 0.003f, 0.155f), ctx.Theme.trim);
            ring.GetComponent<MeshRenderer>().enabled = false;
            ChemistryToolAssets.Create("MatterMaker", go.transform);
            maker._padTop = Shapes.Empty("Pad Top", go.transform, new Vector3(0, 0.06f, 0)).transform;
            maker._tip = Tooltip.Add(pad, () => "<b>Sample pad</b>\n" + maker._status).HoverOnly();
            VillageUI.Primitive(PrimitiveType.Cube, "Sample Pad Status Plate", go.transform, new Vector3(0, .073f, -.100f),
                new Vector3(.24f, .075f, .006f), VillageUI.Paper(ctx.Theme));
            maker._readiness = VillageUI.Label("Sample Pad Status", go.transform, new Vector3(0, .073f, -.105f),
                "Place a model here", .09f, .22f);
            Shapes.Fit(maker._readiness, new Vector2(.22f, .065f));
            maker._resample = VillageUI.Button("Make New Sample", go.transform, new Vector3(0, .012f, -.105f),
                new Vector2(.11f, .028f), "New sample", ctx.Theme);
            maker._resample.Pressed += maker.Resample;
            maker._resample.gameObject.SetActive(false);
            maker._spaceRevision = ctx.Gate.SpaceRevision;
            return maker;
        }

        void Update()
        {
            bool spaceChanged = _spaceRevision != _ctx.Gate.SpaceRevision;
            if (_poseKnown && !spaceChanged && ((transform.position - _previousPosition).sqrMagnitude > .000004f
                || Quaternion.Angle(transform.rotation, _previousRotation) > .5f))
            {
                _instrumentMoved = true;
                _restingSince = Time.unscaledTime;
            }
            _previousPosition = transform.position;
            _previousRotation = transform.rotation;
            _poseKnown = true;
            if (spaceChanged) _restingSince = Time.unscaledTime;
            _spaceRevision = _ctx.Gate.SpaceRevision;
            if (_tool == null) _tool = GetComponent<ToolBody>();
            if (_tool != null && _tool.IsHeld)
            {
                _restingSince = Time.unscaledTime;
                _instrumentMoved = true;
                _resample.gameObject.SetActive(false);
                return;
            }
            var model = _ctx.Workspace.ModelNear(_padTop.position, 0.1f);
            if (model == null || model.IsHeld)
            {
                _observedModel = null;
                _restingComponent = null;
                _triedComponent = null;
                _resample.gameObject.SetActive(false);
                _readiness.text = model != null ? "Release to make a sample" : "Place a model here";
                _instrumentMoved = false;
                return;
            }
            int revision = _ctx.Editor.Current.Revision;
            if (model != _observedModel || revision != _observedRevision)
            {
                _observedModel = model;
                _observedRevision = revision;
                var component = _ctx.Editor.Current.ComponentOf(model.Atoms[0].AtomId);
                if (!SameComponent(component, _restingComponent))
                {
                    _restingComponent = component;
                    _restingSince = Time.unscaledTime;
                    _readiness.text = "Hold still to make a sample";
                    _resample.gameObject.SetActive(false);
                    if (SameComponent(component, _adoptedModel))
                    {
                        _triedComponent = component;
                        ShowReady(_ctx.Samples.Find(SampleId));
                        _adoptedModel = null;
                    }
                }
            }
            if (_instrumentMoved)
            {
                _instrumentMoved = false;
                _triedComponent = _restingComponent;
                var sample = _ctx.Samples.Find(SampleId);
                if (sample != null && SameComponent(sample.Model, _restingComponent)) ShowReady(sample);
                else _readiness.text = "Lift and replace model to sample";
                _resample.gameObject.SetActive(true);
            }
            if (Time.unscaledTime - _restingSince < RestSeconds || SameComponent(_restingComponent, _triedComponent)) return;
            _triedComponent = _restingComponent;
            Make(_restingComponent);
        }

        // Presenter objects are rebuilt after every graph edit. Only chemistry in this component
        // changes the sample request. Atom IDs distinguish independently built copies.
        static bool SameComponent(ModelSnapshot a, ModelSnapshot b)
        {
            if (a == null || b == null || a.Atoms.Count != b.Atoms.Count || a.Bonds.Count != b.Bonds.Count || a.Stereo.Count != b.Stereo.Count) return false;
            foreach (var atom in a.Atoms)
            {
                var other = b.FindAtom(atom.Id);
                if (other == null || other.Element != atom.Element || other.Charge != atom.Charge) return false;
            }
            foreach (var bond in a.Bonds)
            {
                var other = b.FindBond(bond.Id);
                if (other == null || other.AtomA != bond.AtomA || other.AtomB != bond.AtomB || other.Kind != bond.Kind || other.Order != bond.Order) return false;
            }
            for (int i = 0; i < a.Stereo.Count; i++)
            {
                var left = a.Stereo[i];
                var right = b.Stereo[i];
                if (left.Kind != right.Kind || left.Sign != right.Sign) return false;
                for (int j = 0; j < left.Atoms.Count; j++) if (left.Atoms[j] != right.Atoms[j]) return false;
            }
            return true;
        }

        public string ReadinessText => _readiness.text;

        public void Resample()
        {
            if (!isActiveAndEnabled || _restingComponent == null || _observedModel == null || _observedModel.IsHeld) return;
            _triedComponent = null;
            _adoptedModel = null;
            _restingSince = Time.unscaledTime;
            _readiness.text = "Hold still to make a sample";
            _resample.gameObject.SetActive(false);
        }

        void OnDisable()
        {
            _restingSince = Time.unscaledTime;
            _instrumentMoved = false;
        }

        void Say(string text)
        {
            _status = text;
            _tip.Flash(text);
        }

        void Make(ModelSnapshot component)
        {
            var recognition = _ctx.Content.Catalog.Recognize(component);
            var result = _ctx.Samples.Create(component, Preset);
            if (!result.Ok)
            {
                _readiness.text = result.Detail;
                // A model still being built only updates the hover text; finished-but-unsupported ones say so.
                if (recognition.Status == RecognitionStatus.Incomplete) _status = result.Detail;
                else if (recognition.Status == RecognitionStatus.Unsupported) Say(NotInCatalog(component));
                else Say(result.Detail);
                return;
            }
            var made = _ctx.Content.Profile(recognition.Compound.BehaviorProfileId);
            _readiness.text = recognition.Compound.DisplayName + " sample ready\n" + ControlsSummary(made);
            _resample.gameObject.SetActive(true);
            if (made != null && !made.Adjustable)
            {
                // Every catalog compound makes a sample; reference-phase ones stay at their sourced condition.
                Adopt(result.Sample.Id);
                LabAudio.Play(SoundCue.Sample, transform.position);
                Say(ReferenceSummary(recognition.Compound, made) + "\n" + AfterMakeHint?.Invoke() +
                    "\n<size=70%>A virtual sample generated from your model.</size>");
                return;
            }
            // One chamber: the new sample replaces this station's older one. The model stays editable on the pad.
            Adopt(result.Sample.Id);
            _ctx.Guide?.NotifySampleMade(result.Sample.Id);
            LabAudio.Play(SoundCue.Sample, transform.position);
            var compound = _ctx.Content.Catalog.Find(result.Sample.CompoundId);
            var hint = AfterMakeHint?.Invoke();
            Say($"Made a {compound.DisplayName.ToLowerInvariant()} sample from your model." +
                (string.IsNullOrEmpty(hint) ? "" : " " + hint) +
                "\n<size=70%>A virtual sample generated from your model.</size>");
        }

        static string ControlsSummary(BehaviorProfile profile) => profile.PressureAdjustable
            ? "Turn temperature or pressure" : profile.Adjustable ? "Turn temperature" : "Fixed conditions · inspect with lens";

        void ShowReady(SampleSnapshot sample)
        {
            if (sample == null) return;
            var compound = _ctx.Content.Catalog.Find(sample.CompoundId);
            _readiness.text = (compound?.DisplayName ?? sample.CompoundId) + " sample ready\n" + ControlsSummary(_ctx.Samples.ProfileFor(sample));
            _resample.gameObject.SetActive(true);
        }

        // Reference-phase compounds are identified with their sourced phase at the reference condition.
        static string ReferenceSummary(CompoundDefinition compound, BehaviorProfile profile)
        {
            var text = $"You built {compound.DisplayName.ToLowerInvariant()}.";
            Phase phase = Phase.Vapor;
            foreach (var conditions in profile.Presets.Values)
            {
                phase = profile.Evaluate(conditions).Phase;
                text += $" At {conditions.TemperatureC:0} °C and {conditions.PressurePa / 1000:0.###} kPa it is a {PhaseName(phase)}.";
                break;
            }
            // The fact that decides the phase: melting point for solids (CHEM09), else boiling or sublimation point.
            var fact = phase == Phase.Solid ? profile.FindFact("melting-point")
                : profile.FindFact("normal-boiling-point") ?? profile.FindFact("sublimation-point");
            if (fact != null) text += $"\n<size=70%>{fact.Text} Source {fact.SourceRef}. This sample stays at that condition.</size>";
            if (compound.Conformer.IsIllustration)
                text += "\n<size=70%>Ionic solid: ions in a lattice, not separate molecules. This model is one formula unit.</size>";
            return text;
        }

        // F04: a complete model the catalog does not list is still described: its name from the naming rules when one
        // applies, its formula, why no sample is made, and any catalog compound with the same atoms.
        string NotInCatalog(ModelSnapshot component)
        {
            var formula = component.Formula();
            var systematic = Nomenclature.Name(component, e => _ctx.Content.Card(e)?.Name ?? e.ToString());
            var what = systematic?.Name != null ? $"{char.ToUpperInvariant(systematic.Name[0])}{systematic.Name.Substring(1)} ({formula})" : formula;
            var text = $"<b>Not in the catalog:</b> {what}.\nIt is a complete model and the lab shapes it, but there is no verified property data for it, so no sample is made.";
            var isomers = new List<string>();
            foreach (var compound in _ctx.Content.Catalog.Compounds)
            {
                var graph = new ModelSnapshot(compound.Graph.Atoms, compound.Graph.Bonds, compound.Graph.Stereo);
                if (graph.Formula() == formula) isomers.Add(compound.DisplayName);
            }
            if (isomers.Count > 0) text += $"\n<size=75%>Same atoms, in the catalog: {string.Join(", ", isomers)}. Rearrange the bonds to make one.</size>";
            return text;
        }

        public string Status => _status;

        public static string PhaseName(Phase phase)
        {
            switch (phase)
            {
                case Phase.Solid: return "solid";
                case Phase.Liquid: return "liquid";
                case Phase.Boiling: return "boiling liquid";
                default: return "gas";
            }
        }

        // Takes ownership of a sample (newly made or restored from a discovery) and shows it in the chamber.
        public void Adopt(string sampleId)
        {
            var previous = SampleId;
            SampleId = sampleId;
            if (previous != null && previous != sampleId) _ctx.Samples.Remove(previous);
            SampleMade?.Invoke(sampleId);
            var sample = _ctx.Samples.Find(sampleId);
            if (sample != null && SameComponent(sample.Model, _restingComponent)) _triedComponent = _restingComponent;
            else _adoptedModel = sample?.Model;
            ShowReady(sample);
        }
    }

    // F05: authored, reversible liquid/vapor demonstration at fixed pressure.
    public sealed class ThermalChamber : MonoBehaviour
    {
        public const float Radius = 0.06f;
        public const float Height = 0.18f;
        const float TransitionRate = 0.35f; // authored progress per second, labeled not to scale

        LabContext _ctx;
        Transform _liquid;
        GameObject _solidSample;
        TextMeshPro _readout;
        TemperatureDial _dial;
        TemperatureDial _pressureDial;
        GameObject _pressureControls;
        string _sampleId;
        float _progress;
        AudioSource _boil;

        public MoleculeField Field { get; private set; }
        // F14: the bubbling loop plays while the sample boils (the readout also says so).
        public bool BoilSounding => _boil != null && _boil.isPlaying;
        public string ReadoutText => _readout.text;
        public bool SolidSampleVisible => _solidSample != null && _solidSample.activeInHierarchy;
        public Vector3 Center => transform.position + transform.up * (Height / 2f);
        public SampleSnapshot Sample => _ctx.Samples.Find(_sampleId);

        public static ThermalChamber Create(LabContext ctx, Transform parent)
        {
            var go = Shapes.Empty("Thermal Chamber", parent);
            var chamber = go.AddComponent<ThermalChamber>();
            chamber._ctx = ctx;
            var chamberBase = Shapes.Primitive(PrimitiveType.Cylinder, "Base", go.transform, new Vector3(0, 0.006f, 0), new Vector3(Radius * 2.4f, 0.006f, Radius * 2.4f), ctx.Theme.trim);
            chamberBase.GetComponent<MeshRenderer>().enabled = false;
            chamber._liquid = Shapes.Primitive(PrimitiveType.Cylinder, "Liquid", go.transform, new Vector3(0, 0.012f, 0),
                new Vector3(Radius * 1.9f, 0.001f, Radius * 1.9f), ctx.Theme.liquid).transform;
            chamber._solidSample = Shapes.Empty("Solid Sample", go.transform);
            // A generic visible amount of solid. Its neutral granules communicate phase only.
            // The continuous fill is grounded at the vessel base and rises above the front dial housing.
            Shapes.Primitive(PrimitiveType.Cylinder, "Illustrative Solid Fill", chamber._solidSample.transform,
                new Vector3(0, .072f, 0), new Vector3(Radius * 1.75f, .06f, Radius * 1.75f), ctx.Theme.enamel);
            for (int i = 0; i < 18; i++)
            {
                int layer = i / 6;
                float angle = (i % 6 * 60f + layer * 23f) * Mathf.Deg2Rad;
                float radius = .035f - layer * .009f;
                var position = new Vector3(Mathf.Cos(angle) * radius, .137f + layer * .014f, Mathf.Sin(angle) * radius);
                var granule = VillageUI.Primitive(PrimitiveType.Cube, "Illustrative Granule", chamber._solidSample.transform,
                    position, new Vector3(.024f, .019f, .022f), ctx.Theme.enamel);
                granule.transform.localRotation = Quaternion.Euler(i * 13f, i * 47f, i * 7f);
            }
            chamber._solidSample.SetActive(false);
            Shapes.Primitive(PrimitiveType.Cylinder, "Glass", go.transform, new Vector3(0, Height / 2f + 0.012f, 0),
                new Vector3(Radius * 2f, Height / 2f, Radius * 2f), ctx.Theme.glass);
            var lid = Shapes.Primitive(PrimitiveType.Cylinder, "Lid", go.transform, new Vector3(0, Height + 0.014f, 0), new Vector3(Radius * 2.2f, 0.004f, Radius * 2.2f), ctx.Theme.trim);
            lid.GetComponent<MeshRenderer>().enabled = false;
            ChemistryToolAssets.Create("ThermalChamber", go.transform);

            chamber.Field = MoleculeField.Create(ctx, go.transform, chamber);
            chamber._readout = Shapes.Label("Readout", go.transform, new Vector3(0, Height + 0.07f, 0), "", 0.085f, 0.24f);

            // The dial travels with the chamber, in front of it.
            var dialGo = Shapes.Empty("Dial Mount", go.transform, new Vector3(0, 0.07f, -0.13f));
            chamber._dial = TemperatureDial.Create(ctx, dialGo.transform);
            chamber._dial.ValueChanged += chamber.OnDial;

            // F05 pressure gauge beside the temperature dial, shown only for variable-pressure samples.
            chamber._pressureControls = Shapes.Empty("Pressure Controls", go.transform, new Vector3(0.13f, 0.07f, -0.11f));
            var gauge = Shapes.Empty("Gauge Mount", chamber._pressureControls.transform);
            gauge.transform.localScale = Vector3.one * 0.7f;
            chamber._pressureDial = TemperatureDial.Create(ctx, gauge.transform, "Pressure Dial", "low", "1 atm", 500,
                () => "<b>Pressure</b>\nTurn to pump gas out of the sealed chamber or let it back in.");
            chamber._pressureDial.ValueChanged += chamber.OnPressureDial;
            var reset = VillageUI.Button("Chamber Pressure Reset", chamber._pressureControls.transform, new Vector3(0, -0.06f, -0.01f),
                new Vector2(0.07f, 0.024f), "1 atm", ctx.Theme);
            reset.Pressed += chamber.ResetPressure;
            chamber._pressureControls.SetActive(false);

            chamber._boil = go.AddComponent<AudioSource>();
            chamber._boil.playOnAwake = false;
            chamber._boil.loop = true;
            chamber._boil.spatialBlend = 1f;
            chamber._boil.dopplerLevel = 0f;
            chamber._boil.rolloffMode = AudioRolloffMode.Linear;
            chamber._boil.minDistance = 0.3f;
            chamber._boil.maxDistance = 2.5f;
            chamber._boil.clip = LabAudio.BoilLoop();

            ctx.Samples.SampleChanged += chamber.OnSampleChanged;
            chamber.Refresh();
            return chamber;
        }

        void OnDestroy()
        {
            if (_ctx != null) _ctx.Samples.SampleChanged -= OnSampleChanged;
        }

        // Shows the Matter Maker's sample; comparison samples live on the stand.
        public void Show(string sampleId)
        {
            if (_sampleId != sampleId)
            {
                _dial.CancelTurn();
                _pressureDial.CancelTurn();
            }
            _sampleId = sampleId;
            Refresh();
        }

        void OnSampleChanged(string id)
        {
            if (id != _sampleId) return;
            if (_ctx.Samples.Find(_sampleId) == null) _sampleId = null;
            Refresh();
        }

        void OnPressureDial(double pascal) => SetPressure(pascal);

        // Also used by tests.
        public SampleResult SetPressure(double pascal)
        {
            if (_sampleId == null) return null;
            var result = _ctx.Samples.SetPressure(_sampleId, pascal);
            if (!result.Ok) _readout.text = result.Detail;
            return result;
        }

        // Back to the profile's reference pressure (1 atm).
        public void ResetPressure()
        {
            var profile = _ctx.Samples.ProfileFor(Sample);
            if (profile != null && profile.PressureAdjustable) SetPressure(profile.PressurePa);
        }

        void OnDial(double kelvin)
        {
            if (_sampleId == null) return;
            var before = Sample;
            var result = _ctx.Samples.SetTemperature(_sampleId, kelvin);
            if (!result.Ok) _readout.text = result.Detail;
            else if (before != null && before.Conditions.TemperatureK != result.Sample.Conditions.TemperatureK)
                _ctx.Guide?.NotifyTemperatureChanged(_sampleId);
        }

        void Refresh()
        {
            var sample = Sample;
            var profile = _ctx.Samples.ProfileFor(sample);
            _dial.Interactable = sample != null && profile != null && profile.Adjustable;
            bool pressure = sample != null && profile != null && profile.PressureAdjustable;
            _pressureControls.SetActive(pressure);
            _pressureDial.Interactable = pressure;
            if (pressure) _pressureDial.Configure(profile.Pressure.MinPa, profile.Pressure.MaxPa, sample.Conditions.PressurePa);
            if (sample == null || profile == null)
            {
                _readout.text = "Sample chamber\n<size=80%>Empty: make a sample first.</size>";
                return;
            }
            _dial.Configure(profile.MinTemperatureK, profile.MaxTemperatureK, sample.Conditions.TemperatureK);
            var compound = _ctx.Content.Catalog.Find(sample.CompoundId);
            Field.SetCompound(compound);
            var c = sample.Conditions;
            var name = compound?.DisplayName ?? sample.CompoundId;
            bool ionic = compound?.Conformer.IsIllustration == true;
            string state;
            switch (sample.BehaviorState.Phase)
            {
                case Phase.Solid: state = ionic ? "Solid · charged ions in a lattice" : "Solid: molecules packed in place, only vibrating."; break;
                case Phase.Liquid: state = profile.Adjustable ? "Liquid. Some surface molecules escape: evaporation." : "Liquid: molecules close together, moving past each other."; break;
                case Phase.Boiling: state = "Boiling: liquid and vapor together."; break;
                default: state = $"{name} vapor (gas): molecules far apart."; break;
            }
            // Reference-phase samples have one sourced condition; only liquid-vapor profiles have a temperature range.
            string conditions = profile.PressureAdjustable
                ? $"{c.TemperatureC:0.0} °C ({c.TemperatureK:0.00} K)\nPressure {c.PressurePa / 1000.0:0.0} kPa: boils at about {profile.TransitionAt(c.PressurePa) - 273.15:0} °C"
                : profile.Adjustable
                ? $"{c.TemperatureC:0.0} °C ({c.TemperatureK:0.00} K)\nPressure fixed at {c.PressurePa / 1000.0:0.000} kPa"
                : $"Reference sample: {c.TemperatureC:0} °C, {c.PressurePa / 1000.0:0.000} kPa\n<size=80%>The dial works only for liquid-vapor samples.</size>";
            string note = ionic ? "Formula-unit ratios shown. Ion arrangement is an illustration. Inspect the ions with the lens."
                : profile.PressureAdjustable
                ? "Sealed chamber with a pump; boiling point estimated from NIST vapor-pressure data. Molecules stay intact. Motion sped up, not to scale."
                : "Molecules stay intact. Motion sped up, not to scale.";
            if (sample.BehaviorState.Phase == Phase.Solid) note += " Solid appearance is illustrative.";
            _readout.text = $"<b>{name} sample</b>\n{conditions}\n{state}\n<size=65%>{note}</size>";
        }

        void Update()
        {
            var sample = Sample;
            float target = 0f;
            bool evaporating = false;
            bool solid = sample != null && sample.BehaviorState.Phase == Phase.Solid;
            bool showSolid = solid && !Field.Revealing;
            if (_solidSample.activeSelf != showSolid) _solidSample.SetActive(showSolid);
            if (sample != null)
            {
                switch (sample.BehaviorState.Phase)
                {
                    case Phase.Liquid: target = 0f; break;
                    case Phase.Boiling: target = 0.5f; break;
                    default: target = 1f; break;
                }
                evaporating = sample.BehaviorState.Evaporating;
            }
            _progress = LabMotion.Reduced ? target : Mathf.MoveTowards(_progress, target, TransitionRate * Time.deltaTime);
            float level = sample == null || solid ? 0f : (1f - _progress) * 0.06f;
            _liquid.gameObject.SetActive(level > 0.001f);
            _liquid.localScale = new Vector3(Radius * 1.9f, Mathf.Max(level, 0.001f) / 2f, Radius * 1.9f);
            _liquid.localPosition = new Vector3(0, 0.012f + level / 2f, 0);
            Field.SetState(sample != null, _progress, evaporating, level, solid);

            bool boiling = sample != null && sample.BehaviorState.Phase == Phase.Boiling;
            _boil.volume = 0.1f * LabAudio.Effects;
            if (boiling && !_boil.isPlaying) _boil.Play();
            else if (!boiling && _boil.isPlaying) _boil.Stop();
        }
    }

    // Large constrained grab-and-turn dial. 270 degrees spans the profile's range.
    public sealed class TemperatureDial : MonoBehaviour
    {
        const float SweepDegrees = 270f;

        public event Action<double> ValueChanged;

        XRSimpleInteractable _interactable;
        LabContext _ctx;
        Transform _knob;
        IXRSelectInteractor _interactor;
        double _min = 283.15, _max = 383.15, _value = 298.15, _unroundedValue, _roundOrigin;
        float _previousAngle;
        double _lastSent;
        double _selectTime;
        int _selectSpaceRevision;
        // Value resolution: 0.5 K for temperature, 500 Pa for pressure.
        double _step = 0.5;

        public bool Interactable
        {
            get => _interactable.enabled;
            set
            {
                if (!value) CancelTurn();
                _interactable.enabled = value;
            }
        }

        public static TemperatureDial Create(LabContext ctx, Transform parent) =>
            Create(ctx, parent, "Temperature Dial", "cold", "hot", 0.5, null);

        // F05: the same turnable knob for another quantity (the pressure gauge).
        public static TemperatureDial Create(LabContext ctx, Transform parent, string name, string low, string high, double step,
            Func<string> tooltip)
        {
            var go = Shapes.Empty(name, parent, Vector3.zero);
            go.SetActive(false);
            var dial = go.AddComponent<TemperatureDial>();
            dial._ctx = ctx;
            // Face the user: the knob's flat face points along local -Z.
            dial._knob = Shapes.Primitive(PrimitiveType.Cylinder, "Knob", go.transform, Vector3.zero,
                new Vector3(0.09f, 0.015f, 0.09f), ctx.Theme.trim, keepCollider: true).transform;
            dial._knob.localRotation = Quaternion.Euler(-90f, 0, 0);
            var pointer = Shapes.Primitive(PrimitiveType.Cube, "Pointer", dial._knob, new Vector3(0, 1.05f, 0.3f), new Vector3(0.08f, 0.1f, 0.4f), ctx.Theme.button);
            dial._knob.GetComponent<MeshRenderer>().enabled = false;
            pointer.GetComponent<MeshRenderer>().enabled = false;
            // Cancel the primitive cylinder's nonuniform scale and orientation. The full-size art
            // still inherits every subsequent Z rotation from the original knob and its collider.
            var artSpace = Shapes.Empty("Knob Art Space", dial._knob).transform;
            artSpace.localScale = new Vector3(1f / 0.09f, 1f / 0.015f, 1f / 0.09f);
            var knobArt = ChemistryToolAssets.Create("TemperatureDial", artSpace).transform;
            knobArt.localRotation = Quaternion.Euler(90f, 0, 0);
            Shapes.Label("Cold", go.transform, new Vector3(-0.06f, -0.045f, -0.02f), low, 0.07f, 0.06f);
            Shapes.Label("Hot", go.transform, new Vector3(0.06f, -0.045f, -0.02f), high, 0.07f, 0.06f);
            dial._step = step;

            dial._interactable = go.AddComponent<XRSimpleInteractable>();
            dial._interactable.colliders.Add(dial._knob.GetComponent<Collider>());
            dial._interactable.selectEntered.AddListener(dial.OnSelect);
            dial._interactable.selectExited.AddListener(_ => dial.CancelTurn());
            go.SetActive(true);
            Tooltip.Add(go, () => dial._interactor != null ? null
                : tooltip != null ? tooltip() : "<b>Temperature</b>\nGrab the knob and turn it.");
            return dial;
        }

        public void Configure(double min, double max, double value)
        {
            if (_interactor != null && (min != _min || max != _max || Math.Abs(value - _lastSent) > 1e-6)) CancelTurn();
            _min = min;
            _max = max;
            if (_interactor == null) _unroundedValue = _value = value;
            ApplyVisual();
        }

        void OnSelect(SelectEnterEventArgs args)
        {
            _interactor = args.interactorObject;
            _previousAngle = HandAngle();
            _unroundedValue = _roundOrigin = _value;
            _lastSent = _value;
            _selectTime = _ctx.Tracking.Now;
            _selectSpaceRevision = _ctx.Gate.SpaceRevision;
        }

        // A canceled gesture requires a fresh grab. Tracking recovery cannot turn the dial.
        public void CancelTurn() => _interactor = null;

        void OnDisable() => CancelTurn();
        void OnApplicationFocus(bool focused) { if (!focused) CancelTurn(); }
        void OnApplicationPause(bool paused) { if (paused) CancelTurn(); }

        float HandAngle()
        {
            var attach = _interactor.GetAttachTransform(_interactable);
            var local = transform.InverseTransformPoint(attach.position);
            if (local.x * local.x + local.y * local.y < .0001f) return _previousAngle;
            return Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg;
        }

        void Update()
        {
            if (_interactor == null) return;
            if (_selectSpaceRevision != _ctx.Gate.SpaceRevision || _ctx.Tracking.LostSince(_selectTime))
            {
                CancelTurn();
                return;
            }
            // Clockwise as seen by the user raises temperature.
            float angle = HandAngle();
            float delta = -Mathf.DeltaAngle(_previousAngle, angle);
            _previousAngle = angle;
            if (Mathf.Abs(delta) < .0001f) return;
            _unroundedValue = Math.Max(_min, Math.Min(_max, _unroundedValue + delta / SweepDegrees * (_max - _min)));
            _value = _unroundedValue == _min || _unroundedValue == _max ? _unroundedValue
                : Math.Max(_min, Math.Min(_max, _roundOrigin + Math.Round((_unroundedValue - _roundOrigin) / _step) * _step));
            ApplyVisual();
            if (Math.Abs(_value - _lastSent) > 1e-6)
            {
                _lastSent = _value;
                ValueChanged?.Invoke(_value);
            }
        }

        void ApplyVisual()
        {
            // A single-condition (reference) sample has no range: the pointer rests at the middle.
            float t = _max > _min ? (float)((_value - _min) / (_max - _min)) : 0.5f;
            // Unity rotates clockwise about +Z as seen by the user, so the pointer sweeps cold (lower left) to hot (lower right).
            _knob.localRotation = Quaternion.Euler(0, 0, -SweepDegrees / 2f + t * SweepDegrees) * Quaternion.Euler(-90f, 0, 0);
        }
    }

    // Pooled representative molecules of the chamber's sample compound, drawn only through the Why Lens (stencil).
    // Molecules always stay intact; only their spacing and speed change (CHEM03).
    public sealed class MoleculeField : MonoBehaviour
    {
        const int Count = 18;

        sealed class Molecule
        {
            public Transform View;
            public Vector3 Position;
            public Vector3 Velocity;
            public Vector3 Spin;
            public bool InVapor;
            public float EscapeTimer;
        }

        readonly List<Molecule> _molecules = new List<Molecule>();
        System.Random _random = new System.Random(7);
        bool _visible;
        bool _shown = true;
        float _progress;
        bool _evaporating;
        float _liquidLevel;
        bool _solid;

        // CHEM09 solid reference samples: molecules held in a packed, ordered stack that only vibrates. Illustrative.
        public bool Solid => _solid;

        LabContext _ctx;
        string _compoundId;

        public Transform Representative => _molecules.Count > 0 ? _molecules[0].View : null;
        // The compound currently drawn (water until a sample of another compound is shown).
        public string CompoundId => _compoundId;
        public XRSimpleInteractable RepresentativeHandle { get; private set; }
        public bool Revealing { get; set; }

        public static MoleculeField Create(LabContext ctx, Transform parent, ThermalChamber chamber)
        {
            var go = Shapes.Empty("Molecule Field", parent, new Vector3(0, 0.012f, 0));
            var field = go.AddComponent<MoleculeField>();
            field._ctx = ctx;
            for (int i = 0; i < Count; i++)
            {
                var view = Shapes.Empty(i == 0 ? "Representative Molecule" : "Molecule", go.transform).transform;
                var m = new Molecule { View = view, Spin = field.RandomVector(60f) };
                m.Position = field.RandomPointIn(0.05f);
                field._molecules.Add(m);
            }

            var handleGo = field._molecules[0].View.gameObject;
            handleGo.SetActive(false);
            var collider = handleGo.AddComponent<SphereCollider>();
            collider.radius = 0.02f / Mathf.Max(handleGo.transform.lossyScale.x, 1e-4f);
            field.RepresentativeHandle = handleGo.AddComponent<XRSimpleInteractable>();
            field.RepresentativeHandle.colliders.Add(collider);
            field.RepresentativeHandle.enabled = false;
            handleGo.SetActive(true);
            field.SetCompound(ctx.Content.Catalog.Find("water"));
            return field;
        }

        // Redraws every pooled molecule as the given compound. The molecule containers (and the representative's
        // grab handle) persist, so listeners registered on RepresentativeHandle stay valid.
        public void SetCompound(CompoundDefinition compound)
        {
            if (compound == null || compound.Id == _compoundId) return;
            _compoundId = compound.Id;
            for (int i = 0; i < _molecules.Count; i++)
            {
                var view = _molecules[i].View;
                for (int c = view.childCount - 1; c >= 0; c--) Destroy(view.GetChild(c).gameObject);
                BuildMolecule(_ctx, view, compound, i == 0);
            }
        }

        // Fits any molecule in the chamber: about 0.012 m per angstrom, shrunk for larger molecules. Illustrative.
        const float MaxScale = 0.012f;
        const float MaxExtent = 0.02f;

        static void BuildMolecule(LabContext ctx, Transform view, CompoundDefinition compound, bool highlight)
        {
            var center = Vector3.zero;
            foreach (var p in compound.Conformer.Positions.Values) center += new Vector3((float)p.X, (float)p.Y, (float)p.Z);
            center /= Mathf.Max(1, compound.Conformer.Positions.Count);
            float extent = 0f;
            foreach (var p in compound.Conformer.Positions.Values)
                extent = Mathf.Max(extent, (new Vector3((float)p.X, (float)p.Y, (float)p.Z) - center).magnitude);
            float scale = extent > 0f ? Mathf.Min(MaxScale, MaxExtent / extent) : MaxScale;
            float size = scale / MaxScale;

            // The representative highlights its first non-hydrogen atom, as water's oxygen was.
            string marked = compound.Graph.Atoms[0].Id;
            foreach (var atom in compound.Graph.Atoms)
                if (atom.Element != Element.H) { marked = atom.Id; break; }

            var positions = new Dictionary<string, Vector3>();
            foreach (var atom in compound.Graph.Atoms)
            {
                var p = compound.Conformer.Positions[atom.Id];
                var local = (new Vector3((float)p.X, (float)p.Y, (float)p.Z) - center) * scale;
                positions[atom.Id] = local;
                var mat = highlight && atom.Id == marked ? ctx.Theme.revealHighlight
                    : atom.Element == Element.O ? ctx.Theme.revealO
                    : atom.Element == Element.H ? ctx.Theme.revealH
                    : ctx.Theme.Reveal("atom " + atom.Element, LabTheme.AtomColor(atom.Element));
                float r = (atom.Element == Element.H ? 0.0035f : 0.0055f) * size;
                Shapes.Primitive(PrimitiveType.Sphere, SampleStructure.AtomLabel(atom), view, local, Vector3.one * r * 2f, mat);
            }
            foreach (var bond in compound.Graph.Bonds)
                SampleStructure.DrawBond(view, bond, positions[bond.AtomA], positions[bond.AtomB], ctx.Theme.revealBond, .001f * size);
        }

        public void SetState(bool visible, float progress, bool evaporating, float liquidLevel, bool solid = false)
        {
            _solid = solid;
            _visible = visible;
            _progress = progress;
            _evaporating = evaporating;
            _liquidLevel = liquidLevel;
        }

        void Update()
        {
            bool show = _visible && Revealing;
            if (_shown != show)
            {
                _shown = show;
                foreach (var m in _molecules) m.View.gameObject.SetActive(show);
            }
            if (!_visible) return;

            float dt = Time.deltaTime;
            if (_solid)
            {
                float jitter = LabMotion.Reduced ? 0.0002f : 0.0007f;
                for (int i = 0; i < _molecules.Count; i++)
                {
                    var m = _molecules[i];
                    m.InVapor = false;
                    int col = i % 3, depth = (i / 3) % 2, row = i / 6;
                    var home = new Vector3((col - 1) * 0.022f, 0.012f + row * 0.02f, (depth - 0.5f) * 0.022f + (row % 2) * 0.006f);
                    m.Position = home + RandomVector(jitter);
                    m.Velocity = Vector3.zero;
                    m.View.localPosition = m.Position;
                    m.View.localRotation = Quaternion.identity;
                }
                return;
            }
            int vaporTarget = Mathf.RoundToInt(_progress * Count);
            int vaporCount = 0;
            foreach (var m in _molecules) if (m.InVapor) vaporCount++;

            // Authored balance between liquid and vapor populations; keep the representative in view.
            for (int i = 1; i < _molecules.Count && vaporCount != vaporTarget; i++)
            {
                var m = _molecules[i];
                if (vaporCount < vaporTarget && !m.InVapor) { m.InVapor = true; m.Velocity = RandomVector(0.08f); vaporCount++; }
                else if (vaporCount > vaporTarget && m.InVapor && m.EscapeTimer <= 0f) { m.InVapor = false; vaporCount--; }
            }

            float liquidTop = Mathf.Max(_liquidLevel, 0.012f);
            for (int i = 0; i < _molecules.Count; i++)
            {
                var m = _molecules[i];
                // Evaporation below boiling: an occasional surface molecule escapes, then returns.
                if (_evaporating && !m.InVapor && m.EscapeTimer <= 0f && _random.NextDouble() < 0.15 * dt)
                {
                    m.InVapor = true;
                    m.EscapeTimer = 2.5f;
                    m.Velocity = new Vector3(0, 0.05f, 0) + RandomVector(0.02f);
                }
                if (m.EscapeTimer > 0f)
                {
                    m.EscapeTimer -= dt;
                    if (m.EscapeTimer <= 0f && i >= vaporTarget) m.InVapor = false;
                }

                float speed = (m.InVapor ? 0.08f : 0.012f) * (LabMotion.Reduced ? 0.35f : 1f);
                m.Velocity += RandomVector(speed * 2f) * dt;
                m.Velocity = Vector3.ClampMagnitude(m.Velocity, speed);
                m.Position += m.Velocity * dt;

                float top = m.InVapor ? ThermalChamber.Height - 0.01f : liquidTop;
                float bottom = 0.006f;
                if (m.Position.y > top) { m.Position.y = top; m.Velocity.y = -Mathf.Abs(m.Velocity.y); }
                if (m.Position.y < bottom) { m.Position.y = bottom; m.Velocity.y = Mathf.Abs(m.Velocity.y); }
                var flat = new Vector2(m.Position.x, m.Position.z);
                float maxR = ThermalChamber.Radius - 0.01f;
                if (flat.magnitude > maxR)
                {
                    flat = flat.normalized * maxR;
                    m.Position.x = flat.x;
                    m.Position.z = flat.y;
                    m.Velocity = Vector3.Reflect(m.Velocity, new Vector3(flat.x, 0, flat.y).normalized);
                }

                m.View.localPosition = m.Position;
                m.View.localRotation *= Quaternion.Euler(m.Spin * (dt * (LabMotion.Reduced ? 0.35f : 1f)));
            }
        }

        Vector3 RandomPointIn(float height)
        {
            float a = (float)(_random.NextDouble() * Math.PI * 2);
            float r = (float)Math.Sqrt(_random.NextDouble()) * (ThermalChamber.Radius - 0.012f);
            return new Vector3(Mathf.Cos(a) * r, 0.006f + (float)_random.NextDouble() * height, Mathf.Sin(a) * r);
        }

        Vector3 RandomVector(float magnitude) =>
            new Vector3((float)_random.NextDouble() - 0.5f, (float)_random.NextDouble() - 0.5f, (float)_random.NextDouble() - 0.5f) * 2f * magnitude;
    }

    // Shared sample rendering keeps bond order and ionic associations consistent in the
    // chamber and its enlarged inspection copy. Coordinates are local to the supplied view.
    public static class SampleStructure
    {
        public static string AtomLabel(Atom atom)
        {
            if (atom.Charge == 0) return atom.Element.ToString();
            string magnitude = Math.Abs(atom.Charge) == 1 ? "" : Math.Abs(atom.Charge).ToString();
            return atom.Element + "<sup>" + magnitude + (atom.Charge > 0 ? "+" : "-") + "</sup>";
        }

        public static void DrawBond(Transform parent, Bond bond, Vector3 from, Vector3 to, Material material, float width)
        {
            if (bond.Kind == BondKind.Ionic)
            {
                var association = Shapes.Empty("Ionic association", parent).transform;
                for (int i = 1; i <= 5; i++)
                    Shapes.Primitive(PrimitiveType.Sphere, "Association dot", association, Vector3.Lerp(from, to, i / 6f),
                        Vector3.one * width * 1.4f, material);
                return;
            }
            int order = Math.Max(1, bond.Order);
            var side = Vector3.Cross(to - from, Vector3.forward).normalized;
            if (side.sqrMagnitude < .001f) side = Vector3.Cross(to - from, Vector3.up).normalized;
            for (int i = 0; i < order; i++)
            {
                var offset = side * ((i - (order - 1) * .5f) * width * 3f);
                var line = Shapes.Primitive(PrimitiveType.Cylinder, "Bond", parent, Vector3.zero, Vector3.one, material).transform;
                Shapes.Span(line, parent.TransformPoint(from + offset), parent.TransformPoint(to + offset), width);
            }
        }
    }
}
