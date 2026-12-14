using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace Ciribob.IL2.SimpleRadio.Standalone.Common.Network
{
    /// <summary>
    /// What a server vouches for about a client: the roles of the credential it connected with that the server shows
    /// to everyone, such as an RCI controller's codename and coalition. Only a server sets it; a server overwrites
    /// whatever a client sends in it, and an older server never sends it. Null for a client without one.
    /// </summary>
    public class ClientAccount
    {
        /// <summary>The role of a server-checked RCI controller; its fields are "codename" and "coalition".</summary>
        public const string RciRoleId = "rci";

        public const string RciCodenameField = "codename";
        public const string RciCoalitionField = "coalition";

        public List<ClientAccountRole> Roles { get; set; } = new List<ClientAccountRole>();

        /// <summary>The role with this id, or null.</summary>
        public ClientAccountRole FindRole(string roleId)
        {
            return Roles?.FirstOrDefault(role => role != null && string.Equals(role.Id, roleId, StringComparison.Ordinal));
        }

        /// <summary>
        /// Removes every account from a message a client sent, before a server reads it: only servers set accounts,
        /// so a client can't claim a role.
        /// </summary>
        public static void RemoveClaims(NetworkMessage message)
        {
            if (message == null)
            {
                return;
            }

            if (message.Client != null)
            {
                message.Client.Account = null;
            }

            if (message.Clients != null)
            {
                foreach (var client in message.Clients)
                {
                    if (client != null)
                    {
                        client.Account = null;
                    }
                }
            }
        }

        [JsonIgnore]
        public bool IsEmpty => Roles == null || Roles.All(role => role == null);

        /// <summary>Same roles with the same fields, in the same order.</summary>
        public static bool AreEqual(ClientAccount left, ClientAccount right)
        {
            var leftRoles = left?.Roles?.Where(role => role != null).ToList() ?? new List<ClientAccountRole>();
            var rightRoles = right?.Roles?.Where(role => role != null).ToList() ?? new List<ClientAccountRole>();
            if (leftRoles.Count != rightRoles.Count)
            {
                return false;
            }

            for (var i = 0; i < leftRoles.Count; i++)
            {
                if (!ClientAccountRole.AreEqual(leftRoles[i], rightRoles[i]))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>One role a server shows for a client: its id and the field values the role shows.</summary>
    public class ClientAccountRole
    {
        public string Id { get; set; }

        public Dictionary<string, string> Fields { get; set; } = new Dictionary<string, string>();

        /// <summary>The value of a field, or null.</summary>
        public string Get(string key)
        {
            return key != null && Fields != null && Fields.TryGetValue(key, out var value) ? value : null;
        }

        public static bool AreEqual(ClientAccountRole left, ClientAccountRole right)
        {
            if (left == null || right == null)
            {
                return left == null && right == null;
            }

            if (!string.Equals(left.Id, right.Id, StringComparison.Ordinal))
            {
                return false;
            }

            var leftFields = left.Fields ?? new Dictionary<string, string>();
            var rightFields = right.Fields ?? new Dictionary<string, string>();
            return leftFields.Count == rightFields.Count &&
                   leftFields.All(pair => rightFields.TryGetValue(pair.Key, out var value) &&
                                          string.Equals(pair.Value, value, StringComparison.Ordinal));
        }
    }
}
