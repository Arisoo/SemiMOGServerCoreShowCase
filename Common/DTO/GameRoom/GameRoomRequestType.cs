using System;
using System.Collections.Generic;
using System.Text;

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
        GameRoom_Char_Move_Request,
        GameRoom_Char_Skill_Request,
        GameRoom_Leave_Request,


        // Slow Path (Big/Ref) 영역: 1000 ~
        Chat = 1000,
        ShopBuy = 1001,
    }
}
