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
        private async Task onReadyAsync(int reqtype, byte[] bodyBytes)
        {
            // todo checkstate
            if (null == theGameRoom || State.InRoom != state)
            {
                return;
            }
            var req = MemoryPackSerializer.Deserialize<GameRoom_Ready_Request>(bodyBytes);
            Compact64BMessage payload = new Compact64BMessage(Common.DTO.GameRoom.GameRoomRequestType.GameRoom_Ready_Request, this);
            payload.Payload.GameRoom_Ready_Request = req;
            theGameRoom.InboundChannelOnStruct.Writer.TryWrite(payload);

        }

        private async Task onCharMoveAsync(int reqtype, byte[] bodyBytes)
        {
            // todo checkstate
            if (null == theGameRoom || State.InRoom != state)
            {
                return;
            }
            var req = MemoryPackSerializer.Deserialize<GameRoom_Char_Move_Request>(bodyBytes);
            Compact64BMessage payload = new Compact64BMessage(Common.DTO.GameRoom.GameRoomRequestType.GameRoom_Char_Move_Request, this);
            payload.Payload.GameRoom_Char_Move_Request = req;
            theGameRoom.InboundChannelOnStruct.Writer.TryWrite(payload);

        }

        private async Task onCharSkillAsync(int reqtype, byte[] bodyBytes)
        {
            // todo checkstate
            if (null == theGameRoom || State.InRoom != state)
            {
                return;
            }

            var req = MemoryPackSerializer.Deserialize<GameRoom_Char_Skill_Request>(bodyBytes);
            Compact64BMessage payload = new Compact64BMessage(Common.DTO.GameRoom.GameRoomRequestType.GameRoom_Char_Skill_Request, this);
            payload.Payload.GameRoom_Char_Skill_Request = req;
            theGameRoom.InboundChannelOnStruct.Writer.TryWrite(payload);

        }

        private async Task onLeaveGameAsync(int reqtype, byte[] bodyBytes)
        {
            // todo checkstate
            if (null == theGameRoom || State.InRoom != state)
            {
                return;
            }

            var req = MemoryPackSerializer.Deserialize<GameRoom_Leave_Request>(bodyBytes);
            Compact64BMessage payload = new Compact64BMessage(Common.DTO.GameRoom.GameRoomRequestType.GameRoom_Leave_Request, this);
            payload.Payload.GameRoom_Leave_Request = req;
            theGameRoom.InboundChannelOnStruct.Writer.TryWrite(payload);

        }
    }
}