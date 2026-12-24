using System.Collections.Generic;
using System.Linq;
using Ciribob.IL2.SimpleRadio.Standalone.Common;
using Ciribob.IL2.SimpleRadio.Standalone.Common.Helpers;
using Ciribob.IL2.SimpleRadio.Standalone.Common.Network;
using Newtonsoft.Json;

namespace Ciribob.IL2.SimpleRadio.Standalone.Client.Network
{
    /// <summary>
    /// Personal radio status is always available. Only a current coalition can see friendly players
    /// and received transmissions, and only when the server permits player exports.
    /// </summary>
    public static class LocalStatusSnapshot
    {
        public const int FormatVersion = 1;

        public static string Build(bool connected, string ownGuid, string ownName, PlayerGameState own,
            RadioSendingState sending, RadioReceivingState[] receiving, IEnumerable<SRClient> clients,
            bool allowPlayerData, short controllerCoalition = 0)
        {
            var radios = own?.radios ?? new RadioInformation[0];
            var ownCoalition = controllerCoalition != 0 ? controllerCoalition
                : own != null && own.IsCurrent() ? own.coalition : 0;
            var share = connected && allowPlayerData && (ownCoalition == 1 || ownCoalition == 2);
            var visible = (share && clients != null ? clients : Enumerable.Empty<SRClient>())
                .Where(client => client != null && client.Coalition == ownCoalition)
                .Select(client => new
                {
                    guid = client.ClientGuid,
                    name = client.Name,
                    coalition = ownCoalition,
                    roster = Roster(client),
                    radios = Radios(client.GameState?.radios)
                })
                .OrderBy(client => client.name)
                .ToList();

            object transmitting = null;
            if (sending != null && sending.IsSending && sending.SendingOn >= 0 && sending.SendingOn < radios.Length)
            {
                transmitting = Radio(sending.SendingOn, radios[sending.SendingOn]);
            }

            var heard = new List<object>();
            for (var i = 0; share && receiving != null && i < receiving.Length && i < radios.Length; i++)
            {
                var state = receiving[i];
                if (state != null && state.IsReceiving && radios[i] != null)
                {
                    // Names can be duplicated, and a speaker may have left or changed sides since reception.
                    var speaker = visible.FirstOrDefault(client => client.guid == state.SpeakerGuid);
                    if (string.IsNullOrWhiteSpace(state.SpeakerGuid) || speaker == null)
                    {
                        continue;
                    }

                    heard.Add(new
                    {
                        radio = i,
                        freq = radios[i].freq,
                        channel = radios[i].Channel,
                        modulation = radios[i].modulation.ToString(),
                        sentBy = string.IsNullOrWhiteSpace(state.SentBy) ? null : speaker.name
                    });
                }
            }

            var snapshot = new
            {
                version = FormatVersion,
                connected,
                self = new
                {
                    guid = ownGuid,
                    name = ownName,
                    coalition = ownCoalition,
                    selectedRadio = own?.selected ?? -1,
                    transmitting,
                    radios = Radios(radios)
                },
                receiving = heard,
                clients = visible
            };

            return JsonConvert.SerializeObject(snapshot);
        }

        private static object Roster(SRClient client)
        {
            var airfield = string.IsNullOrWhiteSpace(client.AssignedAirfield) ? null : client.AssignedAirfield.Trim();
            return new
            {
                callsign = Blank(client.AssignedCallsign),
                vehicle = Blank(client.AssignedVehicle),
                field = airfield == null ? null : Blank(AirfieldCodeLookup.GetCode(airfield)),
                fieldName = airfield
            };
        }

        private static string Blank(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private static List<object> Radios(RadioInformation[] radios)
        {
            var result = new List<object>();
            for (var i = 0; radios != null && i < radios.Length; i++)
            {
                if (radios[i] != null && radios[i].modulation != RadioInformation.Modulation.DISABLED)
                {
                    result.Add(Radio(i, radios[i]));
                }
            }

            return result;
        }

        private static object Radio(int index, RadioInformation radio)
        {
            return radio == null
                ? null
                : new { radio = index, freq = radio.freq, channel = radio.Channel, modulation = radio.modulation.ToString() };
        }
    }
}
