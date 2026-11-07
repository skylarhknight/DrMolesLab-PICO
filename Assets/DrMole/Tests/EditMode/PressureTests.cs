using DrMole.Application;
using DrMole.Content;
using DrMole.Domain;
using NUnit.Framework;

namespace DrMole.Tests
{
    // F05 variable pressure for water: boiling point from the NIST (S14) Antoine fits, anchored to the measured
    // 373.17 K at 101.325 kPa; other liquids stay at fixed pressure.
    public class PressureTests
    {
        LabContent _content;
        SampleService _samples;

        [SetUp]
        public void SetUp()
        {
            _content = ContentLoader.LoadBundled();
            _samples = new SampleService(_content.Catalog, _content.Profiles, new ContentPolicy(false));
        }

        BehaviorProfile Water => _content.Profile("water-liquid-vapor");

        string WaterSample()
        {
            var g = _content.Catalog.Find("water").Graph;
            var result = _samples.Create(new ModelSnapshot(g.Atoms, g.Bonds), "room");
            Assert.IsTrue(result.Ok, result.Detail);
            return result.Sample.Id;
        }

        [Test]
        public void BoilingPoint_FallsWithPressure_AndMatchesTheMeasurementAtOneAtmosphere()
        {
            Assert.IsTrue(Water.PressureAdjustable);
            Assert.AreEqual(373.17, Water.TransitionAt(101325), 1e-9);
            // Raw fit at 1 atm: 373.149 K, 0.02 K from the measured value.
            Assert.AreEqual(373.149, Water.Pressure.FitTemperature(101325), 0.002);
            // 25 kPa: the 334-363 K fit gives 338.13 K, anchored 338.15 K (about 65 °C).
            Assert.AreEqual(338.15, Water.TransitionAt(25000), 0.02);
            Assert.AreEqual(354.6, Water.TransitionAt(50000), 0.2);
            Assert.Less(Water.TransitionAt(40000), Water.TransitionAt(70000));
        }

        [Test]
        public void ReducedPressure_BoilsWaterAt70C()
        {
            var id = WaterSample();
            Assert.IsTrue(_samples.SetTemperature(id, 343.15).Ok);
            Assert.AreEqual(Phase.Liquid, _samples.Find(id).BehaviorState.Phase, "70 °C at 1 atm: liquid");
            var low = _samples.SetPressure(id, 25000);
            Assert.IsTrue(low.Ok, low.Detail);
            Assert.AreEqual(Phase.Vapor, low.Sample.BehaviorState.Phase, "70 °C at 25 kPa: past boiling");
            Assert.AreEqual(343.15, low.Sample.Conditions.TemperatureK, 1e-9, "Temperature kept");
            Assert.IsTrue(_samples.SetPressure(id, 101325).Ok);
            Assert.AreEqual(Phase.Liquid, _samples.Find(id).BehaviorState.Phase, "Reversible");
        }

        [Test]
        public void OutOfRange_AndFixedPressureProfiles_AreRefused()
        {
            var id = WaterSample();
            Assert.AreEqual(ErrorCode.OutOfRange, _samples.SetPressure(id, 10000).Error);
            Assert.AreEqual(ErrorCode.OutOfRange, _samples.SetPressure(id, 120000).Error);
            var g = _content.Catalog.Find("methanol").Graph;
            var methanol = _samples.Create(new ModelSnapshot(g.Atoms, g.Bonds), "room").Sample.Id;
            Assert.AreEqual(ErrorCode.UnsupportedOperation, _samples.SetPressure(methanol, 50000).Error);
            Assert.IsFalse(_content.Profile("methanol-reference").PressureAdjustable);
        }

        [Test]
        public void Profile_RejectsFitsThatDoNotCoverTheRange()
        {
            // The 344-373 K fit alone cannot reach 1 kPa (water would boil far below 344 K there).
            var fits = new[] { new AntoineFit(344, 373, 5.08354, 1663.125, -45.622) };
            Assert.Throws<System.ArgumentException>(() => new BehaviorProfile("x", 1, BehaviorProfile.LiquidVaporKind, 283.15, 383.15,
                101325, 373.17, 0.5, new System.Collections.Generic.Dictionary<string, Conditions>(), null, null, ReviewState.Verified,
                null, new PressureRange(1000, 101325, fits)));
        }
    }
}
