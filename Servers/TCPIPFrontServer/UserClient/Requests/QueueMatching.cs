using Common.DTO;
using Common.DTO.GatewayServer;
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
    public static class QueueMatching
    {
        public static async Task<DispatchReturnTuple> ProcessAsync(GatewayClientSession session, string body, List<useraction_common_log> uacloglist)
        {
            DispatchReturnTuple rtobj = new DispatchReturnTuple();
            rtobj.preValidToken = true;
            rtobj.response = new QueueMatchingResponse();
            rtobj.resPacketType = (int)Common.DTO.GatewayServer.PacketType.QueueMatchingResponse;

            if(null != session.curQueueMatch)
            {
                // 이미 큐잉중이면 에러리턴을 할지? 아니면 보정을 하게 할지?
                rtobj.response.errorcode = (int)ErrorCode.Match_AlreadyQueued;
                return rtobj;
            }

            var request = Newtonsoft.Json.JsonConvert.DeserializeObject<QueueMatchingRequest>(body);

            useraction_common_log uac = new useraction_common_log(session.accountSessionNode.accidx);
            uac.act_code = (int)UserActionLogCode.Matching_Queue;
            uac.act_code_name = UserActionLogCode.Matching_Queue.ToString();
            //uac.reasoninfo = 
            uacloglist.Add(uac);

            // matchmaker에게 전달한다.
            var (success, ercode, ticketid) = await Program.theMatchQueueService.RequestQueueMatchAsync(
                session.accountSessionNode.accidx, session.SessionId, request.gameMode);

            if (!success)
            {
                rtobj.response.errorcode = ercode;
            }
            else
            {
                session.curQueueMatch = new QueueMatchState();
                session.curQueueMatch.gamemode = request.gameMode;
                session.curQueueMatch.ticket = ticketid;
            }

            return rtobj;
        }
    }
    
}
