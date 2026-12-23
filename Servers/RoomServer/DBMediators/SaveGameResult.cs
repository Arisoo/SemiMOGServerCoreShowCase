using Common.DTO;
using RoomServer.GameRooms;
using ServerCommon;
using ServerCommon.DBMediator.Contexts.GameDB;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RoomServer.DBMediators
{

    public readonly partial struct SaveGameResultComplete
    {
        public readonly ErrorCode ercode;

        public SaveGameResultComplete(ErrorCode ec)
        {
            ercode = ec;
        }
    }

    public partial class SaveGameResult : DBQueryRequest
    {
        public GameRoom gameRoom;
        public override async Task ProcessAsync()
        {
            try
            {
                Compact64BMessage msg = new Compact64BMessage(Common.DTO.GameRoom.GameRoomRequestType.SaveGameResultComplete, null);
                msg.Payload.SaveGameResultComplete = new SaveGameResultComplete(ErrorCode.Success);
                gameRoom.PushCompactMessage(ref msg, true);
            }
            catch
            {
                // push complete with error to player.gameRoom
                Compact64BMessage msg = new Compact64BMessage(Common.DTO.GameRoom.GameRoomRequestType.SaveGameResultComplete, null);
                msg.Payload.SaveGameResultComplete = new SaveGameResultComplete(ErrorCode.InternalError);
                gameRoom.PushCompactMessage(ref msg, true);
            }
        }
    }
}
