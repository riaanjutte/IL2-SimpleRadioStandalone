using System;
using System.Linq;
using Ciribob.IL2.SimpleRadio.Standalone.Client.DSP;
using Ciribob.IL2.SimpleRadio.Standalone.Client.Settings;
using MathNet.Filtering;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NAudio.Wave;

namespace Ciribob.IL2.SimpleRadio.Standalone.Common.Tests.Audio
{
    [TestClass]
    public class RadioEffectBandpassTests
    {
        private const int SampleRate = 16000;

        // The comb notches sit at odd multiples of 125 Hz, so a 62.5 Hz grid lands on every notch and every peak.
        private static readonly double[] SpeechBand =
            Enumerable.Range(0, 47).Select(step => 600 + step * 62.5).ToArray();

        [TestMethod]
        public void TheFiltersDelayTheVoiceByDelaySamples()
        {
            var bandpass = new RadioEffectBandpass(SampleRate, true);
            var response = Enumerable.Range(0, 200)
                .Select(n => Math.Abs(bandpass.Process(n == 0 ? 1 : 0, n == 0 ? 1 : 0, 1.0f)))
                .ToArray();

            Assert.AreEqual(RadioEffectBandpass.DelaySamples, Array.IndexOf(response, response.Max()));
        }

        [TestMethod]
        public void LowerStrengthHasNoNotchesAcrossTheSpeechBand()
        {
            foreach (var strength in new[] { 0.3f, 0.5f, 0.7f, 0.9f })
            {
                foreach (var frequency in SpeechBand)
                {
                    var bandpass = new RadioEffectBandpass(SampleRate, true);
                    var gain = SineGainDb(frequency, (clean, n) => bandpass.Process(clean, clean, strength));

                    // Before the clean voice was delayed, 625 Hz at 50% was 16 dB down and 2,875 Hz 56 dB down.
                    Assert.IsTrue(gain > -5, $"{frequency} Hz at {strength:P0} was {gain:F1} dB.");
                }
            }
        }

        [TestMethod]
        public void FullStrengthIsExactlyTheFiltersAsBefore()
        {
            var bandpass = new RadioEffectBandpass(SampleRate, true);
            var filters = new[]
            {
                OnlineFilter.CreateBandpass(ImpulseResponse.Finite, SampleRate, 560, 3900),
                OnlineFilter.CreateBandpass(ImpulseResponse.Finite, SampleRate, 100, 4500)
            };
            var random = new Random(38);

            for (var n = 0; n < 10000; n++)
            {
                var clean = random.NextDouble() * 2 - 1;
                var expected = clean;
                foreach (var filter in filters)
                {
                    expected = Math.Max(-1.0, Math.Min(1.0, filter.ProcessSample(expected)));
                }

                Assert.AreEqual(expected, bandpass.Process(clean, clean, 1.0f), 0, $"Sample {n} differs.");
            }
        }

        [TestMethod]
        public void TheMicPreviewHasNoNotchesAtHalfStrength()
        {
            var profileSettings = GlobalSettingsStore.Instance.ProfileSettingsStore;
            var effects = profileSettings.GetClientSettingBool(ProfileSettingsKeys.RadioEffects);
            var clipping = profileSettings.GetClientSettingBool(ProfileSettingsKeys.RadioEffectsClipping);
            var strength = profileSettings.GetClientSetting(ProfileSettingsKeys.RadioEffectsStrength).RawValue;
            try
            {
                profileSettings.SetClientSetting(ProfileSettingsKeys.RadioEffects, true);
                profileSettings.SetClientSetting(ProfileSettingsKeys.RadioEffectsClipping, false);
                profileSettings.SetClientSetting(ProfileSettingsKeys.RadioEffectsStrength, "0.5");

                foreach (var frequency in new[] { 625.0, 875.0, 1125.0, 2875.0 })
                {
                    var sine = new SineProvider(frequency);
                    var filter = new RadioFilter(sine);
                    var buffer = new float[1];
                    var gain = SineGainDb(frequency, (clean, n) =>
                    {
                        filter.Read(buffer, 0, 1);
                        return buffer[0];
                    });

                    Assert.IsTrue(gain > -5, $"{frequency} Hz was {gain:F1} dB.");
                }
            }
            finally
            {
                profileSettings.SetClientSetting(ProfileSettingsKeys.RadioEffects, effects);
                profileSettings.SetClientSetting(ProfileSettingsKeys.RadioEffectsClipping, clipping);
                profileSettings.SetClientSetting(ProfileSettingsKeys.RadioEffectsStrength, strength);
            }
        }

        /// <summary>The loudness of a quiet sine after processing, against the sine itself, once the filters have filled.</summary>
        private static double SineGainDb(double frequency, Func<double, int, double> process)
        {
            const int settle = 1000;
            const int measure = 8000;
            double input = 0, output = 0;
            for (var n = 0; n < settle + measure; n++)
            {
                var clean = Sine(frequency, n);
                var processed = process(clean, n);
                if (n >= settle)
                {
                    input += clean * clean;
                    output += processed * processed;
                }
            }

            return 10 * Math.Log10(output / input);
        }

        private static double Sine(double frequency, int n)
        {
            return 0.1 * Math.Sin(2 * Math.PI * frequency * (n + 0.5) / SampleRate);
        }

        private class SineProvider : ISampleProvider
        {
            private readonly double _frequency;
            private int _position;

            public SineProvider(double frequency)
            {
                _frequency = frequency;
            }

            public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, 1);

            public int Read(float[] buffer, int offset, int count)
            {
                for (var i = 0; i < count; i++)
                {
                    buffer[offset + i] = (float) Sine(_frequency, _position++);
                }

                return count;
            }
        }
    }
}
