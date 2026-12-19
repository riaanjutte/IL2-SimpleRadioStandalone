using System.Collections.Generic;
using System.Linq;
using Ciribob.IL2.SimpleRadio.Standalone.Common;
using Ciribob.IL2.SimpleRadio.Standalone.Common.Helpers;
using Ciribob.IL2.SimpleRadio.Standalone.Common.Network;
using Newtonsoft.Json;

namespace Ciribob.IL2.SimpleRadio.Standalone.Client.Network
{
    /// <summary>
    /// The JSON the local status API returns. It holds only what the SRS windows already show: every
    /// connected client's side and channels (as the client list does), this client's radios and transmission,
    /// and who is heard on each radio, named only when the server lets SRS show transmitter names.
    /// Callsign, vehicle and field come only for players on this client's side, as in the Pilot Roster.
    /// </summary>
    public static class LocalStatusSnapshot
    {
        public const int FormatVersion = 1;

        public static string Build(bool connected, string ownGuid, string ownName, PlayerGameState own,
            RadioSendingState sending, RadioReceivingState[] receiving, IEnumerable<SRClient> clients)
        {
            var radios = own?.radios ?? new RadioInformation[0];
            var ownCoalition = own?.coalition ?? 0;

            object transmitting = null;
            if (sending != null && sending.IsSending && sending.SendingOn >= 0 && sending.SendingOn < radios.Length)
            {
                transmitting = Radio(sending.SendingOn, radios[sending.SendingOn]);
            }

            var heard = new List<object>();
            for (var i = 0; receiving != null && i < receiving.Length && i < radios.Length; i++)
            {
                var state = receiving[i];
                if (state != null && state.IsReceiving && radios[i] != null)
                {
                    heard.Add(new
                    {
                        radio = i,
                        freq = radios[i].freq,
                        channel = radios[i].Channel,
                        modulation = radios[i].modulation.ToString(),
                        sentBy = string.IsNullOrWhiteSpace(state.SentBy) ? null : state.SentBy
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
                    coalition = own?.coalition ?? 0,
                    selectedRadio = own?.selected ?? -1,
                    transmitting,
                    radios = Radios(radios)
                },
                receiving = heard,
                clients = (clients ?? Enumerable.Empty<SRClient>())
                    .Where(client => client != null)
                    .Select(client => new
                    {
                        guid = client.ClientGuid,
                        name = client.Name,
                        coalition = client.Coalition,
                        roster = ownCoalition > 0 && client.Coalition == ownCoalition ? Roster(client) : null,
                        radios = Radios(client.GameState?.radios)
                    })
                    .OrderBy(client => client.name)
                    .ToList()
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
