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
        GameRoom_Move_Push,
        GameRoom_Use_Skill_Push,
        GameRoom_Leave_Request,

        Client_Range_End = 100000000,

        Server_Range_Start = 200000000,

        CheckInMatchingWorldResponse,
        QueueMatchingResponse,
        MatchingFindNotification,

        GameRoom_Enter_Response,

        GameRoom_Player_Enter_Notification,
        GameRoom_BeReady_Notification,
        GameRoom_Ready_Response,
        GameRoom_Start_Notification,
        GameRoom_Leave_Response,

        /// <summary>
        /// 한 프레임에 발생한 notification 메시지/패킷 들을 묶어서 보내는 패킷
        ///     size,type,count,{실제패킷들}
        ///     실제패킷은 
        /// </summary>
        GameRoom_Bundle_Notification,

        Server_Range_End = 900000000,
    }
}
