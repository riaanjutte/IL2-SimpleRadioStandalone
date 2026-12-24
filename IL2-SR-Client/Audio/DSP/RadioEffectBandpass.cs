using System.Linq;
using MathNet.Filtering;
using MathNet.Filtering.FIR;

namespace Ciribob.IL2.SimpleRadio.Standalone.Client.DSP
{
    /// <summary>
    /// The radio voice effect's two bandpass filters, blended with the clean voice by strength. The filters delay
    /// the voice, so the clean voice is delayed by as much before the two are mixed. Otherwise they cancel each
    /// other every 250 Hz below full strength and the voice sounds hollow.
    /// </summary>
    public class RadioEffectBandpass
    {
        // Each linear-phase bandpass delays the voice by half its length, 32 samples, so the two together delay it by 64.
        public const int DelaySamples = 64;

        private readonly OnlineFilter[] _filters;
        private readonly OnlineFirFilter _cleanDelay =
            new OnlineFirFilter(Enumerable.Repeat(0.0, DelaySamples).Concat(new[] { 1.0 }).ToArray());
        private readonly bool _clipEachFilter;

        /// <param name="clipEachFilter">Limits each filter's output to full scale, as received radio audio always has.</param>
        public RadioEffectBandpass(int sampleRate, bool clipEachFilter)
        {
            /**
             * From Coug4r
             * Apart from adding noise i'm only doing 3 things in this order:
                - Custom clipping (which basicly creates the overmodulation effect)
                - Run the audio through bandpass filter 1
                - Run the audio through bandpass filter 2

                These are the values i use for the bandpass filters:
                1 - low 560, high 3900
                2 - low 100, high 4500

             */
            _filters = new[]
            {
                OnlineFilter.CreateBandpass(ImpulseResponse.Finite, sampleRate, 560, 3900),
                OnlineFilter.CreateBandpass(ImpulseResponse.Finite, sampleRate, 100, 4500)
            };
            _clipEachFilter = clipEachFilter;
        }

        /// <param name="clean">The voice before the effect.</param>
        /// <param name="clipped">The voice after the overmodulation clipping, which goes through the filters.</param>
        public double Process(double clean, double clipped, float strength)
        {
            var audio = clipped;
            foreach (var filter in _filters)
            {
                audio = filter.ProcessSample(audio);

                if (double.IsNaN(audio))
                {
                    audio = clean;
                }
                else if (_clipEachFilter)
                {
                    if (audio > 1.0)
                        audio = 1.0;
                    if (audio < -1.0)
                        audio = -1.0;
                }
            }

            // Run for every sample, even at full strength, so the delay stays in step with the filters.
            var delayedClean = _cleanDelay.ProcessSample(clean);

            return RadioEffectStrength.Mix(delayedClean, audio, strength);
        }
    }
}
