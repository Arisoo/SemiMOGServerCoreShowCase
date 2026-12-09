using Common.DTO.GatewayServer;
using Org.BouncyCastle.Asn1.Ocsp;
using ServerCommon.CacheMediator;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TCPIPFrontServer.UserClient.Requests
{
    public static class CheckInMatchingWorld
    {        
        public static void Process(GatewaySession session, string body)
        {
            var request = Newtonsoft.Json.JsonConvert.DeserializeObject<CheckInMatchingWorldRequest>(body);
            // 1. redis 검증
            // 2. session에 AccountSessionNode 정보를 저장
        }
    }
}
