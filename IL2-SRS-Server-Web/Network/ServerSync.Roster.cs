using System;
using System.Collections.Generic;
using System.Text;
using Ciribob.IL2.SimpleRadio.Standalone.Common;
using Ciribob.IL2.SimpleRadio.Standalone.Common.Network;
using Ciribob.IL2.SimpleRadio.Standalone.Common.Setting;

namespace Ciribob.IL2.SimpleRadio.Standalone.Server.Network
{
    // Shared by the desktop and web servers. A side change and the messages queued for it
    // must be ordered with every other roster update, including the file refresh timer.
    public partial class ServerSync
    {
        private readonly object _rosterLock = new object();

        private static bool CanSeeAssignment(int recipient, int pilot)
        {
            return (recipient == 1 || recipient == 2) && recipient == pilot;
        }

        private static SRClient PlayerFor(SRClient player, int recipient, bool includeRadios)
        {
            var copy = new SRClient
            {
                ClientGuid = player.ClientGuid,
                Name = player.Name,
                Coalition = player.Coalition,
                Seat = player.Seat,
                Account = player.Account,
                GameState = includeRadios ? player.GameState : null
            };
            if (CanSeeAssignment(recipient, player.Coalition))
            {
                copy.AssignedCallsign = player.AssignedCallsign;
                copy.AssignedVehicle = player.AssignedVehicle;
                copy.AssignedAirfield = player.AssignedAirfield;
            }
            return copy;
        }

        private void SendRoster(SRSClientSession session, int coalition)
        {
            var players = new List<SRClient>(_clients.Count);
            foreach (var entry in _clients)
                players.Add(PlayerFor(entry.Value, coalition, true));

            // Existing clients replace each entry on SYNC, clearing the previous side's fields.
            session.SendAsync(new NetworkMessage
            {
                MsgType = NetworkMessage.MessageType.SYNC,
                Clients = players,
                ServerSettings = GetSyncedServerSettings()
            }.Encode());
        }

        private void BroadcastPlayer(SRClient player, NetworkMessage.MessageType type,
            bool includeRadios = false, bool assignmentOnly = false)
        {
            // Encode at most twice, never once per connection. Never mutate the server's record.
            byte[] friendly = null;
            byte[] other = null;
            foreach (var entry in _clients)
            {
                var recipient = entry.Value;
                if (!(recipient.ClientSession is SRSClientSession session))
                    continue;

                if (CanSeeAssignment(recipient.Coalition, player.Coalition))
                {
                    if (friendly == null)
                        friendly = EncodePlayer(player, player.Coalition, type, includeRadios);
                    session.SendAsync(friendly);
                }
                else if (!assignmentOnly)
                {
                    if (other == null)
                        other = EncodePlayer(player, 0, type, includeRadios);
                    session.SendAsync(other);
                }
            }
        }

        private static byte[] EncodePlayer(SRClient player, int recipient,
            NetworkMessage.MessageType type, bool includeRadios)
        {
            return Encoding.UTF8.GetBytes(new NetworkMessage
            {
                MsgType = type,
                Client = PlayerFor(player, recipient, includeRadios)
            }.Encode());
        }

        private bool UpdateAssignment(SRClient player)
        {
            var assignment = _callsignProvider.GetAssignment(player.Name, player.Coalition);
            var callsign = assignment?.Callsign ?? string.Empty;
            var vehicle = assignment?.Vehicle ?? string.Empty;
            var airfield = assignment?.Airfield ?? string.Empty;
            if (player.AssignedCallsign == callsign && player.AssignedVehicle == vehicle &&
                player.AssignedAirfield == airfield)
                return false;

            player.AssignedCallsign = callsign;
            player.AssignedVehicle = vehicle;
            player.AssignedAirfield = airfield;
            return true;
        }

        private void HandlePlayerMessage(SRSClientSession session, NetworkMessage message)
        {
            var incoming = message.Client;
            if (!_clients.TryGetValue(session.SRSGuid, out var player) ||
                !ReferenceEquals(player.ClientSession, session))
                return;

            var sync = message.MsgType == NetworkMessage.MessageType.SYNC;
            var radio = message.MsgType == NetworkMessage.MessageType.RADIO_UPDATE;
            var previousSide = player.Coalition;
            var previousName = player.Name;
            var previousState = player.GameState;
            var sideChanged = previousSide != incoming.Coalition;
            var identityChanged = sideChanged || previousName != incoming.Name;
            var now = DateTime.Now.Ticks;

            player.LastUpdate = now;
            player.Name = incoming.Name;
            player.Coalition = incoming.Coalition;
            player.Seat = incoming.Seat;
            if (radio || (sync && incoming.GameState != null))
            {
                player.GameState = incoming.GameState ?? new PlayerGameState();
                player.GameState.LastUpdate = now;
            }
            var assignmentChanged = UpdateAssignment(player);
            var radioChanged = radio && (previousState == null || !previousState.Equals(player.GameState));

            if (sync || sideChanged)
                SendRoster(session, player.Coalition);

            var showTuned = radio && _serverSettings.GetGeneralSetting(ServerSettingsKeys.SHOW_TUNED_COUNT).BoolValue;
            if (!showTuned)
                BroadcastPlayer(player, NetworkMessage.MessageType.UPDATE, includeRadios: sync);
            else if (identityChanged || assignmentChanged || radioChanged ||
                     now - player.LastRadioUpdateSent > 180 * TimeSpan.TicksPerSecond)
            {
                player.LastRadioUpdateSent = now;
                BroadcastPlayer(player, NetworkMessage.MessageType.RADIO_UPDATE, includeRadios: true);
            }

            if (identityChanged || radioChanged || assignmentChanged)
                NotifyPlayerChanged(player, previousName, previousSide, radio ? previousState : null);
        }
    }
}
