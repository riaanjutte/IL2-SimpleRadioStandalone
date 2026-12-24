using System.Diagnostics;
using System.Threading;
using Ciribob.IL2.SimpleRadio.Standalone.Client.DSP;
using Ciribob.IL2.SimpleRadio.Standalone.Client.Settings;
using Ciribob.IL2.SimpleRadio.Standalone.Client.Utils;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Ciribob.IL2.SimpleRadio.Standalone.Common.Tests.Utils
{
    [TestClass]
    public class RadioHelperRadioEffectTests
    {
        private readonly ProfileSettingsStore _profileSettings = GlobalSettingsStore.Instance.ProfileSettingsStore;
        private string _strength;
        private bool _effects;

        [TestInitialize]
        public void TestInitialize()
        {
            _strength = _profileSettings.GetClientSetting(ProfileSettingsKeys.RadioEffectsStrength).RawValue;
            _effects = _profileSettings.GetClientSettingBool(ProfileSettingsKeys.RadioEffects);

            // On, so the axis says nothing and no readout outlives the test.
            _profileSettings.SetClientSetting(ProfileSettingsKeys.RadioEffects, true);
            _profileSettings.SetClientSetting(ProfileSettingsKeys.RadioEffectsStrength, "0.5");
        }

        [TestCleanup]
        public void TestCleanup()
        {
            _profileSettings.SetClientSetting(ProfileSettingsKeys.RadioEffectsStrength, _strength);
            _profileSettings.SetClientSetting(ProfileSettingsKeys.RadioEffects, _effects);
        }

        [TestMethod]
        public void KeyPressesAreSavedInTheOrderTheyWerePressed()
        {
            var expected = 0.5f;
            for (var i = 0; i < 30; i++)
            {
                // Up, up, down: any other order ends somewhere else, as the strength stops at 100%.
                if (i % 3 == 2)
                {
                    RadioHelper.RadioEffectStrengthDown();
                    expected = RadioEffectStrength.StepBy(expected, -1);
                }
                else
                {
                    RadioHelper.RadioEffectStrengthUp();
                    expected = RadioEffectStrength.StepBy(expected, 1);
                }
            }

            AssertStrengthSettlesAt(RadioEffectStrength.Format(expected));
        }

        [TestMethod]
        public void AnAxisJitteringOnAStepLineKeepsItsStep()
        {
            // 0.52 is just past the line between 50% and 60%. Without the hysteresis the last one would move to 60%,
            // and the key press after it to 70%.
            for (var i = 0; i < 20; i++)
            {
                RadioHelper.SetRadioEffectStrengthFromAxis(i % 2 == 0 ? 0.48f : 0.52f);
            }

            RadioHelper.RadioEffectStrengthUp();

            AssertStrengthSettlesAt("0.6");
        }

        /// <summary>The changes are saved off the calling thread, so wait for the value and check nothing follows it.</summary>
        private void AssertStrengthSettlesAt(string expected)
        {
            var timer = Stopwatch.StartNew();
            while (Strength() != expected && timer.ElapsedMilliseconds < 10000)
            {
                Thread.Sleep(20);
            }

            Thread.Sleep(300);
            Assert.AreEqual(expected, Strength());
        }

        private string Strength()
        {
            return _profileSettings.GetClientSetting(ProfileSettingsKeys.RadioEffectsStrength).RawValue;
        }
    }
}
