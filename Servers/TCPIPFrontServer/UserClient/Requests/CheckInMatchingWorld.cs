using Amazon.Runtime.Credentials.Internal;
using Common.DTO;
using Common.DTO.GatewayServer;
using Org.BouncyCastle.Asn1.Ocsp;
using ServerCommon.CacheMediator;
using ServerCommon.DBMediator.Models;
using ServerCommon.Log;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TCPIPFrontServer.UserClient.Requests
{
    public static class CheckInMatchingWorld
    {
        public static async Task<DispatchReturnTuple> ProcessAsync(GatewayClientSession session, string body, List<useraction_common_log> uacloglist)
        {
            DispatchReturnTuple rtobj = new DispatchReturnTuple();
            rtobj.preValidToken = true;
            rtobj.response = new CheckInMatchingWorldResponse();
            rtobj.resPacketType = (int)Common.DTO.GatewayServer.PacketType.CheckInMatchingWorldResponse;
            var request = Newtonsoft.Json.JsonConvert.DeserializeObject<CheckInMatchingWorldRequest>(body);

            // redis 검증
            session.accountSessionNode = await TokenManager.ValidLogInTokenAsync(request.loginToken, request.contentsTicket);
            if (null == session.accountSessionNode)
            {
                rtobj.response.errorcode = (int)ErrorCode.ExpiredSession;
            }
            else
            {
                session._lastRedisRefreshTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            }

            useraction_common_log uac = new useraction_common_log(session.accountSessionNode.accidx);
            uac.act_code = (int)UserActionLogCode.Matching_CheckIn;
            uac.act_code_name = UserActionLogCode.Matching_CheckIn.ToString();
            uacloglist.Add(uac);

            // 같은 맥락의 CheckInGameWorld - 모든 보유 자산 첫 응답 
            //  인벤토리가 클경우, 동기화요약정보만 주고, 클라이언트가 순차적으로 페이징 요청하는식
            //  하지만 이 서버는 매칭게이트 웨이 예제이니 언급하지 않음

            return rtobj;
        }
    }
}
