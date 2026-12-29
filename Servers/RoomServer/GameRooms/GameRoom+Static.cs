using Microsoft.Extensions.Logging;
using MySqlX.XDevAPI;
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

        public static GameRoom Find(string Key)
        {
            gamerooms.TryGetValue(Key, out var room);
            return room;
        }

        /// <summary>
        /// GameRoom을 생성하고, 해당룸의 Loop를 곧바로 시작 시킨다.
        /// </summary>
        /// <param name="msg"></param>
        /// <returns></returns>
        public static async Task< Server.Network.Grpc.CreateRoomReply> CreateRoomAsync(Server.Network.Grpc.CreateRoomAsk msg)
        {
            string roomKey = Guid.NewGuid().ToString();

            var rt = new CreateRoomReply
            {
                Success = true,
                RoomIp = Program.RoomIP,
                RoomPort = Program.RoomPort,
                RoomToken = roomKey
            };

            GameRoom room = new GameRoom(roomKey);
            gamerooms.TryAdd(roomKey, room);
            Program.CommonLogger.LogInformation($"room {roomKey} created - {gamerooms.Count}");
            room.Start();

            return rt;
        }
    }
}
