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

    // One Antoine vapor-pressure fit: log10(P / bar) = A - B / (T / K + C), valid from MinK to MaxK.
    public sealed class AntoineFit
    {
        public double MinK { get; }
        public double MaxK { get; }
        public double A { get; }
        public double B { get; }
        public double C { get; }

        public AntoineFit(double minK, double maxK, double a, double b, double c)
        {
            if (!(minK < maxK) || !(b > 0)) throw new ArgumentException("Invalid Antoine fit.");
            MinK = minK;
            MaxK = maxK;
            A = a;
            B = b;
            C = c;
        }

        // The temperature at which the vapor pressure equals pressurePa (the boiling point at that pressure).
        public double TemperatureAt(double pressurePa) => B / (A - Math.Log10(pressurePa / 1e5)) - C;
    }

    // F05 variable pressure: a sealed chamber whose gas pressure over the liquid is set between MinPa and MaxPa.
    // The boiling point at a pressure comes from the sourced vapor-pressure fits, shifted so the profile's measured
    // boiling point holds exactly at its reference pressure (the fits and the measurement agree to about 0.02 K).
    public sealed class PressureRange
    {
        public double MinPa { get; }
        public double MaxPa { get; }
        public IReadOnlyList<AntoineFit> Fits { get; }

        public PressureRange(double minPa, double maxPa, IReadOnlyList<AntoineFit> fits)
        {
            if (!(minPa > 0) || !(minPa < maxPa) || fits == null || fits.Count == 0)
                throw new ArgumentException("Invalid pressure range.");
            MinPa = minPa;
            MaxPa = maxPa;
            Fits = fits;
        }

        // A fit is used at most this far outside its stated temperature range (water's 344-373 K fit reaches
        // 373.149 K at 101.325 kPa). Anything further is refused rather than extrapolated.
        public const double EdgeToleranceK = 0.5;

        // First fit (content order) whose own range, with the edge tolerance, contains the result; NaN when none does.
        public double FitTemperature(double pressurePa)
        {
            foreach (var fit in Fits)
            {
                double t = fit.TemperatureAt(pressurePa);
                if (t >= fit.MinK - EdgeToleranceK && t <= fit.MaxK + EdgeToleranceK) return t;
            }
            return double.NaN;
        }

        public bool Contains(double pressurePa) => pressurePa >= MinPa - 0.5 && pressurePa <= MaxPa + 0.5;
    }

    // Liquid-vapor: authored, reversible demonstration at one fixed pressure, or over a sourced pressure range (F05).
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
        // F05: null for fixed-pressure profiles.
        public PressureRange Pressure { get; }
        public bool PressureAdjustable => Pressure != null && Adjustable;

        public BehaviorProfile(string id, int version, string kind, double minK, double maxK, double pressurePa,
            double transitionK, double transitionBandK, IDictionary<string, Conditions> presets,
            IReadOnlyList<Fact> facts, IReadOnlyList<string> sourceRefs, ReviewState reviewState,
            Verification verification = null, PressureRange pressure = null)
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
            Pressure = pressure;
            if (pressure != null)
            {
                if (kind != LiquidVaporKind) throw new ArgumentException("Only liquid-vapor profiles can vary pressure.");
                if (!pressure.Contains(pressurePa)) throw new ArgumentException("Reference pressure lies outside the pressure range.");
                foreach (var p in new[] { pressure.MinPa, pressure.MaxPa, pressurePa })
                    if (double.IsNaN(pressure.FitTemperature(p)))
                        throw new ArgumentException($"No vapor-pressure fit covers {p:0} Pa.");
            }
        }

        // The boiling (transition) temperature at a pressure: the measured value at the reference pressure, otherwise
        // the vapor-pressure estimate anchored to it.
        public double TransitionAt(double pressurePa)
        {
            if (Pressure == null || Math.Abs(pressurePa - PressurePa) < 0.5) return TransitionTemperatureK;
            return TransitionTemperatureK + Pressure.FitTemperature(pressurePa) - Pressure.FitTemperature(PressurePa);
        }

        // Only liquid-vapor samples accept temperature changes.
        public bool Adjustable => Kind == LiquidVaporKind;

        public bool InEnvelope(Conditions c) =>
            !double.IsNaN(c.TemperatureK) && !double.IsInfinity(c.TemperatureK)
            && c.TemperatureK >= MinTemperatureK && c.TemperatureK <= MaxTemperatureK
            && !double.IsNaN(c.PressurePa) && !double.IsInfinity(c.PressurePa)
            && (Pressure != null ? Pressure.Contains(c.PressurePa) : Math.Abs(c.PressurePa - PressurePa) < 0.5);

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
            double boil = TransitionAt(c.PressurePa);
            if (t < boil - TransitionBandK) return new BehaviorState(Phase.Liquid, evaporating: true);
            if (t > boil + TransitionBandK) return new BehaviorState(Phase.Vapor, evaporating: false);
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
