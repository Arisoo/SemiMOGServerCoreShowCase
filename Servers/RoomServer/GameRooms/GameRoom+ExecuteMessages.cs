using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RoomServer.GameRooms
{
    public partial class GameRoom
    {
        protected void ExecuteMessage(ref Compact64BMessage climsg)
        {
            
            switch (climsg.PacketId)
            {
                case Common.DTO.GameRoom.GameRoomRequestType.GameRoom_Enter_Request: enterPlayer(ref climsg); break;
            }
        }
    }
}
