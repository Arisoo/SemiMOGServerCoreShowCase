using System;
using System.Collections.Generic;
using System.Text;

namespace Common.DTO.GatewayServer
{
    public enum PacketType
    {
        Unknown = 0,
        CommonErrorResponse,
        CheckInMatchingWorldRequest,
        CheckInMatchingWorldResponse,

        QueueMatchingRequest,
        QueueMatchingResponse,
    }
}
