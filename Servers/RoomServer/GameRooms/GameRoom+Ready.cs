using Common.DTO;
using Common.DTO.GameRoom;
using RoomServer.DBMediators;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace RoomServer.GameRooms
{
    public partial class GameRoom
    {
        protected void OnPlayerReady(ref Compact64BMessage climsg)
        {
            Console.WriteLine("OnPlayerReady start");
            // todo 에러 응답을 분기하는 구간이 많을 경우, throw ErResponseNeed 예외등을 던져 캐치해서, 공통처리해도 됨            
            // check room alive
            // issue reqtype = GameRoom_Ready_Request 을 지역변수로 선언해, 코드실수르 줄여도 좋다.
            if (!validRoom(climsg.Sender, (int)PacketType.GameRoom_Ready_Request))
                return;

            // issue player.clientSession != climsg.Sender 에 대해선 검증하지 않는다.
            // player check
            if (!thePlayers.TryGetValue(climsg.Payload.GameRoom_Ready_Request.AccountIdx, out var player))
            {
                // issue EnterRoom 이후엔 theGameRoom 변수를 통해 처리된다.
                //  그런데 잘못된 GameRoom으로 메시지를 전달했다?
                //  원인1: player가 제거되었다. 제거판단과 제거처리는 게임마다 다르니, 일단 이 예제에선 제거하지 않는다. 게임룸이 한꺼번에 제거됨
                //      게임룸이 제거되는 경우엔 validRoom에서 에러응답이 감
                //  원인2: RoomClientSession.theGameRom 이 훼손되었다? 이것은 프로그래머의 실수
                //      유일한 원인은 EnterGameRoom 을 연달아 요청한 케이스(그것도 다른 방으로), 즉 완전히 프로그래머의 실수임
                climsg.Sender.SendCommonErrorResponse((int)PacketType.GameRoom_Ready_Request, (int)ErrorCode.Room_Closed);
                return;
            }

            if(GameRoomState.WaitReady != state)
            {
                // todo error response
                return;
            }

            // player dbsync가 완료되지 않으면 GameRoomState.WaitReady 가 되지 않으니
            //  player 상태는 체크하지 않고 통과 시킨다.
            //  일단 이 예제는 타플레이어의 ready 신호를 브로드캐스팅 하지 않는다.
            player.state = PlayerInGameRoom.State.Init;
            GameRoom_Ready_Response response = new GameRoom_Ready_Response(player.accidx);
            player.clientSession.SendMemoryPack<GameRoom_Ready_Response>((int)PacketType.GameRoom_Ready_Response, ref response);

            // 모두 완료되었으면 다음 상태로 분기시키고 브로드캐스팅
            if (maxplayercnt <= thePlayers.Count(row => row.Value.state == PlayerInGameRoom.State.Init))
            {
                Console.WriteLine("\tnoti start");
                SetState(GameRoomState.InPlay);
                
                GameRoom_Start_Notification noti = new GameRoom_Start_Notification(0);
                broadcast<GameRoom_Start_Notification>(PacketType.GameRoom_Start_Notification, ref noti);
            }

            player.accRequest++;
        }
    }
}
