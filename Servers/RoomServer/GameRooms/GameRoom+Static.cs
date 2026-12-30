using Microsoft.Extensions.Logging;
using MySqlX.XDevAPI;
using RoomServer.GameRooms.RealTimeCombats;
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

            // todo 생성자에서 미리 필요한 객체들을 다 생성해둔다.
            //  pool관련, player객체도
            GameRoom room = new GameRoom(roomKey, CalculatePoolSpec());
            gamerooms.TryAdd(roomKey, room);
            Program.CommonLogger.LogInformation($"room {roomKey} created - {gamerooms.Count}");
            room.Start();

            return rt;
        }

        private static RoomEffectPoolSpec CalculatePoolSpec()
        {
            var poolspec = new RoomEffectPoolSpec
            {
                AbnormalStateCount = 10 * 2,
                BuffCount = 50 * 2,
                DebuffCount = 50 * 2,
                DotCount = 10 * 2,
                HotCount = 10 * 2
            };
            return poolspec;
        }
    }
}
