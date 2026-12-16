using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NLog;

namespace Ciribob.IL2.SimpleRadio.Standalone.Client.Network
{
    /// <summary>
    /// Serves the local status API: "GET /status" on 127.0.0.1 returns the JSON from a snapshot callback.
    /// Read-only and loopback only. A plain TCP listener is used because HttpListener needs a URL
    /// reservation when SRS is not elevated, and http.sys is not available under Wine.
    /// </summary>
    public sealed class LocalStatusServer
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        private readonly int _port;
        private readonly Func<string> _snapshot;
        private TcpListener _listener;

        public LocalStatusServer(int port, Func<string> snapshot)
        {
            _port = port;
            _snapshot = snapshot;
        }

        /// <summary>The port actually listened on (differs from the one asked for only when that was 0).</summary>
        public int Port => ((IPEndPoint) _listener?.LocalEndpoint)?.Port ?? _port;

        /// <summary>Starts listening. Returns false, after logging why, if the port can't be used.</summary>
        public bool Start()
        {
            try
            {
                _listener = new TcpListener(IPAddress.Loopback, _port);
                _listener.Start();
            }
            catch (SocketException ex)
            {
                Logger.Warn($"Local status API not started: port {_port} is unavailable ({ex.SocketErrorCode})");
                _listener = null;
                return false;
            }

            Logger.Info($"Local status API listening on http://127.0.0.1:{Port}/status");
            Task.Run(AcceptLoop);
            return true;
        }

        public void Stop()
        {
            var listener = _listener;
            _listener = null;
            listener?.Stop();
        }

        private async Task AcceptLoop()
        {
            while (_listener != null)
            {
                TcpClient client;
                try
                {
                    client = await _listener.AcceptTcpClientAsync().ConfigureAwait(false);
                }
                catch (Exception) when (_listener == null)
                {
                    return; // stopped
                }
                catch (Exception ex)
                {
                    Logger.Warn(ex, "Local status API stopped accepting connections");
                    return;
                }

                _ = Task.Run(() => Serve(client));
            }
        }

        private void Serve(TcpClient client)
        {
            using (client)
            {
                try
                {
                    client.ReceiveTimeout = 2000;
                    client.SendTimeout = 2000;
                    var stream = client.GetStream();
                    var request = ReadHeaders(stream);
                    Respond(stream, request);
                }
                catch (Exception ex) when (ex is IOException || ex is SocketException || ex is ObjectDisposedException)
                {
                    // The caller went away or was too slow; nothing to answer.
                }
                catch (Exception ex)
                {
                    Logger.Warn(ex, "Local status API request failed");
                }
            }
        }

        private static string ReadHeaders(Stream stream)
        {
            var buffer = new byte[8192];
            var length = 0;
            while (length < buffer.Length)
            {
                var read = stream.Read(buffer, length, buffer.Length - length);
                if (read == 0)
                {
                    break;
                }

                length += read;
                if (Encoding.ASCII.GetString(buffer, 0, length).Contains("\r\n\r\n"))
                {
                    break;
                }
            }

            return Encoding.ASCII.GetString(buffer, 0, length);
        }

        private void Respond(Stream stream, string request)
        {
            var lines = request.Split(new[] { "\r\n" }, StringSplitOptions.None);
            var requestLine = lines[0].Split(' ');

            if (requestLine.Length < 2 || !HasLocalHost(lines))
            {
                // A Host other than 127.0.0.1 or localhost means a web page reached us by DNS rebinding.
                Write(stream, "400 Bad Request", "text/plain", "Bad request");
            }
            else if (requestLine[0] != "GET")
            {
                Write(stream, "405 Method Not Allowed", "text/plain", "Only GET is supported");
            }
            else if (requestLine[1] != "/status")
            {
                Write(stream, "404 Not Found", "text/plain", "Use GET /status");
            }
            else
            {
                Write(stream, "200 OK", "application/json; charset=utf-8", _snapshot());
            }
        }

        private static bool HasLocalHost(string[] lines)
        {
            foreach (var line in lines)
            {
                if (!line.StartsWith("Host:", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var host = line.Substring(5).Trim();
                var colon = host.LastIndexOf(':');
                if (colon > 0 && !host.EndsWith("]"))
                {
                    host = host.Substring(0, colon);
                }

                return host == "127.0.0.1" || host.Equals("localhost", StringComparison.OrdinalIgnoreCase);
            }

            return true; // HTTP/1.0 callers may send no Host; a browser always does.
        }

        private static void Write(Stream stream, string status, string contentType, string body)
        {
            var bodyBytes = Encoding.UTF8.GetBytes(body);
            var head = $"HTTP/1.1 {status}\r\nContent-Type: {contentType}\r\nContent-Length: {bodyBytes.Length}\r\n" +
                       "Cache-Control: no-store\r\nConnection: close\r\n\r\n";
            var headBytes = Encoding.ASCII.GetBytes(head);
            stream.Write(headBytes, 0, headBytes.Length);
            stream.Write(bodyBytes, 0, bodyBytes.Length);
        }
    }
}
