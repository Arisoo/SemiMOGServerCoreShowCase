using System;
using System.Collections.Generic;
using System.Text;

namespace Common.DTO.GatewayServer
{
    public enum PacketType
    {
        Unknown = 0,
        CommonErrorResponse,

        Client_Range_Start = 100000,
        
        CheckInMatchingWorldRequest,
        QueueMatchingRequest,

        Client_Range_End = 100000000,

        Server_Range_Start = 200000000,

        CheckInMatchingWorldResponse,
        QueueMatchingResponse,
        MatchingFindNotification,

        Server_Range_End = 900000000,
    }
}
