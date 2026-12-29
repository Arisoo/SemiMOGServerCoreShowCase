namespace Common.DTO.GameRoom
{
    /// <summary>
    /// 64바이트 struct messaging을 위해 type을 int -> short 로 축소
    /// </summary>
    public enum GameRoomRequestType : ushort
    {
        // Fast Path (Struct) 영역: 1 ~ 999
        GameRoom_Enter_Request = 1,
        PlayerInfo_Load_Complete,

        GameRoom_Ready_Request,
        GameRoom_Move_Push,
        GameRoom_Use_Skill_Push,
        GameRoom_Leave_Request,

        SaveGameResultComplete,


        // Slow Path (Big/Ref) 영역: 1000 ~
        Chat = 1000,
        ShopBuy = 1001,
    }
}
