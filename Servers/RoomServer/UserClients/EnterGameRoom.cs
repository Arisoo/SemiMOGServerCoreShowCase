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
    /// <summary>
    /// onXXXX: 클라이언트가 보낸 메시지/패키을 실제 처리하는 함수, 순차적으로 1개씩 처리된다.
    /// </summary>
    public partial class RoomClientSession : TypedBinarySession
    {
        public GameRoom theGameRoom;
        public void SendCommonErrorResponse(int reqtype, int ercode)
        {
            var erres = new CommonErrorResponse(reqtype, ercode);
            SendMemoryPack<CommonErrorResponse>((int)PacketType.CommonErrorResponse, ref erres);
        }
        private async Task onEnterGameRoomRequestAsync(int reqtype, byte[]? bodyBytes)
        {
            if(RoomClientSession.State.UnAuth != state)
            {
                SendCommonErrorResponse(reqtype, (int)ErrorCode.ExpiredSession);
                return;
            }

            var req = MemoryPackSerializer.Deserialize<GameRoom_Enter_Request>(bodyBytes);

            var rtobj = await TokenManager.ValidLogInTokenAsync(req.LoginToken.ToString(), req.ContentsTicket);
            if (null == rtobj)
            {
                SendCommonErrorResponse(reqtype, (int)ErrorCode.ExpiredSession);
                return;
            }
            accountSessionNode = rtobj;
            _lastRedisRefreshTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            // theGameRoom 레퍼런싱은 GameRoom 안에서 처리하니 여기선 던져만 준다.
            var gr = GameRooms.GameRoom.Find(req.RoomToken.ToString());
            if(null == gr)
            {
                SendCommonErrorResponse(reqtype, (int)ErrorCode.Room_NotFound);
                return;
            }

            var msg = new EnterPlayerRequest(accountSessionNode.accidx);
            Compact64BMessage payload = new Compact64BMessage();
            payload.PacketId = GameRoomRequestType.GameRoom_Enter_Request;
            payload.Payload.GameRoom_Enter_Request = msg;
            payload.Sender = this;
            //gr.InboundChannelOnStruct.Writer.
            gr.PushCompactMessage(ref payload);

            state = State.WaitForEnterRoom;

            Console.WriteLine($"entergameroom push {accountSessionNode.accidx} {req.RoomToken.ToString()}");
        }

        /// <summary>
        /// 이 함수는 GameRoom Task 에서 호출한다.
        /// </summary>
        /// <param name="gr"></param>
        /// <param name="ercode"></param>
        public void OnEnterGameRoomResult(GameRoom gr, ErrorCode ercode)
        {
            if(ErrorCode.Success != ercode)
            {
                SendCommonErrorResponse((int)PacketType.GameRoom_Enter_Request, (int)ercode);
                // todo set delayclose or state change lock 등이 필요함
                return;
            }
            state = State.InRoom;
                        
            GameRoom_Enter_Response response = new GameRoom_Enter_Response(accountSessionNode.accidx);
            SendMemoryPack<GameRoom_Enter_Response>((int)PacketType.GameRoom_Enter_Response, ref response);

            theGameRoom = gr;
        }
    }
}
