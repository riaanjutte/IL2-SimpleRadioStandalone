using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Ciribob.IL2.SimpleRadio.Standalone.Common;
using Ciribob.IL2.SimpleRadio.Standalone.Common.Network;
using Ciribob.IL2.SimpleRadio.Standalone.Common.Setting;
using Ciribob.IL2.SimpleRadio.Standalone.Server.Settings;
using NLog;

namespace Ciribob.IL2.SimpleRadio.Standalone.Server.Network
{
    internal class UDPVoiceRouter
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
        private readonly ConcurrentDictionary<string, SRClient> _clientsList;
        private readonly ServerEvents _events;
        private readonly int _port;

        private readonly BlockingCollection<OutgoingUDPPackets> _outGoing = new BlockingCollection<OutgoingUDPPackets>();
        private readonly CancellationTokenSource _outgoingCancellationToken = new CancellationTokenSource();

        private readonly CancellationTokenSource _pendingProcessingCancellationToken = new CancellationTokenSource();

        private readonly BlockingCollection<PendingPacket> _pendingProcessingPackets =
            new BlockingCollection<PendingPacket>();

        private readonly ServerSettingsStore _serverSettings = ServerSettingsStore.Instance;
        private readonly RadioCollisionDetector _radioCollisionDetector = new RadioCollisionDetector();
        private readonly HashSet<string> _priorityTransmitterNames;
        private UdpClient _listener;

        private volatile bool _stop;

        public bool IsListening
        {
            get
            {
                try
                {
                    return !_stop && _listener?.Client?.IsBound == true;
                }
                catch (ObjectDisposedException)
                {
                    return false;
                }
            }
        }

        private static readonly List<int> _emptyBlockedRadios = new List<int>(); // Used in radio reachability check below, server does not track blocked radios, so forward all
        private List<double> _globalFrequencies = new List<double>();

        public UDPVoiceRouter(ConcurrentDictionary<string, SRClient> clientsList, ServerEvents events, int port)
        {
            _clientsList = clientsList;
            _events = events;
            _port = port;
            _events.GlobalLobbyFrequenciesChanged += UpdateGlobalLobbyFrequencies;

            var globalFreqString = _serverSettings.GetGeneralSetting(ServerSettingsKeys.GLOBAL_LOBBY_FREQUENCIES).StringValue;
            UpdateGlobalLobbyFrequencies(globalFreqString);

            var priorityNames = _serverSettings
                .GetGeneralSetting(ServerSettingsKeys.PRIORITY_TRANSMITTER_NAMES)
                .StringValue;
            _priorityTransmitterNames = new HashSet<string>(
                priorityNames.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(name => name.Trim())
                    .Where(name => name.Length > 0),
                StringComparer.OrdinalIgnoreCase);

            Logger.Info(_priorityTransmitterNames.Count == 0
                ? "No priority transmitters configured"
                : $"Priority transmitters: {string.Join(", ", _priorityTransmitterNames)}");

        }


        /// <summary>
        /// True when a UDP packet for <paramref name="client"/> comes from the address of the TCP connection that
        /// registered its guid. Guids are sent to every client, so the guid alone proves nothing; this also keeps
        /// banned addresses off voice, since they can't hold a connection.
        /// </summary>
        internal static bool IsFromClientAddress(SRClient client, IPEndPoint from)
        {
            return client.ClientSession is SRSClientSession session && session.RemoteAddress != null && from != null &&
                   session.RemoteAddress.Equals(BanStore.Normalize(from.Address));
        }

        /// <summary>
        /// <see cref="IsFromClientAddress"/>, with a warning the first time a connection's client is refused: a
        /// player whose voice (UDP) leaves from another address than their connection (TCP), as on some mobile
        /// networks and VPNs, looks connected but has no voice, and this is the only place that says why.
        /// </summary>
        private static bool AcceptFrom(SRClient client, IPEndPoint from)
        {
            if (IsFromClientAddress(client, from))
            {
                return true;
            }

            if (client.ClientSession is SRSClientSession session && !session.ReportedVoiceFromElsewhere)
            {
                session.ReportedVoiceFromElsewhere = true;
                Logger.Warn($"Dropping voice (UDP) for client {client.ClientGuid} ({client.Name}) from {from?.Address}: its connection is from {session.RemoteAddress}. The client has no voice while the two differ; further packets are dropped without logging");
            }

            return false;
        }

        private void UpdateGlobalLobbyFrequencies(string freqString)
        {

            var freqStringList = (freqString ?? string.Empty).Split(',');

            var newList = new List<double>();
            foreach (var freq in freqStringList)
            {
                if (double.TryParse(freq.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var freqDouble))
                {
                    freqDouble *= 1e+6; //convert to Hz from MHz
                    newList.Add(freqDouble);
                    Logger.Info("Adding Global Frequency: " + freqDouble);
                }
            }

            _globalFrequencies = newList;
        }

        /// <summary>Binds the UDP voice socket (throws if the port is unavailable) and starts the worker threads.</summary>
        public void Start()
        {
            _listener = new UdpClient(AddressFamily.InterNetwork);
            if (OperatingSystem.IsWindows())
            {
                try
                {
                    _listener.AllowNatTraversal(true);
                }
                catch { }

                _listener.ExclusiveAddressUse = true;
            }

            try
            {
                _listener.DontFragment = true;
            }
            catch { }

            _listener.Client.Bind(new IPEndPoint(IPAddress.Any, _port));

            //packets that need processing
            StartWorker(ProcessPackets, "SRS UDP processing");
            //outgoing packets
            StartWorker(SendPendingPackets, "SRS UDP sending");
            //incoming packets
            StartWorker(Listen, "SRS UDP receiving");
        }

        private static void StartWorker(ThreadStart work, string name)
        {
            new Thread(work) { IsBackground = true, Name = name }.Start();
        }

        private void Listen()
        {
            while (!_stop)
                try
                {
                    var groupEP = new IPEndPoint(IPAddress.Any, _port);
                    var rawBytes = _listener.Receive(ref groupEP);

                    if (rawBytes?.Length == 22)
                    {
                        try
                        {
                            //lookup guid here
                            //22 bytes are guid!
                            var guid = Encoding.ASCII.GetString(
                                rawBytes, 0, 22);

                            if (_clientsList.TryGetValue(guid, out var client) && AcceptFrom(client, groupEP))
                            {
                                client.VoipPort = groupEP;

                                //send back ping UDP
                                _listener.Send(rawBytes, rawBytes.Length, groupEP);
                            }
                        }
                        catch (Exception)
                        {
                            //dont log because it slows down thread too much...
                        }
                    }
                    else if (rawBytes?.Length > 22)
                        _pendingProcessingPackets.Add(new PendingPacket
                        {
                            RawBytes = rawBytes,
                            ReceivedFrom = groupEP
                        });

                }
                catch (Exception e)
                {
                    if (!_stop)
                    {
                        Logger.Error(e, "Error receving audio UDP for client " + e.Message);
                    }
                }

            try
            {
                _listener.Close();
            }
            catch (Exception)
            {
            }
        }

        public void RequestStop()
        {
            _stop = true;
            _events.GlobalLobbyFrequenciesChanged -= UpdateGlobalLobbyFrequencies;
            try
            {
                _listener.Close();
            }
            catch (Exception)
            {
            }

            _outgoingCancellationToken.Cancel();
            _pendingProcessingCancellationToken.Cancel();
        }

        private void ProcessPackets()
        {
            while (!_stop)
                try
                {
                    PendingPacket udpPacket = null;
                    _pendingProcessingPackets.TryTake(out udpPacket, 100000, _pendingProcessingCancellationToken.Token);

                    if (udpPacket != null)
                    {
                        //last 22 bytes are guid!
                        var guid = Encoding.ASCII.GetString(
                            udpPacket.RawBytes, udpPacket.RawBytes.Length - 22, 22);

                        if (_clientsList.TryGetValue(guid, out var client) &&
                            AcceptFrom(client, udpPacket.ReceivedFrom))
                        {
                            client.VoipPort = udpPacket.ReceivedFrom;

                            var spectatorAudioDisabled =
                                _serverSettings.GetGeneralSetting(ServerSettingsKeys.SPECTATORS_AUDIO_DISABLED).BoolValue;

                            if ((client.Coalition == 0 && spectatorAudioDisabled) || client.Muted)
                            {
                                // IGNORE THE AUDIO
                            }
                            else
                            {
                                try
                                {
                                    //decode
                                    var udpVoicePacket = SetSpeaker(udpPacket.RawBytes)
                                        ? UDPVoicePacket.DecodeVoicePacket(udpPacket.RawBytes)
                                        : null;

                                    if (udpVoicePacket != null)
                                        //magical ping ignore message 4 - its an empty voip packet to intialise VoIP if
                                        //someone doesnt transmit
                                    {
                                        var collisionResult =
                                            ApplyRadioCollisionState(udpVoicePacket, udpPacket.RawBytes, client);
                                        var outgoingVoice = collisionResult == RadioCollisionResult.BlockedByPriority
                                            ? null
                                            : GenerateOutgoingPacket(udpVoicePacket, udpPacket, client);

                                        if (outgoingVoice != null)
                                        {
                                            //Add to the processing queue
                                            _outGoing.Add(outgoingVoice);

                                            //mark as transmitting for the UI
                                            double mainFrequency = udpVoicePacket.Frequencies.FirstOrDefault();
                                            // Only trigger transmitting frequency update for "proper" packets (excluding invalid frequencies and magic ping packets with modulation 4)
                                            if (mainFrequency > 0)
                                            {
                                                RadioInformation.Modulation mainModulation = (RadioInformation.Modulation)udpVoicePacket.Modulations[0];
                                                if (mainModulation == RadioInformation.Modulation.INTERCOM)
                                                {
                                                    client.TransmittingFrequency = "INTERCOM";
                                                }
                                                else
                                                {
                                                    client.TransmittingFrequency = $"{(mainFrequency / 1000000).ToString("0.000", CultureInfo.InvariantCulture)} {mainModulation}";
                                                }
                                                client.LastTransmissionReceived = DateTime.Now;
                                            }
                                        }

                                    }
                                }
                                catch (Exception)
                                {
                                    //Hide for now, slows down loop to much....
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Logger.Info("Failed to Process UDP Packet: " + ex.Message);
                }
        }

        private
            void SendPendingPackets()
        {
            //_listener.Send(bytes, bytes.Length, ip);
            while (!_stop)
                try
                {
                    OutgoingUDPPackets udpPacket = null;
                    _outGoing.TryTake(out udpPacket, 100000, _pendingProcessingCancellationToken.Token);

                    if (udpPacket != null)
                    {
                        var bytes = udpPacket.ReceivedPacket;
                        var bytesLength = bytes.Length;
                        foreach (var outgoingEndPoint in udpPacket.OutgoingEndPoints)
                            try
                            {
                                _listener.Send(bytes, bytesLength, outgoingEndPoint);
                            }
                            catch (Exception)
                            {
                                //dont log, slows down too much...
                            }
                    }
                }
                catch (Exception ex)
                {
                    Logger.Info("Error processing Sending Queue UDP Packet: " + ex.Message);
                }
        }

        /// <summary>
        /// Names the sender as the speaker of a voice packet: receivers show, and mute, the client in the
        /// transmission guid, which is only checked here by being overwritten with the guid the packet was
        /// accepted for. Nothing relays another client's voice, so the two are always the same. False for a
        /// packet too short to be voice.
        /// </summary>
        internal static bool SetSpeaker(byte[] rawPacket)
        {
            if (rawPacket == null ||
                rawPacket.Length < UDPVoicePacket.PacketHeaderLength + UDPVoicePacket.FixedPacketLength)
            {
                return false;
            }

            Buffer.BlockCopy(rawPacket, rawPacket.Length - UDPVoicePacket.GuidLength, rawPacket,
                rawPacket.Length - 2 * UDPVoicePacket.GuidLength, UDPVoicePacket.GuidLength);
            return true;
        }

        private RadioCollisionResult ApplyRadioCollisionState(UDPVoicePacket voicePacket, byte[] rawPacket,
            SRClient fromClient)
        {
            var enabled = _serverSettings
                .GetGeneralSetting(ServerSettingsKeys.RADIO_COLLISION_EFFECTS)
                .BoolValue;

            var result = RadioCollisionResult.Clear;
            if (enabled)
            {
                var isolateCoalitions = _serverSettings
                    .GetGeneralSetting(ServerSettingsKeys.COALITION_AUDIO_SECURITY)
                    .BoolValue;

                result = _radioCollisionDetector.RegisterPacketWithPriority(
                    fromClient.ClientGuid,
                    fromClient.Coalition,
                    voicePacket.Frequencies,
                    voicePacket.Modulations,
                    isolateCoalitions,
                    _priorityTransmitterNames.Contains((fromClient.Name ?? string.Empty).Trim()));
            }
            else
            {
                _radioCollisionDetector.Reset();
            }

            var collision = result == RadioCollisionResult.Collision;
            voicePacket.IsRadioCollision = collision;
            UDPVoicePacket.SetRadioCollisionFlag(rawPacket, collision);
            return result;
        }

        private OutgoingUDPPackets GenerateOutgoingPacket(UDPVoicePacket udpVoice, PendingPacket pendingPacket,
            SRClient fromClient)
        {
            var outgoingList = new HashSet<IPEndPoint>();
            var senderGameState = fromClient.GameState;
            var senderUnitId = senderGameState?.unitId ?? udpVoice.UnitId;
            var senderVehicleId = senderGameState?.vehicleId ?? -1;

            var coalitionSecurity =
                _serverSettings.GetGeneralSetting(ServerSettingsKeys.COALITION_AUDIO_SECURITY).BoolValue;

            var guid = fromClient.ClientGuid;

            foreach (var client in _clientsList)
            {
                if (!client.Key.Equals(guid))
                {
                    var ip = client.Value.VoipPort;
                    bool global = false;
                    if (ip != null)
                    {

                        for (int i = 0; i < udpVoice.Frequencies.Length; i++)
                        {
                            foreach (var testFrequency in _globalFrequencies)
                            {
                                if (PlayerGameState.FreqCloseEnough(testFrequency, udpVoice.Frequencies[i]))
                                {
                                    //ignore everything as its global frequency
                                    global = true;
                                    break;
                                }
                            }
                        }

                        if (global)
                        {
                            outgoingList.Add(ip);
                        }
                        // check that either coalition radio security is disabled OR the coalitions match
                        else if ((!coalitionSecurity || (client.Value.Coalition == fromClient.Coalition)))
                        {

                            var radioInfo = client.Value.GameState;

                            if (radioInfo != null)
                            {
                                // One receiver's state can't stop the packet reaching the others.
                                try
                                {
                                    for (int i = 0; i < udpVoice.Frequencies.Length; i++)
                                    {
                                        RadioReceivingState radioReceivingState = null;
                                        var receivingRadio = radioInfo.CanHearTransmission(udpVoice.Frequencies[i],
                                            (RadioInformation.Modulation)udpVoice.Modulations[i],
                                            senderUnitId,
                                            senderVehicleId,
                                            _emptyBlockedRadios,
                                            out radioReceivingState);

                                        //only send if we can hear!
                                        if (receivingRadio != null)
                                        {
                                            outgoingList.Add(ip);
                                        }
                                    }
                                }
                                catch (Exception)
                                {
                                    //dont log, slows down too much...
                                }
                            }
                        }
                    }
                }
            }

            if (outgoingList.Count > 0)
            {
                return new OutgoingUDPPackets
                {
                    OutgoingEndPoints = outgoingList.ToList(),
                    ReceivedPacket = pendingPacket.RawBytes
                };
            }
            else
            {
                return null;
            }
        }
    }
}
