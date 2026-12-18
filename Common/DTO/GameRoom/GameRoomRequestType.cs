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
        Move = 1,
        Attack = 2,
        Skill = 3,

        // Slow Path (Big/Ref) 영역: 1000 ~
        Chat = 1000,
        ShopBuy = 1001,
    }
}
