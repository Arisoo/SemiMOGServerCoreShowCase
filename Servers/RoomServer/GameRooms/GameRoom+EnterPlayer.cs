using Common.DTO;
using Common.DTO.GameRoom;
using MemoryPack;
using RoomServer.DBMediators;
using RoomServer.UserClients;
using System.Buffers.Binary;

namespace RoomServer.GameRooms
{
    public partial class GameRoom
    {
        protected Dictionary<long, PlayerInGameRoom> thePlayers = new Dictionary<long, PlayerInGameRoom>();

        /// <summary>
        /// 에러 응답까지 안에서 처리함.
        /// 세부 상태를 조사하진 않고, 종료주인지만 체크
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="reqtype"></param>
        /// <param name="bSend"></param>
        /// <returns></returns>
        protected bool validRoom(RoomClientSession sender, int reqtype, bool bSend = true)
        {
            // 종료 플래그는 서로 다른 쓰레드가 호출하니
            if (0 != Volatile.Read(ref _isClosed))
            {
                if (bSend && null != sender) sender.SendCommonErrorResponse(reqtype, (int)ErrorCode.Room_Closed);
                return false;
            }
            return true;
        }

        // Compact64BMessage는 복제되면 안된다. 그런데 async 는 ref 를 못넘긴다.
        //  struct라 GC문제 없음 복제되더라도 64바이트 이내라 속도 문제 없음
        //  그런데 여기서 async 맥락은 없으니 ref 넘길 수 있음
        protected void OnEnterPlayer(ref Compact64BMessage climsg)
        {
            // check room alive
            if (!validRoom(climsg.Sender, (int)PacketType.GameRoom_Enter_Request))
                return;

            // todo player check
            //  이미 있으면, 연결복구 처리
            if (thePlayers.TryGetValue(climsg.Payload.GameRoom_Enter_Request.AccountIdx, out var player))
            {
                // player에 대한 접근은 GameRoom(this, task/thread per GameRoom instance)이 싱글쓰레딩으로 접근함
                player.clientSession = climsg.Sender;
                // issue RoomClientSession은 GameRoom_Enter 이후에 theGameRoom을 읽기 접근한다.
                //  그래서 여기서 잠금제어 없이 곧바로 셋팅한다.
                player.clientSession.theGameRoom = this;
                GameRoom_Enter_Response response = new GameRoom_Enter_Response(player.accidx);
                player.clientSession.SendMemoryPack<GameRoom_Enter_Response>((int)PacketType.GameRoom_Enter_Response, ref response);
                
                // todo 재연결한 경우 방상태 정보들을 동기화하기 위해 쭈욱 내려준다.
                //  이때 덩치큰 하나로 주는게 아니라, 개별적인것으로 준다.
                //  c/c++ struct 방식인 MemoryPack에선 배열/리스트의 경우 고정크기나 노드1개를 개별적으로 보내야 한다.
                //      예: Start_Object_Sync { totalcount } , Object_Sync { id, x, y, z, hp, mp, ... } ..... , End_Object_Sync
            }
            else
            {
                player = new PlayerInGameRoom {  accidx = climsg.Payload.GameRoom_Enter_Request.AccountIdx, clientSession = climsg.Sender, gameRoom = this };
                thePlayers.TryAdd(player.accidx, player);
                                
                // 쿼리 실행기에서 요청을 건넨다.
                //  예민한 updateloop 이기에 여기서 invoke하지 않고, 처리대리자에게 건네고, 처리대리자가 분리된 task에서 실제처리를 invoke 함
                Program.theDBQueryExecutor.Push(new LoadPlayerInfo { player = player });
            }

            player.accRequest++;
        }

        protected int maxplayercnt = 1;
        public void OnLoadPlayerInfoComplete(LoadPlayerInfoComplete climsg)
        {            

            if (!thePlayers.TryGetValue(climsg.player.accidx, out var player))
            {
                return;
            }
            if(PlayerInGameRoom.State.WaitDBSync != player.state)
            {
                return;
            }

            // check room alive
            if (!validRoom(player.clientSession, (int)PacketType.GameRoom_Enter_Request))
                return;

            if(GameRoomState.WaitEnter != state)
            {
                // todo error response
                return;
            }

            player.state = PlayerInGameRoom.State.WaitCliLoad;

            // issue RoomClientSession은 GameRoom_Enter 이후에 theGameRoom을 읽기 접근한다.
            //  그래서 여기서 잠금제어 없이 곧바로 셋팅한다.
            player.clientSession.theGameRoom = this;
            GameRoom_Enter_Response response = new GameRoom_Enter_Response(player.accidx);
            player.clientSession.SendMemoryPack<GameRoom_Enter_Response>((int)PacketType.GameRoom_Enter_Response, ref response);

            // 2명 모두 엔터가 완료되었으면 WaitReady 상태로 변경하고, ready를 날리라고 통보한다.
            if(maxplayercnt <= thePlayers.Count(row => row.Value.state == PlayerInGameRoom.State.WaitCliLoad))
            {
                //state = GameRoomState.WaitReady;
                SetState(GameRoomState.WaitReady);                
                GameRoom_BeReady_Notification noti = new GameRoom_BeReady_Notification(10 * 60 * 1000);                
                broadcast<GameRoom_BeReady_Notification>(PacketType.GameRoom_BeReady_Notification, ref noti);
            }
        }

        protected void broadcast<T>(PacketType type, ref T message)
        {
            // todo broadcast 지연을 없애기 위해서라면 DBQueryExecutor 처럼 대리자에게 건네야 한다.
            //  여기선 2인방이니, 대리자에게 건네지 않는다.
            byte[]? bodyBytes = RoomClientSession.MakeMessage<T>((int)type, ref message);
            if (null == bodyBytes) return;

            foreach (var receiver in thePlayers.Values)
            {
                receiver.clientSession.SendRawPacket(bodyBytes, bodyBytes.Length);
            }
        }




    }
}
