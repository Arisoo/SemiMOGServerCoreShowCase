using Amazon.S3.Model;
using RoomServer.UserClients;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RoomServer.GameRooms
{
    public partial class PlayerInGameRoom
    {
        public enum State
        {
            /// <summary>
            /// 비동기로 db 로딩중인 상태
            /// </summary>
            WaitDBSync,
            /// <summary>
            /// 클라이언트의 로딩완료를 기다리는 상태
            /// </summary>
            WaitCliLoad,
            /// <summary>
            /// 서버-클라 로딩 맥락이 완료되어 실제 게임 초기 상태
            /// </summary>
            Init,
            /// <summary>
            /// 명시적으로 GameRoom_Leave 를 수행해서, 더이상 이 플레이어의 요청은 처리 안됨
            ///     매번 처리하기 어려우니, 컨테이너에서 제거하는게 나음
            ///     Enter가 완료안된상태서 Leave날려서 다시 Enter수행하면?
            /// </summary>
            Leaved,
        }
        public State state = State.WaitDBSync;
        public long accidx;
        public RoomClientSession clientSession;
        public GameRoom gameRoom;

        /// <summary>
        /// 연결된 RoomClientSession이 요청메시지를 날린 누적횟수
        /// 1초마다 체크해서, 일정수 넘어선 경우 잘라 버리기 위함
        /// </summary>
        public int accRequest;

        public int linkdead;
    }
}
