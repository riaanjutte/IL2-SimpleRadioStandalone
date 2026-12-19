using System;
using System.ComponentModel;
using System.Net;
using System.Net.Sockets;
#if !NETCOREAPP
using System.Windows.Media;
#endif
using Ciribob.IL2.SimpleRadio.Standalone.Common.Helpers;
using Newtonsoft.Json;

namespace Ciribob.IL2.SimpleRadio.Standalone.Common.Network
{
    public class SRClient : INotifyPropertyChanged
    {
        private int _coalition;
        private PlayerGameState _gameState;
        private IPEndPoint _voipPort;

        public string ClientGuid { get; set; }
        private string _name= "";
        public string Name
        {
            get
            {
                return _name;
            }
            set
            {
                if(value == null || value == "")
                {
                    value = "---";
                }

                if (_name != value)
                {
                    _name = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Name"));
                }
            }
        }

        public int Seat { get; set; }

        public string AssignedCallsign { get; set; }

        public string AssignedVehicle { get; set; }

        public string AssignedAirfield { get; set; }

        private ClientAccount _account;

        /// <summary>
        /// The roles the server shows for this client (see <see cref="ClientAccount"/>). Set by servers only: a
        /// server drops whatever a client sends here (<see cref="ClientAccount.RemoveClaims"/>). Left out of the JSON when null.
        /// </summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public ClientAccount Account
        {
            get { return _account; }
            set
            {
                if (ReferenceEquals(_account, value))
                {
                    return;
                }

                _account = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Account"));
            }
        }

        public int Coalition
        {
            get { return _coalition; }
            set
            {
                _coalition = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Coalition"));
            }
        }

#if !NETCOREAPP
        [JsonIgnore]
        public SolidColorBrush ClientCoalitionColour
        {
            get
            {
                switch (Coalition)
                {
                    case 0:
                        return new SolidColorBrush(Colors.White);
                    case 1:
                        return new SolidColorBrush(Colors.Red);
                    case 2:
                        return new SolidColorBrush(Colors.Blue);
                    default:
                        return new SolidColorBrush(Colors.White);
                }
            }
        }
#endif

        [JsonIgnore]
        public bool Muted { get; set; }

        [JsonIgnore]
        public long LastUpdate { get; set; }

        [JsonIgnore]
        public IPEndPoint VoipPort
        {
            get { return _voipPort; }
            set
            {
                if (Equals(_voipPort, value))
                {
                    return;
                }

                _voipPort = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("VoipPort"));
            }
        }

        [JsonIgnore]
        public long LastRadioUpdateSent { get; set; }

        public PlayerGameState GameState
        {
            get { return _gameState; }
            set
            {
                if (ReferenceEquals(_gameState, value))
                {
                    return;
                }

                _gameState = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("GameState"));
            }
        }

        // Used by server client list to display last frequency client transmitted on
        private string _transmittingFrequency;
        [JsonIgnore]
        public string TransmittingFrequency
        {
            get { return _transmittingFrequency; }
            set
            {
                if (_transmittingFrequency != value)
                {
                    _transmittingFrequency = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("TransmittingFrequency"));
                }
            }
        }

        // Used by server client list to remove last frequency client transmitted on after threshold
        [JsonIgnore]
        public DateTime LastTransmissionReceived { get; set; }
        
        //is an SRSClientSession but dont want to include the dependancy for now
        [JsonIgnore]
        public object ClientSession { get; set; }

        public event PropertyChangedEventHandler PropertyChanged;

        public override string ToString()
        {
            string side;

            if (Coalition == 1)
            {
                side = "Red";
            }
            else if (Coalition == 2)
            {
                side = "Blue";
            }
            else
            {
                side = "Spectator";
            }
            return Name == "" ? "Unknown" : Name + " - " + side;
        }
    }
}
