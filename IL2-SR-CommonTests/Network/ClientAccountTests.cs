using System.Collections.Generic;
using Ciribob.IL2.SimpleRadio.Standalone.Common.Network;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Ciribob.IL2.SimpleRadio.Standalone.Common.Tests.Network
{
    [TestClass]
    public class ClientAccountTests
    {
        [TestMethod]
        public void AClientWithoutAnAccountSendsNoAccountField()
        {
            var json = new NetworkMessage
            {
                MsgType = NetworkMessage.MessageType.UPDATE,
                Client = new SRClient { ClientGuid = "pilot", Name = "Pilot", Coalition = 1 }
            }.Encode();

            Assert.IsFalse(json.Contains("Account"), json);
            Assert.IsFalse(JsonConvert.SerializeObject(new SRClient { Name = "Pilot" }).Contains("Account"));
        }

        [TestMethod]
        public void AnAccountTravelsWithItsRolesAndFields()
        {
            var json = new NetworkMessage
            {
                MsgType = NetworkMessage.MessageType.UPDATE,
                Client = new SRClient { ClientGuid = "rudy", Name = "RUDY", Coalition = 1, Account = Rci("RUDY", "1") }
            }.Encode();

            var role = JObject.Parse(json)["Client"]["Account"]["Roles"][0];
            Assert.AreEqual("rci", (string)role["Id"]);
            Assert.AreEqual("RUDY", (string)role["Fields"]["codename"]);

            var read = JsonConvert.DeserializeObject<NetworkMessage>(json).Client.Account;
            Assert.AreEqual("RUDY", read.FindRole(ClientAccount.RciRoleId).Get(ClientAccount.RciCodenameField));
            Assert.IsNull(read.FindRole("instructor"));
        }

        [TestMethod]
        public void AMessageFromAnOlderServerHasNoAccount()
        {
            var message = JsonConvert.DeserializeObject<NetworkMessage>(
                "{\"MsgType\":0,\"Client\":{\"ClientGuid\":\"pilot\",\"Name\":\"RUDY___RCI\",\"Coalition\":1}}");

            Assert.IsNull(message.Client.Account);
        }

        [TestMethod]
        public void RemoveClaimsClearsEveryAccountInAMessage()
        {
            var message = new NetworkMessage
            {
                Client = new SRClient { ClientGuid = "a", Account = Rci("FAKE", "1") },
                Clients = new List<SRClient>
                {
                    new SRClient { ClientGuid = "b", Account = Rci("FAKE", "2") },
                    null
                }
            };

            ClientAccount.RemoveClaims(message);

            Assert.IsNull(message.Client.Account);
            Assert.IsNull(message.Clients[0].Account);
            ClientAccount.RemoveClaims(null);
            ClientAccount.RemoveClaims(new NetworkMessage());
        }

        [TestMethod]
        public void AccountsAreEqualWithTheSameRolesAndFields()
        {
            Assert.IsTrue(ClientAccount.AreEqual(null, null));
            Assert.IsTrue(ClientAccount.AreEqual(null, new ClientAccount()));
            Assert.IsTrue(ClientAccount.AreEqual(Rci("RUDY", "1"), Rci("RUDY", "1")));
            Assert.IsFalse(ClientAccount.AreEqual(Rci("RUDY", "1"), Rci("RUDY", "2")));
            Assert.IsFalse(ClientAccount.AreEqual(Rci("RUDY", "1"), null));
        }

        internal static ClientAccount Rci(string codename, string coalition)
        {
            var fields = new Dictionary<string, string>();
            if (codename != null)
            {
                fields[ClientAccount.RciCodenameField] = codename;
            }

            if (coalition != null)
            {
                fields[ClientAccount.RciCoalitionField] = coalition;
            }

            return new ClientAccount
            {
                Roles = new List<ClientAccountRole> { new ClientAccountRole { Id = ClientAccount.RciRoleId, Fields = fields } }
            };
        }
    }
}
