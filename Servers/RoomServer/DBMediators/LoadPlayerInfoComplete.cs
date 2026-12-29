using Common.DTO;
using RoomServer.GameRooms;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RoomServer.DBMediators
{
    public partial class LoadPlayerInfoComplete : LongTaskResult
    {
        public readonly PlayerInGameRoom player;
        public readonly ErrorCode ercode;

        public LoadPlayerInfoComplete(PlayerInGameRoom p, ErrorCode ec)
        {
            player = p;
            ercode = ec;
        }

        public override void Process()
        {
            player.gameRoom.OnLoadPlayerInfoComplete(player, ercode);
            //throw new NotImplementedException();
        }
    }
}
