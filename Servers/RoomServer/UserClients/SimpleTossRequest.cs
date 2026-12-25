using Common.DTO.GameRoom;
using MemoryPack;
using RoomServer.GameRooms;
using Server.SocketEngine.ClientSessions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RoomServer.UserClients
{
    public partial class RoomClientSession : TypedBinarySession
    {
        private async Task onReadyAsync(int reqtype, byte[]? bodyBytes)
        {
            // todo checkstate
            if (null == theGameRoom || State.InRoom != state)
            {
                return;
            }
            
            Compact64BMessage payload = new Compact64BMessage(Common.DTO.GameRoom.GameRoomRequestType.GameRoom_Ready_Request, this);            
            MemoryPackSerializer.Deserialize<GameRoom_Ready_Request>(bodyBytes, ref payload.Payload.GameRoom_Ready_Request);
            theGameRoom.PushCompactMessage(ref payload);

        }

        private async Task onCharMoveAsync(int reqtype, byte[]? bodyBytes)
        {
            // todo checkstate
            if (null == theGameRoom || State.InRoom != state)
            {
                return;
            }

            Compact64BMessage payload = new Compact64BMessage(Common.DTO.GameRoom.GameRoomRequestType.GameRoom_Move_Push, this);
            MemoryPackSerializer.Deserialize<GameRoom_Move_Push>(bodyBytes, ref payload.Payload.GameRoom_Move_Push);
            theGameRoom.PushCompactMessage(ref payload);

        }

        private async Task onCharSkillAsync(int reqtype, byte[]? bodyBytes)
        {
            // todo checkstate
            if (null == theGameRoom || State.InRoom != state)
            {
                return;
            }

            Compact64BMessage payload = new Compact64BMessage(Common.DTO.GameRoom.GameRoomRequestType.GameRoom_Use_Skill_Push, this);
            MemoryPackSerializer.Deserialize<GameRoom_Use_Skill_Push>(bodyBytes, ref payload.Payload.GameRoom_Use_Skill_Push);
            theGameRoom.PushCompactMessage(ref payload);

        }

        private async Task onLeaveGameAsync(int reqtype, byte[]? bodyBytes)
        {
            // todo checkstate
            if (null == theGameRoom || State.InRoom != state)
            {
                return;
            }

            Compact64BMessage payload = new Compact64BMessage(Common.DTO.GameRoom.GameRoomRequestType.GameRoom_Leave_Request, this);
            MemoryPackSerializer.Deserialize<GameRoom_Leave_Request>(bodyBytes, ref payload.Payload.GameRoom_Leave_Request);
            theGameRoom.PushCompactMessage(ref payload);

        }
    }
}