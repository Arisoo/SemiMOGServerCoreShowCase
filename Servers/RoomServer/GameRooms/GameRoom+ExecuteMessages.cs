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
                //case Common.DTO.GameRoom.GameRoomRequestType.PlayerInfo_Load_Complete: OnLoadPlayerInfoComplete(ref climsg); break;
                case Common.DTO.GameRoom.GameRoomRequestType.GameRoom_Ready_Request: OnPlayerReady(ref climsg); break;  
                
            }
        }

        protected void ExecuteClassicMessage(LongTaskResult msg)
        {
            msg.Process();
        }
    }
}
