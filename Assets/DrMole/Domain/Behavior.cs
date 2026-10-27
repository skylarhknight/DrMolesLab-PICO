using System;
using System.Collections.Generic;

namespace DrMole.Domain
{
    // Internal units: kelvin and pascal. Convert to °C only for display.
    public readonly struct Conditions
    {
        public readonly double TemperatureK;
        public readonly double PressurePa;

        public Conditions(double temperatureK, double pressurePa)
        {
            TemperatureK = temperatureK;
            PressurePa = pressurePa;
        }

        public double TemperatureC => TemperatureK - 273.15;
    }

    public enum FactKind
    {
        // Value taken from a cited measurement.
        Measured,
        // Authored presentation parameter; labeled non-quantitative.
        Illustration,
        // Qualitative teaching claim.
        Claim,
    }

    public sealed class Fact
    {
        public string Key { get; }
        public FactKind Kind { get; }
        public double? Value { get; }
        public string Unit { get; }
        public string Text { get; }
        public string Conditions { get; }
        public string SourceRef { get; }

        public Fact(string key, FactKind kind, double? value, string unit, string text, string conditions, string sourceRef)
        {
            Key = key;
            Kind = kind;
            Value = value;
            Unit = unit;
            Text = text;
            Conditions = conditions;
            SourceRef = sourceRef;
        }
    }

    // Append only: discovery entries store the numeric value.
    public enum Phase { Liquid, Boiling, Vapor, Solid }

    public sealed class BehaviorState
    {
        public Phase Phase { get; }
        // True below the transition: surface molecules escape (evaporation) without boiling. CHEM03.
        public bool Evaporating { get; }
        // Molecules always stay intact in this profile kind. CHEM03.
        public bool MoleculesIntact => true;

        public BehaviorState(Phase phase, bool evaporating)
        {
            Phase = phase;
            Evaporating = evaporating;
        }
    }

    // Liquid-vapor: authored, reversible demonstration at one fixed pressure (FEATURES F05).
    // Reference-phase: comparison substances shown only at their reference conditions (FEATURES scope boundary).
    public sealed class BehaviorProfile
    {
        public const string LiquidVaporKind = "liquid-vapor";
        public const string ReferencePhaseKind = "reference-phase";

        public string Id { get; }
        public int Version { get; }
        public string Kind { get; }
        public double MinTemperatureK { get; }
        public double MaxTemperatureK { get; }
        public double PressurePa { get; }
        public double TransitionTemperatureK { get; }
        public double TransitionBandK { get; }
        // Reference-phase only (CHEM09): the sourced melting point, or NaN when the profile has none.
        public double MeltingTemperatureK { get; }
        public IReadOnlyDictionary<string, Conditions> Presets { get; }
        public IReadOnlyList<Fact> Facts { get; }
        public IReadOnlyList<string> SourceRefs { get; }
        public ReviewState ReviewState { get; }
        public Verification Verification { get; }

        public BehaviorProfile(string id, int version, string kind, double minK, double maxK, double pressurePa,
            double transitionK, double transitionBandK, IDictionary<string, Conditions> presets,
            IReadOnlyList<Fact> facts, IReadOnlyList<string> sourceRefs, ReviewState reviewState,
            Verification verification = null)
        {
            if (kind != LiquidVaporKind && kind != ReferencePhaseKind)
                throw new ArgumentException($"Unsupported profile kind '{kind}'.", nameof(kind));
            // A reference profile is a single condition point; an adjustable one needs a range.
            if (kind == LiquidVaporKind ? !(minK < maxK) : !(minK <= maxK))
                throw new ArgumentException("Operating envelope is empty.");
            Id = id;
            Version = version;
            Kind = kind;
            MinTemperatureK = minK;
            MaxTemperatureK = maxK;
            PressurePa = pressurePa;
            TransitionTemperatureK = transitionK;
            TransitionBandK = transitionBandK;
            Presets = new Dictionary<string, Conditions>(presets);
            Facts = facts ?? Array.Empty<Fact>();
            MeltingTemperatureK = FindFact("melting-point")?.Value ?? double.NaN;
            SourceRefs = sourceRefs ?? Array.Empty<string>();
            ReviewState = reviewState;
            Verification = verification;
        }

        // Only liquid-vapor samples accept temperature changes.
        public bool Adjustable => Kind == LiquidVaporKind;

        public bool InEnvelope(Conditions c) =>
            !double.IsNaN(c.TemperatureK) && !double.IsInfinity(c.TemperatureK)
            && c.TemperatureK >= MinTemperatureK && c.TemperatureK <= MaxTemperatureK
            && Math.Abs(c.PressurePa - PressurePa) < 0.5;

        // Deterministic for its inputs.
        public BehaviorState Evaluate(Conditions c)
        {
            double t = c.TemperatureK;
            if (Kind == ReferencePhaseKind)
            {
                // CHEM09: solid below the sourced melting point. Sublimers (CO2) have no melting point at 1 atm.
                if (!double.IsNaN(MeltingTemperatureK) && t < MeltingTemperatureK)
                    return new BehaviorState(Phase.Solid, evaporating: false);
                return new BehaviorState(t < TransitionTemperatureK ? Phase.Liquid : Phase.Vapor, evaporating: false);
            }
            if (t < TransitionTemperatureK - TransitionBandK) return new BehaviorState(Phase.Liquid, evaporating: true);
            if (t > TransitionTemperatureK + TransitionBandK) return new BehaviorState(Phase.Vapor, evaporating: false);
            return new BehaviorState(Phase.Boiling, evaporating: true);
        }

        public Fact FindFact(string key)
        {
            foreach (var fact in Facts)
                if (fact.Key == key) return fact;
            return null;
        }
    }
}
