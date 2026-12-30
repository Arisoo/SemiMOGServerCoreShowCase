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
            Console.WriteLine("OnEnterPlayer start");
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
                player.clientSession.OnEnterGameRoomResult(this, ErrorCode.Success);
                player.linkdead = 0;
                player.accRequest = 0;
                // todo 재연결한 경우 방상태 정보들을 동기화하기 위해 쭈욱 내려준다.
                //  이때 덩치큰 하나로 주는게 아니라, 개별적인것으로 준다.
                //  c/c++ struct 방식인 MemoryPack에선 배열/리스트의 경우 고정크기나 노드1개를 개별적으로 보내야 한다.
                //      예: Start_Object_Sync { totalcount } , Object_Sync { id, x, y, z, hp, mp, ... } ..... , End_Object_Sync
                //      단, 개별적으로 호출하지 말고 packed 해서 한방에, 어차피 전송계층에선 byte array 이니깐
                //          미리 만들어진 byte[] 버퍼에, byte[]로 만들어 누적시키고, 최종전송에 복제해서 던져준다.
            }
            else
            {
                player = new PlayerInGameRoom { accidx = climsg.Payload.GameRoom_Enter_Request.AccountIdx, clientSession = climsg.Sender, gameRoom = this };
                thePlayers.TryAdd(player.accidx, player);

                // 쿼리 실행기에서 요청을 건넨다.
                //  예민한 updateloop 이기에 여기서 invoke하지 않고, 처리대리자에게 건네고, 처리대리자가 분리된 task에서 실제처리를 invoke 함
                Program.theDBQueryExecutor.Push(new LoadPlayerInfo { player = player });

                Console.WriteLine("OnEnterPlayer post");
            }

            player.accRequest++;
        }
        /// <summary>
        /// todo 모드별로 최대플레이어 다르게 두도록
        /// </summary>
        protected int maxplayercnt = 2;
        public void OnLoadPlayerInfoComplete(PlayerInGameRoom player, ErrorCode ercode)
        {
            if (PlayerInGameRoom.State.WaitDBSync != player.state)
            {
                Console.WriteLine("OnLoadPlayerInfoComplete erstate");
                return;
            }

            if (ErrorCode.Success != ercode)
            {
                player.clientSession.OnEnterGameRoomResult(this, ercode);
                return;
            }

            // check room alive
            if (!validRoom(player.clientSession, (int)PacketType.GameRoom_Enter_Request))
                return;

            if (GameRoomState.WaitEnter != state)
            {
                // todo error response
                return;
            }

            // enterresponse 받기전에 client가 Leave 해버렸다면?
            //  GameRoom 레퍼런스가 없어서 처리 안되지만, 그래도 방어코드
            thePlayers.TryGetValue(player.accidx, out var cp);
            if (null == cp)
            {
                player.clientSession.OnEnterGameRoomResult(this, ErrorCode.ExpiredSession);
                return;
            }

            player.state = PlayerInGameRoom.State.WaitCliLoad;

            player.clientSession.OnEnterGameRoomResult(this, ErrorCode.Success);

            // 2명 모두 엔터가 완료되었으면 WaitReady 상태로 변경하고, ready를 날리라고 통보한다.
            if (maxplayercnt <= thePlayers.Count(row => row.Value.state == PlayerInGameRoom.State.WaitCliLoad))
            {
                //state = GameRoomState.WaitReady;
                SetState(GameRoomState.WaitReady);
                GameRoom_BeReady_Notification noti = new GameRoom_BeReady_Notification(10 * 60 * 1000);
                broadcast<GameRoom_BeReady_Notification>(PacketType.GameRoom_BeReady_Notification, ref noti);
            }

            Console.WriteLine("OnLoadPlayerInfoComplete complete");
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

        protected void OnLeavePlayer(ref Compact64BMessage climsg)
        {
            // issue leaveroom에 대해 구지 에러리스폰스 보낼 필요 있을까?
            Console.WriteLine("OnLeavePlayer start");
            // check room alive
            if (!validRoom(climsg.Sender, (int)PacketType.GameRoom_Leave_Request))
                return;

            thePlayers.Remove(climsg.Payload.GameRoom_Leave_Request.AccountIdx);
            GameRoom_Leave_Response res = new GameRoom_Leave_Response(climsg.Payload.GameRoom_Leave_Request.AccountIdx);
            climsg.Sender.SendMemoryPack<GameRoom_Leave_Response>((int)PacketType.GameRoom_Leave_Response, ref res);

            // todo 종료/파괴 조건을 달성하면 곧바로 분기 시키기
            if(MinRequiredPlayersForAliveRoom > thePlayers.Count)
            {
                throw new GameRoomClosedException();
            }
        }

    }
}
