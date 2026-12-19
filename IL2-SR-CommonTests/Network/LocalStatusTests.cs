using System;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using Ciribob.IL2.SimpleRadio.Standalone.Client.Network;
using Ciribob.IL2.SimpleRadio.Standalone.Common.Network;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;

namespace Ciribob.IL2.SimpleRadio.Standalone.Common.Tests.Network
{
    [TestClass]
    public class LocalStatusTests
    {
        private static RadioInformation Am(int channel)
        {
            return new RadioInformation
            {
                modulation = RadioInformation.Modulation.AM,
                freq = PlayerGameState.START_FREQ + PlayerGameState.CHANNEL_OFFSET * channel,
                channel = channel
            };
        }

        private static PlayerGameState Radios(params RadioInformation[] radios)
        {
            var state = new PlayerGameState { coalition = 2, selected = 1 };
            state.radios = radios;
            return state;
        }

        [TestMethod]
        public void SnapshotListsOwnRadiosTransmissionAndOtherClients()
        {
            var own = Radios(new RadioInformation { modulation = RadioInformation.Modulation.INTERCOM }, Am(1), Am(3));
            var other = new SRClient
            {
                ClientGuid = "other",
                Name = "ITAF_Graycap",
                Coalition = 2,
                // Channel numbers are not sent over the network, so they come from the frequency.
                GameState = Radios(null, new RadioInformation
                {
                    modulation = RadioInformation.Modulation.AM,
                    freq = PlayerGameState.START_FREQ + PlayerGameState.CHANNEL_OFFSET * 2
                }, new RadioInformation())
            };

            var json = JObject.Parse(LocalStatusSnapshot.Build(true, "me", "Haluter", own,
                new RadioSendingState { IsSending = true, SendingOn = 2 },
                new[] { null, new RadioReceivingState { LastReceivedAt = DateTime.Now.Ticks, ReceivedOn = 1, SentBy = "Broadway" }, null },
                new[] { other, null }));

            Assert.AreEqual(1, (int) json["version"]);
            Assert.IsTrue((bool) json["connected"]);
            Assert.AreEqual("Haluter", (string) json["self"]["name"]);
            Assert.AreEqual(3, ((JArray) json["self"]["radios"]).Count);
            Assert.AreEqual(2, (int) json["self"]["transmitting"]["radio"]);
            Assert.AreEqual(3, (int) json["self"]["transmitting"]["channel"]);
            Assert.AreEqual("AM", (string) json["self"]["transmitting"]["modulation"]);

            var heard = (JArray) json["receiving"];
            Assert.AreEqual(1, heard.Count);
            Assert.AreEqual("Broadway", (string) heard[0]["sentBy"]);
            Assert.AreEqual(1, (int) heard[0]["channel"]);

            var clients = (JArray) json["clients"];
            Assert.AreEqual(1, clients.Count);
            Assert.AreEqual("ITAF_Graycap", (string) clients[0]["name"]);
            // The null intercom and the disabled radio are left out.
            Assert.AreEqual(1, ((JArray) clients[0]["radios"]).Count);
            Assert.AreEqual(2, (int) clients[0]["radios"][0]["channel"]);
        }

        [TestMethod]
        public void SnapshotGivesRosterDetailsForOwnSideOnly()
        {
            var own = Radios(null, Am(1)); // coalition 2
            var friend = new SRClient
            {
                ClientGuid = "friend", Name = "ITAF_Graycap", Coalition = 2,
                AssignedCallsign = "GRIZZLY-6", AssignedVehicle = "Bf 109 G-6 Late", AssignedAirfield = "Bierset",
                GameState = Radios(null, Am(1))
            };
            var waiting = new SRClient { ClientGuid = "waiting", Name = "ATAG_Rush", Coalition = 2, GameState = Radios(null, Am(3)) };
            var enemy = new SRClient
            {
                ClientGuid = "enemy", Name = "Bandit", Coalition = 1,
                AssignedCallsign = "RED-1", AssignedVehicle = "Yak-1", AssignedAirfield = "Bierset",
                GameState = Radios(null, Am(1))
            };

            var clients = (JArray) JObject.Parse(LocalStatusSnapshot.Build(true, "me", "Haluter", own,
                new RadioSendingState(), new RadioReceivingState[3], new[] { friend, waiting, enemy }))["clients"];

            var friendRoster = clients.First(c => (string) c["guid"] == "friend")["roster"];
            Assert.AreEqual("GRIZZLY-6", (string) friendRoster["callsign"]);
            Assert.AreEqual("Bf 109 G-6 Late", (string) friendRoster["vehicle"]);
            Assert.AreEqual("BIE", (string) friendRoster["field"]);
            Assert.AreEqual("Bierset", (string) friendRoster["fieldName"]);

            var waitingRoster = clients.First(c => (string) c["guid"] == "waiting")["roster"];
            Assert.AreEqual(JTokenType.Null, waitingRoster["callsign"].Type);
            Assert.AreEqual(JTokenType.Null, waitingRoster["field"].Type);

            // The Pilot Roster shows only your own side, so the API doesn't give the enemy's details either.
            Assert.AreEqual(JTokenType.Null, clients.First(c => (string) c["guid"] == "enemy")["roster"].Type);
        }

        [TestMethod]
        public void SnapshotLeavesOutQuietRadiosAndHiddenSpeakerNames()
        {
            var own = Radios(null, Am(1), Am(2));

            var json = JObject.Parse(LocalStatusSnapshot.Build(false, "me", "Haluter", own,
                new RadioSendingState { IsSending = false, SendingOn = 1 },
                new[]
                {
                    null,
                    new RadioReceivingState { LastReceivedAt = DateTime.Now.Ticks, ReceivedOn = 1, SentBy = "" },
                    new RadioReceivingState { LastReceivedAt = DateTime.Now.AddSeconds(-5).Ticks, ReceivedOn = 2, SentBy = "Old" }
                },
                null));

            Assert.AreEqual(JTokenType.Null, json["self"]["transmitting"].Type);
            var heard = (JArray) json["receiving"];
            Assert.AreEqual(1, heard.Count);
            Assert.AreEqual(JTokenType.Null, heard[0]["sentBy"].Type);
            Assert.AreEqual(0, ((JArray) json["clients"]).Count);
        }

        [TestMethod]
        public void ServerAnswersStatusOnLoopbackAndRejectsOtherRequests()
        {
            var server = new LocalStatusServer(0, () => "{\"version\":1}");
            Assert.IsTrue(server.Start());
            try
            {
                StringAssert.StartsWith(Get(server.Port, "GET /status HTTP/1.1", "127.0.0.1"), "HTTP/1.1 200 OK");
                StringAssert.EndsWith(Get(server.Port, "GET /status HTTP/1.1", "localhost"), "{\"version\":1}");
                StringAssert.StartsWith(Get(server.Port, "GET / HTTP/1.1", "localhost"), "HTTP/1.1 404");
                StringAssert.StartsWith(Get(server.Port, "POST /status HTTP/1.1", "localhost"), "HTTP/1.1 405");
                // A web page reaching the port through DNS rebinding carries its own host name.
                StringAssert.StartsWith(Get(server.Port, "GET /status HTTP/1.1", "evil.example"), "HTTP/1.1 400");
            }
            finally
            {
                server.Stop();
            }
        }

        [TestMethod]
        public void ServerReportsAPortInUse()
        {
            var first = new LocalStatusServer(0, () => "{}");
            Assert.IsTrue(first.Start());
            try
            {
                Assert.IsFalse(new LocalStatusServer(first.Port, () => "{}").Start());
            }
            finally
            {
                first.Stop();
            }
        }

        private static string Get(int port, string requestLine, string host)
        {
            using (var client = new TcpClient("127.0.0.1", port))
            {
                var stream = client.GetStream();
                var request = Encoding.ASCII.GetBytes($"{requestLine}\r\nHost: {host}:{port}\r\n\r\n");
                stream.Write(request, 0, request.Length);
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    return reader.ReadToEnd();
                }
            }
        }
    }
}
