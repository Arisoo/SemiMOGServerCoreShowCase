using Common.DTO;
using Common.DTO.GatewayServer;
using MySqlX.XDevAPI;
using Org.BouncyCastle.Asn1.Ocsp;
using Server.SocketEngine;
using Server.SocketEngine.ClientSessions;
using ServerCommon.CacheMediator;
using ServerCommon.DBMediator.Models;
using ServerCommon.Log;
using System;
using System.Buffers.Binary;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TCPIPFrontServer.UserClient.Requests;

namespace TCPIPFrontServer
{
    public partial class GatewayClientSession : TypedPacketSession
    {
        
        // =========================================================================
        // 2. 도메인 로직 진입점 (원하시는 대로 편안하게 async/await 작성)
        // =========================================================================
        protected override async Task DispatchAsync(int type, string body)
        {
            try
            {
                // 항상 유저 액션 로그가 남으므로 초기화
                List<useraction_common_log> uac_loglist = new List<useraction_common_log>(10);
                PacketType packetType = (PacketType)type;
                DispatchReturnTuple? rtobj = null;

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
                if (packetType != PacketType.CheckInMatchingWorldRequest)
                {
                    // 아직 체크인(로그인)도 안 한 소켓이 다른 패킷을 쏘면 즉시 차단
                    if (accountSessionNode == null)
                    {
                        Close();
                        return;
                    }

                    var asn = await validLogInTokenAsync();
                    if(null == asn)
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
                    case PacketType.CheckInMatchingWorldRequest:
                        // CheckIn 내부에서 토큰 검증 후 accountSessionNode를 세팅함
                        rtobj = await CheckInMatchingWorld.ProcessAsync(this, body, uac_loglist);
                        break;

                    case PacketType.QueueMatchingRequest:
                        rtobj = await QueueMatching.ProcessAsync(this, body, uac_loglist);
                        break;

                    default:
                        Close();
                        return;
                }

                // 로직 처리 실패나 미반환 방어
                if (rtobj == null)
                {
                    Close();
                    return;
                }

                // -------------------------------------------------------------
                // [4단계: 공통 응답 전송 및 비동기 로깅] (CheckIn 포함 모든 패킷 공통)
                // -------------------------------------------------------------
                SendResponse(rtobj.response, rtobj.resPacketType);

                // 성공 응답이고 쌓인 로그가 있다면 백그라운드로 안전하게 전달
                if ((int)ErrorCode.Success == rtobj.response.errorcode && 0 < uac_loglist.Count)
                {
                    _ = LoggingHelper.PostFuncAsync(uac_loglist, CommonLogger);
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
