using Common.DTO;
using Microsoft.Extensions.Logging;
using Server.SocketEngine;
using Server.SocketEngine.ClientSessions;
using ServerCommon.DBMediator.Models;
using ServerCommon.Log;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace RoomServer.UserClients
{
    public partial class RoomClientSession : TypedPacketSession
    {
        public RoomClientSession(Socket socket, BufferManager bufferManager, ILogger logger) : base(socket, bufferManager, logger)
        {

        }

        protected override async Task DispatchAsync(int type, string body)
        {
            try
            {
                PacketType packetType = (PacketType)type;
                
                // -------------------------------------------------------------
                // [1단계: 사전 검증] '미정의 패킷'과 'Response 패킷' 차단!
                // -------------------------------------------------------------
                //if (!AllowedClientPackets.Contains(packetType))
                //{
                //    // 정의되지 않았거나, 서버 전용(Response 등) 패킷을 쐈다면 즉시 차단
                //    Close();
                //    return;
                //}
                if (packetType <= PacketType.Client_Range_Start || packetType >= PacketType.Client_Range_End)
                {
                    Close();
                    return;
                }


                // -------------------------------------------------------------
                // [2단계: 세션 및 토큰 갱신]
                // -------------------------------------------------------------
                if (packetType != PacketType.GameRoom_Enter_Request)
                {
                    // 아직 체크인(로그인)도 안 한 소켓이 다른 패킷을 쏘면 즉시 차단
                    if (accountSessionNode == null)
                    {
                        Close();
                        return;
                    }

                    var asn = await validLogInTokenAsync();
                    if (null == asn)
                    {
                        SendResponse(new ResponseBase { errorcode = (int)ErrorCode.ExpiredSession }, (int)PacketType.CommonErrorResponse);
                        Close();
                        return;
                    }
                    accountSessionNode = asn;

                }

                // -------------------------------------------------------------
                // [3단계: 비즈니스 로직 디스패치]
                //  TCPIPFrontServer(Gateway)는 request per thread , API 형태로 처리하니 여기서 곧바로 로직 처리를 호출
                // -------------------------------------------------------------
                switch (packetType)
                {
                    case PacketType.GameRoom_Enter_Request:
                        
                        break;

                    default:
                        Close();
                        return;
                }

            }
            catch (Exception ex)
            {
                // 예외 발생 시 보안을 위해 소켓 강제 차단
                Close();
            }
        }
    }
}
