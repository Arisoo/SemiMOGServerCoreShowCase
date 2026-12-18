using Amazon.S3.Model;
using Common.DTO;
using Common.DTO.GameRoom;
using MemoryPack;
using RoomServer.GameRooms;
using Server.SocketEngine.ClientSessions;
using ServerCommon.CacheMediator;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RoomServer.UserClients
{
    public partial class RoomClientSession : TypedBinarySession
    {
        public GameRoom theGameRoom;
        protected void sendCommonErrorResponse(int reqtype, int ercode)
        {
            var erres = new CommonErrorResponse(reqtype, ercode);
            SendMemoryPack<CommonErrorResponse>((int)PacketType.CommonErrorResponse, erres);
        }
        private async Task onEnterGameRoomRequestAsync(int reqtype, byte[] bodyBytes)
        {
            if(RoomClientSession.State.UnAuth != state)
            {
                sendCommonErrorResponse(reqtype, (int)ErrorCode.ExpiredSession);
                return;
            }

            var req = MemoryPackSerializer.Deserialize<GameRoom_Enter_Request>(bodyBytes);

            var rtobj = await TokenManager.ValidLogInTokenAsync(req.LoginToken.ToString(), req.ContentsTicket);
            if (null == rtobj)
            {
                sendCommonErrorResponse(reqtype, (int)ErrorCode.ExpiredSession);
                return;
            }
            accountSessionNode = rtobj;
            _lastRedisRefreshTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            var gr = GameRooms.GameRoom.Find(req.RoomToken.ToString());
            if(null == gr)
            {
                sendCommonErrorResponse(reqtype, (int)ErrorCode.Room_NotFound);
                return;
            }

            var msg = new EnterPlayerRequest(accountSessionNode.accidx);
            Compact64BMessage payload = new Compact64BMessage();
            payload.PacketId = GameRoomRequestType.GameRoom_Enter_Request;
            payload.Payload.GameRoom_Enter_Request = msg;
            payload.Sender = this;
            //gr.InboundChannelOnStruct.Writer.
            gr.InboundChannelOnStruct.Writer.TryWrite(payload);

            state = State.WaitForEnterRoom;
        }
    }
}
