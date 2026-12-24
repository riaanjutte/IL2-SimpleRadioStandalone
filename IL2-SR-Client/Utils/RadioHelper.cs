using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.ServiceModel.Channels;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Ciribob.IL2.SimpleRadio.Standalone.Client.Audio.Models;
using Ciribob.IL2.SimpleRadio.Standalone.Client.DSP;
using Ciribob.IL2.SimpleRadio.Standalone.Client.Network;
using Ciribob.IL2.SimpleRadio.Standalone.Client.Network.Models;
using Ciribob.IL2.SimpleRadio.Standalone.Client.Settings;
using Ciribob.IL2.SimpleRadio.Standalone.Client.Singletons;
using Ciribob.IL2.SimpleRadio.Standalone.Client.UI.ClientWindow.PresetChannels;
using Ciribob.IL2.SimpleRadio.Standalone.Common;
using Ciribob.IL2.SimpleRadio.Standalone.Common.Setting;
using Easy.MessageHub;

namespace Ciribob.IL2.SimpleRadio.Standalone.Client.Utils
{
    public static class RadioHelper
    {
        internal const string RciChannelName = "RCI Control";
        private const float MinimumMutedVolume = 0.05f;
        private const float MaximumMutedVolume = 0.50f;
        private const float DefaultMutedVolume = 0.25f;
        private const float VolumeStep = 0.05f;
        internal const int RadioEffectAxisAnnouncementDelayMs = 600;
        private static readonly HashSet<int> MutedRadios = new HashSet<int>();
        private static readonly object MutedRadiosLock = new object();
        private static readonly Timer RadioEffectAxisAnnouncement = new Timer(_ => AnnounceRadioEffectStrengthWhileOff());
        private static readonly object RadioEffectChangesLock = new object();
        private static Task _radioEffectChanges = Task.CompletedTask;
        private static bool _microphoneMuted;
     
        public static bool SelectRadio(int radioId, bool tts = true)
        {
            var radio = GetRadio(radioId);

            if (radio != null)
            {
                if (radio.modulation != RadioInformation.Modulation.DISABLED
                    && ClientStateSingleton.Instance.PlayerGameState.control ==
                    PlayerGameState.RadioSwitchControls.HOTAS)
                {
                    var current = ClientStateSingleton.Instance.PlayerGameState.selected;

                    ClientStateSingleton.Instance.PlayerGameState.selected = (short) radioId;

                    //only send audio if we switched
                    if (tts && current != ClientStateSingleton.Instance.PlayerGameState.selected)
                    {
                        if (radioId == 0)
                        {
                            MessageHub.Instance.Publish(new TextToSpeechMessage()
                            {
                                Message = "Selected Intercom"
                            });
                        }
                        else
                        {
                            MessageHub.Instance.Publish(new TextToSpeechMessage()
                            {
                                Message = "Selected Radio "+radioId
                            });
                        }
                    }
                    return true;
                }
            }

            return false;
        }

        public static bool IsSecondRadioAvailable()
        {
            return ClientStateSingleton.Instance.PlayerGameState.radios[2].modulation !=
                   RadioInformation.Modulation.DISABLED;
        }

        public static RadioInformation GetRadio(int radio)
        {
            var IL2PlayerRadioInfo = ClientStateSingleton.Instance.PlayerGameState;

            if ((IL2PlayerRadioInfo != null)  &&
                radio < IL2PlayerRadioInfo.radios.Length && (radio >= 0))
            {
                return IL2PlayerRadioInfo.radios[radio];
            }

            return null;
        }

        public static void SelectRadioChannel(int channel, int radioId)
        {
            var currentRadio = GetRadio(radioId);

            if (currentRadio == null || currentRadio.modulation == RadioInformation.Modulation.INTERCOM)
            {
                return;
            }
            var freq = PlayerGameState.START_FREQ +( PlayerGameState.CHANNEL_OFFSET * channel);

            currentRadio.freq = freq;

            currentRadio.channel = channel;

            if (IsSecondRadioAvailable())
            {
                MessageHub.Instance.Publish(new TextToSpeechMessage()
                {
                    Message = GetChannelAnnouncement(channel) + " Radio " + radioId
                });
            }
            else
            {
                MessageHub.Instance.Publish(new TextToSpeechMessage()
                {
                    Message = GetChannelAnnouncement(channel)
                });
            }
            
            MessageHub.Instance.Publish(new PlayerStateUpdate());
        }

        public static void RadioChannelUp(int radioId)
        {
            var currentRadio = RadioHelper.GetRadio(radioId);

            if (currentRadio != null && currentRadio.modulation != RadioInformation.Modulation.INTERCOM)
            {
                if (currentRadio.modulation != RadioInformation.Modulation.DISABLED
                    && ClientStateSingleton.Instance.PlayerGameState.control ==
                    PlayerGameState.RadioSwitchControls.HOTAS)
                {
                    var wrap = GlobalSettingsStore.Instance.ProfileSettingsStore.GetClientSettingBool(ProfileSettingsKeys.WrapNextRadio);
                    
                    var chan = currentRadio.channel+1;

                    var limit = SyncedServerSettings.Instance.GetSettingInt(ServerSettingsKeys.CHANNEL_LIMIT);
                    if (chan > limit)
                    {
                        if (wrap)
                        {
                            chan = 1;
                        }
                        else
                        {
                            chan = limit;
                        }
                    }

                    var freq = PlayerGameState.START_FREQ + (PlayerGameState.CHANNEL_OFFSET * chan);

                    currentRadio.freq = freq;

                    currentRadio.channel = chan;

                    MessageHub.Instance.Publish(new PlayerStateUpdate());
                    if (IsSecondRadioAvailable())
                    {
                        MessageHub.Instance.Publish(new TextToSpeechMessage()
                        {
                            Message = GetChannelAnnouncement(chan) + " Radio " + radioId
                        });
                    }
                    else
                    {
                        MessageHub.Instance.Publish(new TextToSpeechMessage()
                        {
                            Message = GetChannelAnnouncement(chan)
                        });
                    }
                }
            }
        }

        public static void RadioChannelDown(int radioId)
        {
            var currentRadio = RadioHelper.GetRadio(radioId);

            if (currentRadio != null && currentRadio.modulation != RadioInformation.Modulation.INTERCOM)
            {
                if (currentRadio.modulation != RadioInformation.Modulation.DISABLED
                    && ClientStateSingleton.Instance.PlayerGameState.control ==
                    PlayerGameState.RadioSwitchControls.HOTAS)
                {
                    var wrap = GlobalSettingsStore.Instance.ProfileSettingsStore.GetClientSettingBool(ProfileSettingsKeys.WrapNextRadio);

                    var chan = currentRadio.channel - 1;

                    var limit = SyncedServerSettings.Instance.GetSettingInt(ServerSettingsKeys.CHANNEL_LIMIT);
                    
                    if (chan < 1)
                    {
                        if (wrap)
                        {
                            chan = limit;
                        }
                        else
                        {
                            chan = 1;
                        }
                    }

                    var freq = PlayerGameState.START_FREQ + (PlayerGameState.CHANNEL_OFFSET * chan);

                    currentRadio.freq = freq;

                    currentRadio.channel = chan;

                    if (IsSecondRadioAvailable())
                    {
                        MessageHub.Instance.Publish(new TextToSpeechMessage()
                        {
                            Message = GetChannelAnnouncement(chan) + " Radio " + radioId
                        });
                    }
                    else
                    {
                        MessageHub.Instance.Publish(new TextToSpeechMessage()
                        {
                            Message = GetChannelAnnouncement(chan)
                        });
                    }

                    MessageHub.Instance.Publish(new PlayerStateUpdate());
                    
                }
            }
        }

        /// <returns>False when the radio is missing, disabled or its volume is set by the game.</returns>
        public static bool SetRadioVolume(float volume, int radioId)
        {
            if (volume > 1.0)
            {
                volume = 1.0f;
            }else if (volume < 0)
            {
                volume = 0;
            }

            var currentRadio = RadioHelper.GetRadio(radioId);

            if (currentRadio != null
                && currentRadio.modulation != RadioInformation.Modulation.DISABLED
                && currentRadio.volMode == RadioInformation.VolumeMode.OVERLAY)
            {
                currentRadio.volume = volume;
                return true;
            }

            return false;
        }

        public static void RadioVolumeUp(int radioId)
        {
            StepRadioVolume(radioId, 1);
        }

        public static void RadioVolumeDown(int radioId)
        {
            StepRadioVolume(radioId, -1);
        }

        private static void StepRadioVolume(int radioId, int steps)
        {
            var currentRadio = GetRadio(radioId);
            if (currentRadio == null)
            {
                return;
            }

            // Rounded to whole steps, so a volume set by an axis or the slider falls back in line with the buttons.
            var volume = (float)Math.Round(currentRadio.volume / VolumeStep + steps) * VolumeStep;
            SetRadioVolume(volume, radioId);
        }

        public static float GetEffectiveReceiveVolume(int radioId, RadioInformation radio)
        {
            if (radio == null)
            {
                return 0;
            }

            if (IsRadioMuted(radioId))
            {
                return Math.Min(radio.volume, GetSelectedRadioMutedVolume());
            }

            return radio.volume;
        }

        public static bool IsRadioMuted(int radioId)
        {
            lock (MutedRadiosLock)
            {
                return MutedRadios.Contains(radioId);
            }
        }

        public static bool IsMicrophoneMuted()
        {
            lock (MutedRadiosLock)
            {
                return _microphoneMuted;
            }
        }

        /// <summary>Switches the radio voice effect on or off, keeping its strength for when it is switched back on.</summary>
        public static Task ToggleRadioEffect()
        {
            return QueueRadioEffectChange(() =>
            {
                var profileSettings = GlobalSettingsStore.Instance.ProfileSettingsStore;
            var enabled = !profileSettings.GetClientSettingBool(ProfileSettingsKeys.RadioEffects);
                profileSettings.SetClientSetting(ProfileSettingsKeys.RadioEffects, enabled);

                MessageHub.Instance.Publish(new RadioEffectSettingsChangedMessage());
                MessageHub.Instance.Publish(new TextToSpeechMessage()
                {
                    Message = enabled
                        ? "Radio effect on, " + RadioEffectStrength.Percent(GetRadioEffectStrength()) + " percent"
                        : "Radio effect off"
                });
            });
        }

        public static Task RadioEffectStrengthUp()
        {
            return QueueRadioEffectChange(() => StepRadioEffectStrength(1));
        }

        public static Task RadioEffectStrengthDown()
        {
            return QueueRadioEffectChange(() => StepRadioEffectStrength(-1));
        }

        /// <summary>
        /// Sets the strength from an axis position from 0 to 1. While the effect is on, the change itself is the
        /// feedback, so nothing is said. While it is off there is nothing to hear, so once the axis has settled,
        /// text to speech says the effect is off and gives the new strength.
        /// </summary>
        public static Task SetRadioEffectStrengthFromAxis(float position)
        {
            return QueueRadioEffectChange(() =>
            {
                var profileSettings = GlobalSettingsStore.Instance.ProfileSettingsStore;
                var current = GetRadioEffectStrength();
                var strength = RadioEffectStrength.FromAxis(position, current);
                if (RadioEffectStrength.Percent(strength) == RadioEffectStrength.Percent(current))
                {
                    return;
                }

                profileSettings.SetClientSetting(ProfileSettingsKeys.RadioEffectsStrength, RadioEffectStrength.Format(strength));
                MessageHub.Instance.Publish(new RadioEffectSettingsChangedMessage());

                if (!profileSettings.GetClientSettingBool(ProfileSettingsKeys.RadioEffects))
                {
                    // Restarted by every step of a sweep, so only where the axis stops is read out.
                    RadioEffectAxisAnnouncement.Change(RadioEffectAxisAnnouncementDelayMs, Timeout.Infinite);
                }
            });
        }

        /// <summary>
        /// Saving the profile takes a few milliseconds, so radio effect changes from key bindings and axes are made
        /// off the input thread, one at a time and in the order they came in.
        /// </summary>
        private static Task QueueRadioEffectChange(Action change)
        {
            lock (RadioEffectChangesLock)
            {
                _radioEffectChanges = _radioEffectChanges.ContinueWith(_ => change(), TaskScheduler.Default);
                return _radioEffectChanges;
            }
        }

        private static void AnnounceRadioEffectStrengthWhileOff()
        {
            // Switched on in the meantime: the On / Off key has already said so.
            if (GlobalSettingsStore.Instance.ProfileSettingsStore.GetClientSettingBool(ProfileSettingsKeys.RadioEffects))
            {
                return;
            }

            MessageHub.Instance.Publish(new TextToSpeechMessage()
            {
                Message = "Radio effect off, strength " + RadioEffectStrength.Percent(GetRadioEffectStrength()) + " percent"
            });
        }

        private static float GetRadioEffectStrength()
        {
            return RadioEffectStrength.Parse(GlobalSettingsStore.Instance.ProfileSettingsStore
                .GetClientSetting(ProfileSettingsKeys.RadioEffectsStrength).RawValue);
        }

        private static void StepRadioEffectStrength(int steps)
        {
            var profileSettings = GlobalSettingsStore.Instance.ProfileSettingsStore;
            var strength = RadioEffectStrength.StepBy(GetRadioEffectStrength(), steps);
            profileSettings.SetClientSetting(ProfileSettingsKeys.RadioEffectsStrength, RadioEffectStrength.Format(strength));

            var percent = RadioEffectStrength.Percent(strength) + " percent";
            MessageHub.Instance.Publish(new RadioEffectSettingsChangedMessage());
            MessageHub.Instance.Publish(new TextToSpeechMessage()
            {
                // Changing the strength does not switch the effect on, so say when it will not be heard yet
                Message = profileSettings.GetClientSettingBool(ProfileSettingsKeys.RadioEffects)
                    ? "Radio effect " + percent
                    : "Radio effect off, strength " + percent
            });
        }

        public static void SetMicrophoneMuted(bool muted)
        {
            lock (MutedRadiosLock)
            {
                _microphoneMuted = muted;
            }
        }

        public static void ToggleMicrophoneMute()
        {
            lock (MutedRadiosLock)
            {
                _microphoneMuted = !_microphoneMuted;
            }
        }

        public static void ToggleSelectedRadioMute()
        {
            var IL2PlayerRadioInfo = ClientStateSingleton.Instance.PlayerGameState;
            if (IL2PlayerRadioInfo == null)
            {
                return;
            }

            var selectedRadioId = IL2PlayerRadioInfo.selected;
            if (!IsSecondRadioAvailable() && selectedRadioId == 0)
            {
                selectedRadioId = 1;
            }

            ToggleRadioMute(selectedRadioId, GetSelectedRadioMutedVolume());
        }

        public static void ToggleOtherRadioMute()
        {
            var playerGameState = ClientStateSingleton.Instance.PlayerGameState;
            if (playerGameState == null)
            {
                return;
            }

            var mutedVolume = GetSelectedRadioMutedVolume();
            var selectedRadioId = playerGameState.selected;
            var otherRadioId = selectedRadioId == 1 ? 2 : 1;

            if (IsMutableRadio(otherRadioId))
            {
                ToggleRadioMute(otherRadioId, mutedVolume);
            }
        }

        public static void ToggleRadio1Mute()
        {
            ToggleRadioMute(1, GetSelectedRadioMutedVolume());
        }

        public static void ToggleRadio2Mute()
        {
            ToggleRadioMute(2, GetSelectedRadioMutedVolume());
        }

        public static void ToggleAllRadiosMute()
        {
            if (ClientStateSingleton.Instance.PlayerGameState == null)
            {
                return;
            }

            var mutedVolume = GetSelectedRadioMutedVolume();
            var radioIds = new List<int>();

            for (var radioId = 1; radioId <= 2; radioId++)
            {
                if (IsMutableRadio(radioId))
                {
                    radioIds.Add(radioId);
                }
            }

            if (radioIds.Count == 0)
            {
                return;
            }

            var restore = radioIds.TrueForAll(IsRadioMuted);
            foreach (var radioId in radioIds)
            {
                if (restore)
                {
                    RestoreRadioVolume(radioId, mutedVolume);
                }
                else
                {
                    MuteRadio(radioId, mutedVolume);
                }
            }
        }

        private static void ToggleRadioMute(int radioId, float mutedVolume)
        {
            var currentRadio = GetRadio(radioId);
            if (!IsMutableRadio(currentRadio))
            {
                return;
            }

            if (IsRadioMuted(radioId))
            {
                RestoreRadioVolume(radioId, mutedVolume);
            }
            else
            {
                MuteRadio(radioId, mutedVolume);
            }
        }

        private static void MuteRadio(int radioId, float mutedVolume)
        {
            var currentRadio = GetRadio(radioId);
            if (currentRadio == null)
            {
                return;
            }

            lock (MutedRadiosLock)
            {
                if (!MutedRadios.Add(radioId))
                {
                    return;
                }
            }

            PlaySelectedRadioMuteCue(radioId, false);
        }

        private static void RestoreRadioVolume(int radioId, float mutedVolume)
        {
            var currentRadio = GetRadio(radioId);
            if (currentRadio == null)
            {
                return;
            }

            lock (MutedRadiosLock)
            {
                if (!MutedRadios.Remove(radioId))
                {
                    return;
                }
            }

            PlaySelectedRadioMuteCue(radioId, true);
        }

        private static bool IsMutableRadio(int radioId)
        {
            return IsMutableRadio(GetRadio(radioId));
        }

        private static bool IsMutableRadio(RadioInformation radio)
        {
            return radio != null
                   && radio.modulation != RadioInformation.Modulation.DISABLED
                   && radio.modulation != RadioInformation.Modulation.INTERCOM
                   && radio.volMode == RadioInformation.VolumeMode.OVERLAY;
        }

        private static void PlaySelectedRadioMuteCue(int radioId, bool unmuted)
        {
            MessageHub.Instance.Publish(new SelectedRadioMuteCueMessage()
            {
                RadioId = radioId,
                Unmuted = unmuted
            });
        }

        private static float GetSelectedRadioMutedVolume()
        {
            var rawValue = GlobalSettingsStore.Instance.ProfileSettingsStore
                .GetClientSetting(ProfileSettingsKeys.SelectedRadioMutedVolume).RawValue;

            float mutedVolume;
            if (!float.TryParse(rawValue, NumberStyles.Float, CultureInfo.InvariantCulture, out mutedVolume))
            {
                mutedVolume = DefaultMutedVolume;
            }

            if (mutedVolume < MinimumMutedVolume)
            {
                return MinimumMutedVolume;
            }

            if (mutedVolume > MaximumMutedVolume)
            {
                return MaximumMutedVolume;
            }

            return mutedVolume;
        }

        public static void PreviousRadio()
        {
            var selected = ClientStateSingleton.Instance.PlayerGameState.selected;

            if (selected - 1 < 0)
            {
                //radio 2 if its not disabled - else one
                for (int i = ClientStateSingleton.Instance.PlayerGameState.radios.Length - 1; i >= 0; i--)
                {
                    if (SelectRadio(i))
                    {
                        return;
                    }

                }
            }
            else
            {
                for (int i = selected-1; i >= 0; i--)
                {
                    if (SelectRadio(i))
                    {
                        return;
                    }

                }
            }
            //looped
            SelectRadio(0);
        }

        public static void NextRadio()
        {
            var selected = ClientStateSingleton.Instance.PlayerGameState.selected;

            if (selected + 1 > ClientStateSingleton.Instance.PlayerGameState.radios.Length)
            {
                SelectRadio(0);
            }
            else
            {
                //find next radios
                for (int i = selected + 1; i < ClientStateSingleton.Instance.PlayerGameState.radios.Length; i++)
                {
                    if (SelectRadio(i))
                    {
                        return;
                    }
                }
            }
            //looped
            SelectRadio(0);
        }

        private static string BuildRadioStatus(int radio)
        {
            var selected = ClientStateSingleton.Instance.PlayerGameState.selected;

            var builder = new StringBuilder();

            var radio1 = GetRadio(radio);

            int radio1Count = ConnectedClientsSingleton.Instance.ClientsOnFreq(radio1.freq, radio1.modulation);

            if (radio == 0)
            {
                builder.Append("Intercom ");
            }
            else
            {
                builder.Append($"Radio {radio} ");
                builder.Append(" - " + GetChannelAnnouncement(radio1.Channel) + ".");
            }

            builder.Append($", {radio1Count} Connected.");

            builder.Append(".\n");

            return builder.ToString();
        }

        private static string GetChannelAnnouncement(int channel)
        {
            return GetEffectiveChannelName(channel, "Channel " + channel);
        }

        internal static string GetEffectiveChannelName(int channel, string fallbackName)
        {
            // Allied and Axis players see their own coalition's name for the channel when the server sets one.
            return ResolveChannelName(
                channel,
                SyncedServerSettings.Instance.GetChannelName(channel, GetOwnCoalition()),
                IsFriendlyRciActive(),
                fallbackName);
        }

        internal static int GetOwnCoalition()
        {
            return ClientStateSingleton.Instance.PlayerGameState?.coalition ?? 0;
        }

        internal static string ResolveChannelName(
            int channel,
            string configuredName,
            bool friendlyRciActive,
            string fallbackName)
        {
            if (channel == 1 && friendlyRciActive)
            {
                return RciChannelName;
            }

            return string.IsNullOrWhiteSpace(configuredName) ? fallbackName : configuredName;
        }

        internal static bool IsFriendlyRciActive()
        {
            var gameState = ClientStateSingleton.Instance.PlayerGameState;
            if (gameState == null)
            {
                return false;
            }

            var status = ConnectedClientsSingleton.Instance.GetRciStatus(gameState.coalition);
            return status == RciStatus.FriendlyOnly || status == RciStatus.Both;
        }

        public static void ReadStatus()
        {
            var selected = ClientStateSingleton.Instance.PlayerGameState.selected;

            if (selected >= 0)
            {
                MessageHub.Instance.Publish(new TextToSpeechMessage()
                {
                    Message = BuildRadioStatus(selected)
                });
            }



        }
    }
}
