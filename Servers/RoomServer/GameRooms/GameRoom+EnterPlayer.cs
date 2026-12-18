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
        protected void enterPlayer(ref Compact64BMessage climsg)
        {
            // todo check roomstate

            // todo player check
            //  이미 있으면, 연결복구 처리
            
            // todo dbloading 비동기처리 파생, 대기하지 않음
            //  완료통보를 이 gameroom에 큐잉해서 이어서 처리한다.
        }
    }
}
