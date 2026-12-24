using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Windows;
using Caliburn.Micro;
using Ciribob.IL2.SimpleRadio.Standalone.Common;
using Ciribob.IL2.SimpleRadio.Standalone.Common.Network;
using Ciribob.IL2.SimpleRadio.Standalone.Common.Setting;
using Ciribob.IL2.SimpleRadio.Standalone.Server.Settings;
using NetCoreServer;
using NLog;
using LogManager = NLog.LogManager;

namespace Ciribob.IL2.SimpleRadio.Standalone.Server.Network
{
    public partial class ServerSync : TcpServer, IHandle<ServerSettingsChangedMessage>
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        private readonly HashSet<IPAddress> _bannedIps;

        private readonly ConcurrentDictionary<string, SRClient> _clients = new ConcurrentDictionary<string, SRClient>();
        private readonly IEventAggregator _eventAggregator;

        private readonly ServerSettingsStore _serverSettings;
        private readonly CombatBoxCallsignProvider _callsignProvider;
        private readonly object _callsignRefreshLock = new object();
        private bool? _lastBroadcastPilotRosterAvailability;
        private Timer _callsignRefreshTimer;
        private NatHandler _natHandler;


        public ServerSync(ConcurrentDictionary<string, SRClient> connectedClients, HashSet<IPAddress> _bannedIps,
            IEventAggregator eventAggregator) : base(IPAddress.Any, ServerSettingsStore.Instance.GetServerPort())
        {
            _clients = connectedClients;
            this._bannedIps = _bannedIps;
            _eventAggregator = eventAggregator;
            _eventAggregator.Subscribe(this);
            _serverSettings = ServerSettingsStore.Instance;
            _callsignProvider = new CombatBoxCallsignProvider(_serverSettings);

            OptionKeepAlive = true;

            if (_serverSettings.GetServerSetting(ServerSettingsKeys.UPNP_ENABLED).BoolValue)
            {
                _natHandler = new NatHandler(_serverSettings.GetServerPort());
                _natHandler.OpenNAT();
            }
            
        }

        public void Handle(ServerSettingsChangedMessage message)
        {
            try
            {
                HandleServerSettingsMessage();
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Exception Sending Server Settings ");
            }
        }

        protected override TcpSession CreateSession() { return new SRSClientSession(this, _clients, _bannedIps); }

        protected override void OnError(SocketError error)
        {
            Logger.Error($"TCP SERVER ERROR: {error} ");
        }

        public void StartListening()
        {
            OptionKeepAlive = true;
            try
            {
                Start();
                StartCallsignRefreshTimer();
            }
            catch(Exception ex)
            {
                try
                {
                    _natHandler?.CloseNAT();
                }
                catch
                {
                }

                Logger.Error(ex,$"Unable to start the SRS Server");

                MessageBox.Show($"Unable to start the SRS Server\n\nPort {_serverSettings.GetServerPort()} in use\n\nChange the port by editing the .cfg", "Port in use",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                Environment.Exit(0);
            }
        }

        public void HandleDisconnect(SRSClientSession state)
        {
            Logger.Info("Disconnecting Client: {0}", state.SRSGuid);

            if (state.SRSGuid != null)
            {
                lock (_rosterLock)
                {
                    if (!_clients.TryGetValue(state.SRSGuid, out var client) ||
                        !ReferenceEquals(client.ClientSession, state) ||
                        !_clients.TryRemove(state.SRSGuid, out _))
                        return;

                    Logger.Info("Removed Disconnected Client: {0}", state.SRSGuid);
                    client.ClientSession = null;
                    HandleClientDisconnect(state, client);
                }

                try
                {
                    _eventAggregator.PublishOnUIThread(
                        new ServerStateMessage(true, new List<SRClient>(_clients.Values)));
                }
                catch (Exception ex)
                {
                    Logger.Info(ex, "Exception Publishing Client Update After Disconnect");
                }
            }
            else
            {
                Logger.Info("Removed Disconnected Unknown Client");
            }

        }



        public void HandleMessage(SRSClientSession state, NetworkMessage message)
        {
            try
            {
                Logger.Trace($"Received:  Msg - {message.MsgType} from {state.SRSGuid}");

                // Only a server sets an account: drop what a client sent before the client is stored or relayed.
                ClientAccount.RemoveClaims(message);

                lock (_rosterLock)
                {
                    if (!state.IsConnected || !HandleConnectedClient(state, message))
                        return;

                    switch (message.MsgType)
                    {
                        case NetworkMessage.MessageType.PING:
                            break;
                        case NetworkMessage.MessageType.UPDATE:
                        case NetworkMessage.MessageType.RADIO_UPDATE:
                        case NetworkMessage.MessageType.SYNC:
                            HandlePlayerMessage(state, message);
                            break;
                        case NetworkMessage.MessageType.SERVER_SETTINGS:
                            HandleServerSettingsMessage();
                            break;
                        default:
                            Logger.Warn("Received unknown message type");
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Exception Handling Message " + ex.Message);
            }
        }

        private bool HandleConnectedClient(SRSClientSession state, NetworkMessage message)
        {
            var srClient = message.Client;
            if (string.IsNullOrEmpty(srClient?.ClientGuid))
                return false;

            if (state.SRSGuid != null)
                return state.SRSGuid == srClient.ClientGuid &&
                       _clients.TryGetValue(state.SRSGuid, out var registered) &&
                       ReferenceEquals(registered.ClientSession, state);

            SRSClientSession previous = null;
            if (_clients.TryGetValue(srClient.ClientGuid, out var existing))
            {
                previous = existing.ClientSession as SRSClientSession;
                if (previous?.RemoteAddress == null || !previous.RemoteAddress.Equals(state.RemoteAddress))
                {
                    state.Disconnect();
                    return false;
                }
            }

            var clientIp = (IPEndPoint)state.Socket.RemoteEndPoint;
            if (message.Version == null)
            {
                Logger.Warn("Disconnecting Unversioned Client -  " + clientIp.Address + " " +
                            clientIp.Port);
                state.Disconnect();
                return false;
            }

            //check server version and type
            if (message.ServerType == null || message.ServerType != "IL2-SRS")
            {
                Logger.Warn("Disconnecting non IL2-SRS Client -  " + clientIp.Address + " " +
                            clientIp.Port);
                state.Disconnect();
                return false;

            }

            var clientVersion = Version.Parse(message.Version);
            var protocolVersion = Version.Parse(UpdaterChecker.MINIMUM_PROTOCOL_VERSION);

            if (clientVersion < protocolVersion)
            {
                Logger.Warn(
                    $"Disconnecting Unsupported  Client Version - Version {clientVersion} IP {clientIp.Address} Port {clientIp.Port}");
                HandleVersionMismatch(state);

                //close socket after
                state.Disconnect();

                return false;
            }

            srClient.ClientSession = state;
            srClient.Muted = existing?.Muted ?? false;
            UpdateAssignment(srClient);

            // add to proper list
            _clients[srClient.ClientGuid] = srClient;

            state.SRSGuid = srClient.ClientGuid;
            Logger.Debug($"Client connected: {state.SRSGuid} ({srClient.Name}) from {clientIp}");

            // Publish the new owner first: the old session's disconnect must not remove it.
            previous?.Disconnect();

            _eventAggregator.PublishOnUIThread(new ServerStateMessage(true,
                new List<SRClient>(_clients.Values)));

            return true;
        }

        private void HandleServerSettingsMessage()
        {
            //send server settings
            var replyMessage = new NetworkMessage
            {
                MsgType = NetworkMessage.MessageType.SERVER_SETTINGS,
                ServerSettings = GetSyncedServerSettings()
            };

            Multicast(replyMessage.Encode());
            _lastBroadcastPilotRosterAvailability = _callsignProvider.IsAvailable;

        }

        private Dictionary<string, string> GetSyncedServerSettings()
        {
            var settings = _serverSettings.ToDictionary();
            SyncedServerSettingsFilter.RemoveServerOnlySettings(settings);
            settings[ServerSettingsKeys.PILOT_ROSTER_DATA_AVAILABLE.ToString()] =
                _callsignProvider.IsAvailable.ToString();
            settings[ServerSettingsKeys.RADIO_COLLISION_EFFECTS.ToString()] = _serverSettings
                .GetGeneralSetting(ServerSettingsKeys.RADIO_COLLISION_EFFECTS)
                .StringValue;
            foreach (var channelName in _serverSettings.GetChannelNames())
            {
                settings[ChannelNameSettings.GetSyncedSettingName(channelName.Key)] = channelName.Value;
            }
            return settings;
        }

        private void HandleVersionMismatch(SRSClientSession session)
        {
            //send server settings
            var replyMessage = new NetworkMessage
            {
                MsgType = NetworkMessage.MessageType.VERSION_MISMATCH,
            };
            session.Send(replyMessage.Encode());
        }

        private void NotifyPlayerChanged(SRClient client, string previousName, int previousCoalition, PlayerGameState previousState)
        {
            if (previousName != client.Name || previousCoalition != client.Coalition)
                _eventAggregator.PublishOnUIThread(new ServerStateMessage(true, new List<SRClient>(_clients.Values)));
        }

        private void HandleClientDisconnect(SRSClientSession srsSession, SRClient client)
        {
            var message = new NetworkMessage()
            {
                Client = new SRClient { ClientGuid = client.ClientGuid },
                MsgType = NetworkMessage.MessageType.CLIENT_DISCONNECT
            };

            MulticastAllExeceptOne(message.Encode(), srsSession.Id);
            try
            {
                srsSession.Dispose();
            }
            catch (Exception) { }
          
        }


        private void StartCallsignRefreshTimer()
        {
            _callsignRefreshTimer?.Dispose();
            _callsignRefreshTimer = new Timer(
                RefreshAssignedCallsignsAndBroadcastChanges,
                null,
                TimeSpan.Zero,
                TimeSpan.FromSeconds(1));
        }

        private void RefreshAssignedCallsignsAndBroadcastChanges(object state)
        {
            if (!Monitor.TryEnter(_callsignRefreshLock))
                return;
            try
            {
                _callsignProvider.RefreshIfNeeded();
                lock (_rosterLock)
                {
                    var changed = 0;
                    foreach (var entry in _clients)
                    {
                        if (!UpdateAssignment(entry.Value))
                            continue;

                        BroadcastPlayer(entry.Value, NetworkMessage.MessageType.UPDATE, assignmentOnly: true);
                        changed++;
                    }

                    if (changed > 0)
                    {
                        Logger.Info($"Updated roster assignments for {changed} client(s)");
                        _eventAggregator.PublishOnUIThread(new ServerStateMessage(true,
                            new List<SRClient>(_clients.Values)));
                    }

                    if (_lastBroadcastPilotRosterAvailability != _callsignProvider.IsAvailable)
                    {
                        HandleServerSettingsMessage();
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, "Exception refreshing assigned callsigns");
            }
            finally
            {
                Monitor.Exit(_callsignRefreshLock);
            }
        }

        public void RequestStop()
        {
            try
            {
                _callsignRefreshTimer?.Dispose();
                _callsignRefreshTimer = null;
                _natHandler?.CloseNAT();
            }
            catch
            {
            }

            try
            {
                DisconnectAll();
                Stop();
                _clients.Clear();
            }
            catch (Exception ex)
            {
            }
        }
    }
}
