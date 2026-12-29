using Common;
using Common.DTO;
using Common.DTO.GatewayServer;
using System.Text;
using System.Text.Json;

namespace DummyTest
{
    public partial class MatchMakerProxy : ITypedStringPacketTCPIPConnectionReceiver
    {
        private TypedStringPacketTCPIPConnection? connection = null;

        public MatchMakerProxy()
        {
            connection = new TypedStringPacketTCPIPConnection(this);
        }
        
        public async Task Connect(string ip, int port)
        {
            await connection.ConnectAsync(ip, port);
        }

        public async Task CheckInMatchingWorld(string loginToken, long contentsTicket)
        {
            CheckInMatchingWorldRequest req = new CheckInMatchingWorldRequest();
            req.contentsTicket = contentsTicket;
            req.loginToken = loginToken;

            await connection.SendAsync((int)PacketType.CheckInMatchingWorldRequest, System.Text.Json.JsonSerializer.Serialize(req));
        }

        public void Close()
        {
            connection.Disconnect();
        }

        public void OnClose()
        {
            //throw new NotImplementedException();
        }

        public void OnReceive(int size, int type, string bodystring)
        {
            Console.WriteLine($"{type} {bodystring}");
            //throw new NotImplementedException();
            switch((PacketType)type)
            {
                case PacketType.CheckInMatchingWorldResponse:
                    {
                        QueueMatchingRequest req = new QueueMatchingRequest();
                        req.gameMode = (int)GameMode.Normal;
                        _ = connection.SendAsync((int)PacketType.QueueMatchingRequest, System.Text.Json.JsonSerializer.Serialize(req));

                    }
                    break;

                case PacketType.QueueMatchingResponse:
                    {
                    }
                    break;

                case PacketType.MatchingFindNotification:
                    {
                        Program.mfn = System.Text.Json.JsonSerializer.Deserialize<MatchingTicketNotification>(bodystring);
                        Program.state = Program.State.Room;
                    }
                    break;

                case PacketType.CommonErrorResponse:
                    {

                    }
                    break;
            }
        }
    }
}
