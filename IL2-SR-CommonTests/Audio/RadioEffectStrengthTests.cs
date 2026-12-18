using Ciribob.IL2.SimpleRadio.Standalone.Client.DSP;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Ciribob.IL2.SimpleRadio.Standalone.Common.Tests.Audio
{
    [TestClass]
    public class RadioEffectStrengthTests
    {
        private const double Tolerance = 1e-6;

        [TestMethod]
        public void FullStrengthIsTheEffectAsBefore()
        {
            Assert.AreEqual(0.3, RadioEffectStrength.Mix(0.8, 0.3, 1.0f), Tolerance);
            Assert.AreEqual(4000 / 32768.0, RadioEffectStrength.ClipLevel(1.0f), Tolerance);
        }

        [TestMethod]
        public void LowerStrengthBlendsTowardsTheCleanVoice()
        {
            Assert.AreEqual(0.55, RadioEffectStrength.Mix(0.8, 0.3, 0.5f), Tolerance);
            Assert.AreEqual(0.75, RadioEffectStrength.Mix(0.8, 0.3, 0.1f), Tolerance);
        }

        [TestMethod]
        public void ClippingEasesAsStrengthFalls()
        {
            var previous = RadioEffectStrength.ClipLevel(1.0f);
            for (var step = 9; step >= 1; step--)
            {
                var level = RadioEffectStrength.ClipLevel(step / 10f);
                Assert.IsTrue(level > previous, $"Clip level must rise as strength falls; at {step / 10f} it was {level}.");
                Assert.IsTrue(level <= 1.0);
                previous = level;
            }
        }

        [TestMethod]
        public void MissingOrUnreadableSettingIsTheFullEffect()
        {
            Assert.AreEqual(1.0f, RadioEffectStrength.Parse(null));
            Assert.AreEqual(1.0f, RadioEffectStrength.Parse(""));
            Assert.AreEqual(1.0f, RadioEffectStrength.Parse("not a number"));
            Assert.AreEqual(1.0f, RadioEffectStrength.Parse("NaN"));
        }

        [TestMethod]
        public void StoredSettingIsReadInvariantAndKeptInRange()
        {
            Assert.AreEqual(0.6f, RadioEffectStrength.Parse("0.6"), Tolerance);
            Assert.AreEqual(0.1f, RadioEffectStrength.Parse("0"), Tolerance);
            Assert.AreEqual(1.0f, RadioEffectStrength.Parse("3"), Tolerance);
            Assert.AreEqual("0.6", RadioEffectStrength.Format(0.6f));
            Assert.AreEqual(0.6f, RadioEffectStrength.Parse(RadioEffectStrength.Format(0.6f)), Tolerance);
        }

        [TestMethod]
        public void KeyPressesStepByTenPercentAndStopAtTheEnds()
        {
            Assert.AreEqual(0.9f, RadioEffectStrength.StepBy(1.0f, -1), Tolerance);
            Assert.AreEqual(1.0f, RadioEffectStrength.StepBy(1.0f, 1), Tolerance);
            Assert.AreEqual(0.1f, RadioEffectStrength.StepBy(0.1f, -1), Tolerance);
            Assert.AreEqual(0.5f, RadioEffectStrength.StepBy(0.42f, 1), Tolerance);
        }

        [TestMethod]
        public void TenStepsDownFromFullStopsAtTheMinimum()
        {
            var strength = 1.0f;
            for (var i = 0; i < 20; i++)
            {
                strength = RadioEffectStrength.StepBy(strength, -1);
            }

            Assert.AreEqual(RadioEffectStrength.Minimum, strength, Tolerance);
            Assert.AreEqual(10, RadioEffectStrength.Percent(strength));
        }

        [TestMethod]
        public void AxisCoversTheWholeRangeInTenPercentSteps()
        {
            Assert.AreEqual(0.1f, RadioEffectStrength.FromAxis(0f), Tolerance);
            Assert.AreEqual(1.0f, RadioEffectStrength.FromAxis(1f), Tolerance);
            Assert.AreEqual(0.6f, RadioEffectStrength.FromAxis(0.56f), Tolerance);
            Assert.AreEqual(0.5f, RadioEffectStrength.FromAxis(0.44f), Tolerance);
            Assert.AreEqual(0.1f, RadioEffectStrength.FromAxis(-0.5f), Tolerance);
            Assert.AreEqual(1.0f, RadioEffectStrength.FromAxis(float.NaN), Tolerance);

            var steps = new System.Collections.Generic.HashSet<int>();
            for (var position = 0; position <= 1000; position++)
            {
                steps.Add(RadioEffectStrength.Percent(RadioEffectStrength.FromAxis(position / 1000f)));
            }

            Assert.AreEqual(10, steps.Count);
        }
    }
}
