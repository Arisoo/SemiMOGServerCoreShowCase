using Server.Network.Grpc;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RoomServer.GameRooms
{
    public partial class GameRoom
    {
        protected static ConcurrentDictionary<string, GameRoom> gamerooms = new ConcurrentDictionary<string, GameRoom>();
        public static async Task< Server.Network.Grpc.CreateRoomReply> CreateRoom(Server.Network.Grpc.CreateRoomAsk msg)
        {
            string roomKey = Guid.NewGuid().ToString();

            var rt = new CreateRoomReply
            {
                Success = true,
                RoomIp = Program.RoomIP,
                RoomPort = Program.RoomPort,
                RoomToken = roomKey
            };

            GameRoom room = new GameRoom();


            return rt;
        }
    }
}
