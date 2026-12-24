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
            var state = new PlayerGameState { coalition = 2, selected = 1, LastUpdate = DateTime.Now.Ticks };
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
                new[] { null, new RadioReceivingState { LastReceivedAt = DateTime.Now.Ticks, ReceivedOn = 1,
                    SentBy = other.Name, SpeakerGuid = other.ClientGuid }, null },
                new[] { other, null }, true));

            Assert.AreEqual(1, (int) json["version"]);
            Assert.IsTrue((bool) json["connected"]);
            Assert.AreEqual("Haluter", (string) json["self"]["name"]);
            Assert.AreEqual(3, ((JArray) json["self"]["radios"]).Count);
            Assert.AreEqual(2, (int) json["self"]["transmitting"]["radio"]);
            Assert.AreEqual(3, (int) json["self"]["transmitting"]["channel"]);
            Assert.AreEqual("AM", (string) json["self"]["transmitting"]["modulation"]);

            var heard = (JArray) json["receiving"];
            Assert.AreEqual(1, heard.Count);
            Assert.AreEqual(other.Name, (string) heard[0]["sentBy"]);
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
                new RadioSendingState(), new RadioReceivingState[3], new[] { friend, waiting, enemy }, true))["clients"];

            var friendRoster = clients.First(c => (string) c["guid"] == "friend")["roster"];
            Assert.AreEqual("GRIZZLY-6", (string) friendRoster["callsign"]);
            Assert.AreEqual("Bf 109 G-6 Late", (string) friendRoster["vehicle"]);
            Assert.AreEqual("BIE", (string) friendRoster["field"]);
            Assert.AreEqual("Bierset", (string) friendRoster["fieldName"]);

            var waitingRoster = clients.First(c => (string) c["guid"] == "waiting")["roster"];
            Assert.AreEqual(JTokenType.Null, waitingRoster["callsign"].Type);
            Assert.AreEqual(JTokenType.Null, waitingRoster["field"].Type);

            Assert.AreEqual(2, clients.Count);
            Assert.IsFalse(clients.Any(c => (string) c["guid"] == "enemy"));
        }

        [TestMethod]
        public void SnapshotLeavesOutQuietRadiosAndHiddenSpeakerNames()
        {
            var own = Radios(null, Am(1), Am(2));

            var json = JObject.Parse(LocalStatusSnapshot.Build(true, "me", "Haluter", own,
                new RadioSendingState { IsSending = false, SendingOn = 1 },
                new[]
                {
                    null,
                    new RadioReceivingState { LastReceivedAt = DateTime.Now.Ticks, ReceivedOn = 1, SentBy = "", SpeakerGuid = "friend" },
                    new RadioReceivingState { LastReceivedAt = DateTime.Now.AddSeconds(-5).Ticks, ReceivedOn = 2, SentBy = "Old", SpeakerGuid = "friend" }
                },
                new[] { new SRClient { ClientGuid = "friend", Coalition = 2 } }, true));

            Assert.AreEqual(JTokenType.Null, json["self"]["transmitting"].Type);
            var heard = (JArray) json["receiving"];
            Assert.AreEqual(1, heard.Count);
            Assert.AreEqual(JTokenType.Null, heard[0]["sentBy"].Type);
        }

        [TestMethod]
        public void RestrictsPlayersAndReceptionWithoutCurrentAccess()
        {
            var own = Radios(null, Am(2));
            var friend = new SRClient { Name = "Private", ClientGuid = "friend", Coalition = 2 };
            var heard = new RadioReceivingState { SentBy = friend.Name, SpeakerGuid = friend.ClientGuid };
            Func<bool, bool, short, JObject> snapshot = (connected, allow, controller) =>
            {
                heard.LastReceivedAt = DateTime.Now.Ticks;
                return JObject.Parse(LocalStatusSnapshot.Build(connected, "me", "Haluter", own,
                    new RadioSendingState { IsSending = true, SendingOn = 1 }, new[] { null, heard },
                    new[] { friend }, allow, controller));
            };

            AssertPersonalOnly(snapshot(false, true, 0));
            AssertPersonalOnly(snapshot(true, false, 0));
            own.LastUpdate = DateTime.Now.AddSeconds(-11).Ticks;
            AssertPersonalOnly(snapshot(true, true, 0));
            Assert.AreEqual(0, (int) snapshot(true, true, 0)["self"]["coalition"]);

            // RCI uses its assigned side, never a stale game side, and still respects server policy.
            AssertPersonalOnly(snapshot(true, true, 1));
            AssertPersonalOnly(snapshot(false, true, 2));
            AssertPersonalOnly(snapshot(true, false, 2));
            own.coalition = 0;
            var controllerView = snapshot(true, true, 2);
            Assert.AreEqual("Private", (string) controllerView["clients"][0]["name"]);
            Assert.AreEqual("Private", (string) controllerView["receiving"][0]["sentBy"]);

            own.LastUpdate = DateTime.Now.Ticks;
            foreach (short side in new short[] { 0, -1, 3 })
            {
                own.coalition = side;
                friend.Coalition = side;
                AssertPersonalOnly(snapshot(true, true, 0));
            }
        }

        private static void AssertPersonalOnly(JObject snapshot)
        {
            Assert.AreEqual(0, ((JArray) snapshot["clients"]).Count);
            Assert.AreEqual(0, ((JArray) snapshot["receiving"]).Count);
            Assert.AreEqual("Haluter", (string) snapshot["self"]["name"]);
            Assert.AreEqual(2, (int) snapshot["self"]["transmitting"]["channel"]);
            Assert.AreEqual(1, ((JArray) snapshot["self"]["radios"]).Count);
        }

        [TestMethod]
        public void StatusRechecksSideAndPermissionOnEveryRequest()
        {
            var own = Radios(null, Am(1));
            var players = new[]
            {
                new SRClient { ClientGuid = "a", Name = "SameName", Coalition = 1 },
                new SRClient { ClientGuid = "b", Name = "SameName", Coalition = 2 },
                new SRClient { ClientGuid = "c", Name = "Spectator", Coalition = 0 }
            };
            var allowed = true;
            var speaker = "b";
            var server = new LocalStatusServer(0, () => LocalStatusSnapshot.Build(true, "me", "Haluter", own, null,
                new[] { null, new RadioReceivingState { SpeakerGuid = speaker, SentBy = "SameName", LastReceivedAt = DateTime.Now.Ticks } },
                players, allowed));
            Assert.IsTrue(server.Start());
            try
            {
                Func<JObject> poll = () =>
                {
                    var response = Get(server.Port, "GET /status HTTP/1.1", "localhost");
                    return JObject.Parse(response.Substring(response.IndexOf('{')));
                };
                var initial = poll();
                Assert.AreEqual("b", (string) initial["clients"].Single()["guid"]);
                Assert.AreEqual(1, initial["receiving"].Count());
                own.coalition = 1;
                var switched = poll();
                Assert.AreEqual("a", (string) switched["clients"].Single()["guid"]);
                Assert.AreEqual(0, switched["receiving"].Count());
                speaker = null;
                Assert.AreEqual(0, poll()["receiving"].Count());
                speaker = "a";
                allowed = false;
                var restricted = poll();
                Assert.AreEqual(0, restricted["clients"].Count());
                Assert.AreEqual(0, restricted["receiving"].Count());
                allowed = true;
                own.coalition = 0;
                Assert.AreEqual(0, poll()["clients"].Count());
            }
            finally
            {
                server.Stop();
            }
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
