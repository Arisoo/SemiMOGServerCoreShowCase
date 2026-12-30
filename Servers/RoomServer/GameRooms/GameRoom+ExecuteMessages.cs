using Common.DTO;
using RoomServer.DBMediators;

namespace RoomServer.GameRooms
{
    public partial class GameRoom
    {
        protected void ExecuteMessage(ref Compact64BMessage climsg)
        {
            // 에러/예외처리 - 게임루프틑 계속 이어져야하는 경우
            //  OnXXX 처리함수 안에서 에러응답등의 처리를 할것, 정상응답도 마찬가지

            switch (climsg.PacketId)
            {
                case Common.DTO.GameRoom.GameRoomRequestType.GameRoom_Enter_Request: OnEnterPlayer(ref climsg); break;
                case Common.DTO.GameRoom.GameRoomRequestType.GameRoom_Ready_Request: OnPlayerReady(ref climsg); break;
                case Common.DTO.GameRoom.GameRoomRequestType.GameRoom_Leave_Request: OnLeavePlayer(ref climsg); break;
                case Common.DTO.GameRoom.GameRoomRequestType.GameRoom_Move_Push: OnPlayerMove(ref climsg); break;

            }
        }

        protected void ExecuteClassicMessage(LongTaskResult msg)
        {
            msg.Process();
        }

        protected void OnPlayerMove(ref Compact64BMessage climsg)
        {
            if (!validRoom(climsg.Sender, (int)PacketType.GameRoom_Move_Push))
                return;

            if (!thePlayers.TryGetValue(climsg.Sender.AccountID, out var player))
            {
                // issue EnterRoom 이후엔 theGameRoom 변수를 통해 처리된다.
                //  그런데 잘못된 GameRoom으로 메시지를 전달했다?
                //  원인1: player가 제거되었다. 제거판단과 제거처리는 게임마다 다르니, 일단 이 예제에선 제거하지 않는다. 게임룸이 한꺼번에 제거됨
                //      게임룸이 제거되는 경우엔 validRoom에서 에러응답이 감
                //  원인2: RoomClientSession.theGameRom 이 훼손되었다? 이것은 프로그래머의 실수
                //      유일한 원인은 EnterGameRoom 을 연달아 요청한 케이스(그것도 다른 방으로), 즉 완전히 프로그래머의 실수임
                climsg.Sender.SendCommonErrorResponse((int)PacketType.GameRoom_Move_Push, (int)ErrorCode.Room_Closed);
                return;
            }

            // todo cs 보간을 어떻게할지에 따라 결정
            //  발생빈도수를 높이면 그냥 update position 하는것이 나을수 있다.
            //      이 방식에선 이 메시지에 의해 이동프로세서 처리를 하지 않고, 곧바로 갱신하고 끝낸다.
            //      이런 경우엔 movetype(walk, run, stop, jump) 등이 필요
            
        }
    }
}
