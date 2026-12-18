using System;
using System.Collections.Generic;
using System.Text;

namespace Common.DTO
{
    public enum PacketType
    {
        Unknown = 0,
        CommonErrorResponse,

        Client_Range_Start = 100000,
        
        CheckInMatchingWorldRequest,
        QueueMatchingRequest,


        GameRoom_Enter_Request,

        GameRoom_Ready_Request,
        GameRoom_Char_Move_Request,
        GameRoom_Char_Skill_Request,
        GameRoom_Leave_Request,

        Client_Range_End = 100000000,

        Server_Range_Start = 200000000,

        CheckInMatchingWorldResponse,
        QueueMatchingResponse,
        MatchingFindNotification,

        GameRoom_Enter_Response,

        GameRoom_Player_Enter_Notification,

        Server_Range_End = 900000000,
    }
}
