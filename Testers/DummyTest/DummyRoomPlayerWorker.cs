using Common.DTO;
using Common.DTO.GameRoom;
using Common.DTO.GatewayServer;
using MemoryPack;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DummyTest
{
    public partial class DummyRoomPlayerWorker : ITypedBinaryPacketTCPIPConnectionReceiver
    {
        public enum State
        {
            Ready,
            InPlay
        }
        protected State state;
        public long accidx;
        public string loginToken;
        public long contentsTicket;
        public MatchingTicketNotification matchinfo;

        private TypedBinaryPacketTCPIPConnection? connection = null;

        public DummyRoomPlayerWorker()
        {
            connection = new TypedBinaryPacketTCPIPConnection(this);
        }

        public void OnClose()
        {
            
        }

        public void OnReceive(int size, int type, byte[]? bodystring)
        {
            switch ((PacketType)type) 
            {
                case PacketType.GameRoom_Enter_Response:
                    Console.WriteLine("GameRoom_Enter_Response");
                    break;

                case PacketType.GameRoom_BeReady_Notification:
                    {
                        Console.WriteLine("GameRoom_BeReady_Notification");
                        GameRoom_Ready_Request request = new GameRoom_Ready_Request(accidx);
                        _ = connection.SendAsync((int)PacketType.GameRoom_Ready_Request, MemoryPackSerializer.Serialize(request));
                    }
                    break;

                case PacketType.GameRoom_Start_Notification:
                    state = State.InPlay;
                    Console.WriteLine("GameRoom_Start_Notification");
                    break;
            }
        }

        public async Task RunAsync()
        {
            // connect
            await connection.ConnectAsync(matchinfo.room_ip, matchinfo.room_port);

            // enterroom
            Console.WriteLine($"entergameroom {matchinfo.room_token}");
            GameRoom_Enter_Request request = new GameRoom_Enter_Request(loginToken, contentsTicket, matchinfo.room_token);
            await connection.SendAsync((int)PacketType.GameRoom_Enter_Request, MemoryPackSerializer.Serialize(request));

            // 이후엔 OnReceive에서 relation

            while (true)
            {
                if(State.InPlay == state)
                {
                    // 주기적으로 move를 날리는등.. 본격 게임루프
                    GameRoom_Move_Push push = new GameRoom_Move_Push(accidx, 0, 0, 0);
                    await connection.SendAsync((int)PacketType.GameRoom_Move_Push, MemoryPackSerializer.Serialize(push));
                    await Task.Delay(100);
                }
                else
                {
                    await Task.Delay(1000);
                }
            }

        }
    }
}
