using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Ciribob.IL2.SimpleRadio.Standalone.Common.Network;
using NetCoreServer;
using Newtonsoft.Json;
using NLog;

namespace Ciribob.IL2.SimpleRadio.Standalone.Server.Network
{
    public class SRSClientSession : TcpSession
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        /// <summary>
        /// The most characters one message (a line) may have. The largest a client sends, a radio update, is a
        /// few thousand; a connection that sends more than this without ending the line is closed.
        /// </summary>
        internal const int MaxMessageLength = 64 * 1024;

        private readonly BanStore _banList;

        // Received data string.
        private readonly StringBuilder _receiveBuffer = new StringBuilder();

        /// <summary>The guid this connection registered; null until it has, and not changed after.</summary>
        public string SRSGuid { get; set; }

        /// <summary>
        /// Set when the client reconnected and its guid went to the new connection. This one is being closed,
        /// and what it still sends is ignored.
        /// </summary>
        internal volatile bool Replaced;

        /// <summary>
        /// The client's address, as bans see it (IPv4-mapped addresses as IPv4); set when it connects. Voice for
        /// the client's guid is accepted only from this address.
        /// </summary>
        public IPAddress RemoteAddress { get; private set; }

        /// <summary>Set once a message for another client's guid has been dropped and logged, so it is logged once.</summary>
        internal bool ReportedForeignGuid { get; set; }

        /// <summary>Set once voice for this client from another address has been dropped and logged, so it is logged once.</summary>
        internal bool ReportedVoiceFromElsewhere { get; set; }

        public SRSClientSession(ServerSync server, BanStore banList) : base(server)
        {
            _banList = banList;
        }

        protected override void OnConnected()
        {
            var clientIp = (IPEndPoint)Socket.RemoteEndPoint;
            RemoteAddress = BanStore.Normalize(clientIp.Address);

            if (_banList.Contains(clientIp.Address))
            {
                Logger.Warn("Disconnecting Banned Client -  " + clientIp.Address + " " + clientIp.Port);
                ((ServerSync)Server).Events.PublishConnectionRejected(clientIp.Address.ToString(), "banned");

                Disconnect();
            }
        }

        protected override void OnSent(long sent, long pending)
        {
            // Disconnect slow client with 50MB send buffer
            if (pending > 5e+7)
            {
                Logger.Error($"Disconnecting - pending is too large");
                Disconnect();
            }
        }

        protected override void OnDisconnected()
        {
            // The buffer is left alone: a reconnect closes this connection from another thread, while this one
            // may still be reading into it.
            ((ServerSync)Server).HandleDisconnect(this);
        }

        /// <summary>
        /// The complete messages in the buffer, which keeps only the unfinished line after them. False when a
        /// line is longer than <see cref="MaxMessageLength"/>: the connection is to be closed.
        /// </summary>
        private bool TryTakeMessages(out List<NetworkMessage> messages)
        {
            messages = new List<NetworkMessage>();
            var content = _receiveBuffer.ToString();
            var start = 0;
            int end;
            while ((end = content.IndexOf('\n', start)) >= 0)
            {
                var length = end - start;
                if (length > MaxMessageLength)
                {
                    return false;
                }

                var json = content.Substring(start, length).Trim();
                start = end + 1;
                if (json.Length == 0)
                {
                    continue;
                }

                try
                {
                    var networkMessage = JsonConvert.DeserializeObject<NetworkMessage>(json);
                    if (networkMessage != null)
                    {
                        messages.Add(networkMessage);
                    }
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, $"Unable to process JSON: \n {json}");
                }
            }

            _receiveBuffer.Remove(0, start);
            return _receiveBuffer.Length <= MaxMessageLength;
        }

        protected override void OnReceived(byte[] buffer, long offset, long size)
        {
            _receiveBuffer.Append(Encoding.UTF8.GetString(buffer, (int)offset, (int)size));

            var complete = TryTakeMessages(out var messages);
            foreach (var s in messages)
            {
                ((ServerSync)Server).HandleMessage(this, s);
            }

            if (!complete && IsConnected)
            {
                Logger.Warn($"Disconnecting {RemoteAddress} ({SRSGuid ?? "not registered"}): it sent more than {MaxMessageLength} characters without ending the message");
                _receiveBuffer.Clear();
                if (SRSGuid == null)
                {
                    ((ServerSync)Server).Events.PublishConnectionRejected(RemoteAddress?.ToString(), "message too long");
                }

                Disconnect();
            }
        }

        protected override void OnTrySendException(Exception ex)
        {
            Logger.Error(ex, $"Caught Client Session Exception");
        }

        protected override void OnError(SocketError error)
        {
            Logger.Error($"Caught Socket Error: {error}");
        }
    }
}
