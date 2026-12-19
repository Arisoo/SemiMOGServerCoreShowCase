using Common.DTO;
using RoomServer.UserClients;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RoomServer.GameRooms
{
    public partial class GameRoom
    {
        protected Dictionary<long, PlayerInGameRoom> thePlayers = new Dictionary<long, PlayerInGameRoom>();

        protected bool validRoom(RoomClientSession sender, int reqtype, bool bSend = true)
        {
            // 종료 플래그는 서로 다른 쓰레드가 호출하니
            if (0 != Volatile.Read(ref _isClosed))
            {
                if (bSend) sender.SendCommonErrorResponse(reqtype, (int)ErrorCode.Room_Closed);
                return false;
            }
            return true;
        }

        // Compact64BMessage는 복제되면 안된다. 그런데 async 는 ref 를 못넘긴다.
        //  struct라 GC문제 없음 복제되더라도 64바이트 이내라 속도 문제 없음
        //  그런데 여기서 async 맥락은 없으니 ref 넘길 수 있음
        protected void enterPlayer(ref Compact64BMessage climsg)
        {
            // check roomstate
            if (!validRoom(climsg.Sender, (int)PacketType.GameRoom_Enter_Request))
                return;

            // todo player check
            //  이미 있으면, 연결복구 처리
            if (thePlayers.TryGetValue(climsg.Payload.GameRoom_Enter_Request.AccountIdx, out var player))
            {

            }
            else
            {
                player = new PlayerInGameRoom {  accidx = climsg.Payload.GameRoom_Enter_Request.AccountIdx, clientSession = climsg.Sender, gameRoom = this };
                thePlayers.TryAdd(player.accidx, player);
                                
                // DBQ
            }
        }

    }
}
