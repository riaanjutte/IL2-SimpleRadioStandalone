using System;
using System.Globalization;

namespace Ciribob.IL2.SimpleRadio.Standalone.Client.DSP
{
    /// <summary>
    /// How much of the radio voice effect is heard: 1 is the full effect, lower values blend the filtered
    /// voice with the clean one and clip less, so loud speakers stay readable.
    /// </summary>
    public static class RadioEffectStrength
    {
        public const float Minimum = 0.1f;
        public const float Maximum = 1.0f;
        public const float Default = 1.0f;
        public const float Step = 0.1f;

        // The clipping level at full strength, as the effect has always used.
        public const double FullStrengthClipLevel = 4000 / 32768.0;

        public static float Clamp(float strength)
        {
            if (float.IsNaN(strength))
            {
                return Default;
            }

            return Math.Max(Minimum, Math.Min(Maximum, strength));
        }

        /// <summary>A stored setting, or the full effect when it is missing or unreadable.</summary>
        public static float Parse(string raw)
        {
            float strength;
            if (string.IsNullOrWhiteSpace(raw) ||
                !float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out strength))
            {
                return Default;
            }

            return Clamp(strength);
        }

        public static string Format(float strength)
        {
            return Clamp(strength).ToString("0.0#", CultureInfo.InvariantCulture);
        }

        /// <summary>Moves by whole steps, so a value set by the slider falls back in line with the key presses.</summary>
        public static float StepBy(float current, int steps)
        {
            return Clamp((float) Math.Round(Clamp(current) / Step + steps) * Step);
        }

        /// <summary>
        /// An axis position from 0 to 1 spread over the whole range in whole steps, like the slider, so a sweep
        /// changes the setting (and saves the profile) at most once per step.
        /// </summary>
        public static float FromAxis(float position)
        {
            if (float.IsNaN(position))
            {
                return Default;
            }

            position = Math.Max(0f, Math.Min(1f, position));
            var strength = Minimum + position * (Maximum - Minimum);
            return Clamp((float) Math.Round(strength / Step, MidpointRounding.AwayFromZero) * Step);
        }

        public static int Percent(float strength)
        {
            return (int) Math.Round(Clamp(strength) * 100);
        }

        /// <summary>Clips at the original level at full strength, rising to no clipping as strength falls to zero.</summary>
        public static double ClipLevel(float strength)
        {
            return FullStrengthClipLevel + (1.0 - FullStrengthClipLevel) * (1.0 - Clamp(strength));
        }

        public static double Mix(double clean, double effected, float strength)
        {
            return clean + (effected - clean) * Clamp(strength);
        }
    }
}
