using Common.DTO.GatewayServer;
using Server.SocketEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TCPIPFrontServer.UserClient.Requests;

namespace TCPIPFrontServer
{
    public partial class GatewaySession : AsyncSocket
    {
        private void Dispatch(int type, string body)
        {           
            
            PacketType packetType = (PacketType)type;
            // body decode는 여기서 한다.
            switch(packetType)
            {
                case PacketType.CheckInMatchingWorld: CheckInMatchingWorld.Process(this, body); break;
                default:
                    {
                        // 정의되지 않은 패킷은 잠재적 공격 또는 버전 불일치로 간주
                        //Logger.LogWarning($"[Security] Unknown packet type {type} from SessionId: {SessionId}");

                        // 친절하게 에러 패킷 하나 쏴주고 끊거나, 즉시 차단
                        Close();
                    }
                    break;
            }
            
            // 예외는 상위로 그대로 전파 시켜 Close를 유도한다.
        }
    }
}
