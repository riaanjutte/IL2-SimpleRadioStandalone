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

        [TestMethod]
        public void FullStrengthMixIsExactlyTheEffect()
        {
            var random = new System.Random(38);
            for (var i = 0; i < 10000; i++)
            {
                var clean = random.NextDouble() * 2 - 1;
                var effected = random.NextDouble() * 2 - 1;

                Assert.AreEqual(effected, RadioEffectStrength.Mix(clean, effected, 1.0f), 0);
            }
        }

        [TestMethod]
        public void AxisRestingNearAStepLineDoesNotFlip()
        {
            // The line between 50% and 60% is at 0.5; a step is 1/9 of the axis, so a quarter step is about 0.028.
            Assert.AreEqual(0.5f, RadioEffectStrength.FromAxis(0.52f, 0.5f), Tolerance);
            Assert.AreEqual(0.6f, RadioEffectStrength.FromAxis(0.53f, 0.5f), Tolerance);
            Assert.AreEqual(0.6f, RadioEffectStrength.FromAxis(0.48f, 0.6f), Tolerance);
            Assert.AreEqual(0.5f, RadioEffectStrength.FromAxis(0.47f, 0.6f), Tolerance);

            // Jitter of 0.04 back and forth across the line never changes the step.
            var strength = 0.5f;
            var changes = 0;
            for (var i = 0; i < 100; i++)
            {
                var next = RadioEffectStrength.FromAxis(i % 2 == 0 ? 0.48f : 0.52f, strength);
                if (RadioEffectStrength.Percent(next) != RadioEffectStrength.Percent(strength))
                {
                    changes++;
                }

                strength = next;
            }

            Assert.AreEqual(0, changes);
        }

        [TestMethod]
        public void AxisWithHysteresisStillReachesEveryStep()
        {
            var strength = 0.5f;
            var reached = new System.Collections.Generic.HashSet<int>();
            for (var position = 0; position <= 1000; position++)
            {
                strength = RadioEffectStrength.FromAxis(position / 1000f, strength);
                reached.Add(RadioEffectStrength.Percent(strength));
            }

            Assert.AreEqual(1.0f, strength, Tolerance);
            for (var position = 1000; position >= 0; position--)
            {
                strength = RadioEffectStrength.FromAxis(position / 1000f, strength);
                reached.Add(RadioEffectStrength.Percent(strength));
            }

            Assert.AreEqual(0.1f, strength, Tolerance);
            Assert.AreEqual(10, reached.Count);
        }
    }
}
