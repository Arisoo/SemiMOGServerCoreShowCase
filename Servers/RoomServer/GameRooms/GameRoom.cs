using Microsoft.Extensions.Logging;
using Mysqlx;
using MySqlX.XDevAPI;
using RoomServer.DBMediators;
using RoomServer.GameRooms.RealTimeCombats;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace RoomServer.GameRooms
{
    /// <summary>
    /// userclient가 보내는 메시지를 Event 객체 인스턴싱 하지 않고, struct를 그대로 큐잉하고, 처리는 메소드로 처리한다.
    ///     왜: GC등을 최소화하여 빠른 응답속도를 높이기 위함
    ///     
    /// task per GameRoom instance, 30hz update 실시간 게임 기준
    ///     super core/ram device면 모를까. 대체적으로 2~4코어 수준으로 스케일아웃할테니
    ///     실시간 멀티플레이룸을 기준으로 작성한 예제임
    ///     그래서 방간의 틱간섭(Jitter)을 최소화 하기 위해 task per GameRoom
    ///     2core 환경: 10 ~ 20 instance
    /// 일명 dedicated server , 즉 클라이언트에서 일어나는 120hz 수준의 시뮬레이션을 그대로 재현해야하는 경우엔 예: 발로란트
    ///     1코어당 약 1 룸(5대5), C# 감안
    /// </summary>
    public partial class GameRoom
    {
        public enum GameRoomState
        {
            WaitEnter,
            WaitReady,
            InPlay,
            WaitClosing
        }
        protected GameRoomState state = GameRoomState.WaitEnter;
        protected long state_start_tick = Environment.TickCount64;

        public void SetState(GameRoomState s)
        {
            this.state = s;
            state_start_tick = Environment.TickCount64;
        }

        public readonly string Key;
        private readonly CancellationTokenSource _cts = new();
        /// <summary>
        /// RoomClientSession 들이 보내는 메시지를 보관하고 루프 첫 단계서 처리함
        /// </summary>
        protected readonly Channel<Compact64BMessage> InboundChannelOnStruct = Channel.CreateUnbounded<Compact64BMessage>(new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });
        protected readonly Channel<LongTaskResult> InboundChannelOnClassic = Channel.CreateUnbounded<LongTaskResult>(new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

        protected int _isClosed = 0;

        protected DateTime _post_closing_dt = DateTime.UtcNow;

        public bool PushCompactMessage(ref Compact64BMessage message, bool bNoThrow = false)
        {
            if (0 != Volatile.Read(ref _isClosed))
            {
                if (bNoThrow) return false;
                // 예외를 던져서 처리되게하자
                throw new GameRoomClosedException();
            }

            // issue 통과하고 푸슁하는 찰나 종료처리 될 수 있다.
            //  GameRoom 실제 종료 및 멤버 제거 처리는 delayed_remove_rooms 로 처리
            InboundChannelOnStruct.Writer.TryWrite(message);

            return true;
        }

        public bool PushClassicMessage(LongTaskResult message, bool bNoThrow = false)
        {
            if (0 != Volatile.Read(ref _isClosed))
            {
                if (bNoThrow) return false;
                // 예외를 던져서 처리되게하자
                throw new GameRoomClosedException();
            }

            // issue 통과하고 푸슁하는 찰나 종료처리 될 수 있다.
            //  GameRoom 실제 종료 및 멤버 제거 처리는 delayed_remove_rooms 로 처리
            InboundChannelOnClassic.Writer.TryWrite(message);

            return true;
        }

        public async Task StopAsync()
        {
            if (Interlocked.Exchange(ref _isClosed, 1) != 0)
                return;

            InboundChannelOnStruct.Writer.TryComplete();
            InboundChannelOnClassic.Writer.TryComplete();

            _ = _cts.CancelAsync();
        }

        public GameRoom(string k, in RoomEffectPoolSpec poolSpec)
        {
            Key = k;
            EffectPools = new RoomEffectPoolManager(in poolSpec);
        }

        private int _isStarted = 0;
        public void Start()
        {
            // 이미 0이 아니면(1이면) 중복 시작 차단
            if (Interlocked.Exchange(ref _isStarted, 1) != 0)
                return;
            // Fire-and-forget: ThreadPool에서 비동기 루프 시작
            _ = RunLoopAsync(_cts.Token);
        }

        

        private void DelayedClose(int milliseconds = 3000)
        {
            // Fire-and-forget 비동기 실행 (스레드를 블로킹하지 않음)
            _ = CloseAfterDelayAsync(milliseconds);
        }

        private async Task CloseAfterDelayAsync(int milliseconds)
        {
            try
            {
                // 3초 동안 대기 (스레드 점유 없이 타이머로만 동작)
                await Task.Delay(milliseconds).ConfigureAwait(false);
            }
            catch
            {
                // Task 취소 등의 예외 방어
            }
            finally
            {
                // 2. 채널 내부에 쌓여 있는 모든 메시지를 동기적으로 즉시 꺼내어 버림
                while (InboundChannelOnStruct.Reader.TryRead(out var leftoverMessage))
                {
                    // 만약 메시지 객체가 IDisposable이라면 여기서 리소스 해제
                    // (leftoverMessage as IDisposable)?.Dispose();
                }

                //InboundChannelOnClassic
                while (InboundChannelOnClassic.Reader.TryRead(out var leftoverclassicMessage))
                {
                    // 만약 메시지 객체가 IDisposable이라면 여기서 리소스 해제
                    // (leftoverMessage as IDisposable)?.Dispose();
                }

                thePlayers.Clear();
            }
        }

        private const int MaxProcessPerTick = 100; // 2~4인 MOBA에선 100개도 이미 비정상적 수치
        

        private void HandleRoomCrash(Exception ex) { }

        private const long WaitEnterTimeoutMs = 15_000;   // EnterRoom이 모두 완료될때까지 대기시간
        /// <summary>
        /// ready 신호는 로딩완료이니, 충분히 시간을 여유롭게
        /// </summary>
        private const long ReadyTimeoutMs = 999_000;   // 준비 대기

        private const long ClosingTimeoutMs = 99_000;   // 게임결과 처리 대기시간

        private const long ZombieTimeoutMs = 10_000;  // 10초간 무응답이면 좀비 판정
        private const long HealthCheckIntervalMs = 1_000; // 1초마다 검사
        
        private long _lastHealthCheckTick = 0;

        /// <summary>
        /// 1초 요청 최대 횟수
        /// </summary>
        private const int maxAccRequestPerSeconds = 15;

        #region 실제게임 관련 멤버들
        public RoomEffectPoolManager EffectPools { get; }

        #endregion
    }
}
