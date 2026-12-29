using Microsoft.Extensions.Logging;
using Mysqlx;
using MySqlX.XDevAPI;
using RoomServer.DBMediators;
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

        public GameRoom(string k)
        {
            Key = k;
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

        private async Task RunLoopAsync(CancellationToken ct)
        {
            // 간격을 늘려 빈도수를 줄이면 더많음 룸인스턴스를 처리할 수 있음
            //  만일 턴제라면 더욱더...지연이 발생해도 큰 문제가 없기에
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(33));

            try
            {
                while (!ct.IsCancellationRequested && await timer.WaitForNextTickAsync(ct))
                {
                    // 이 안에서는 await를 쓰지 않고, 빠르게 처리하도록
                    // todo 상태패턴 사용여부

                    // 1. 인바운드 큐/채널 처리 (소비)
                    ProcessInboundMessages();

                    if (GameRoomState.WaitClosing != state)
                    {
                        // 2. 룸 월드 시뮬레이션 (이동, 스킬, 쿨다운 등)
                        UpdateGameWorld();
                    }

                    // 좀비나, 종료처리가 완료된 경우 GameRoomClosedException 예외를 던진다.
                    EnsureActiveState();
                }
            }
            catch(GameRoomClosedException)
            {

            }
            catch (OperationCanceledException) 
            {
                
            }
            catch (Exception ex)
            {
                // 방 단위 로깅 및 크래시 핸들링
                HandleRoomCrash(ex);
            }
            finally
            {
                // delay 방 종료 처리 리스트에 추가한다.
                //  예외로 빠져 나올수도 있으니 종료플래그 셋팅
                //  여튼 더이상 CancelAsync()는 불필요
                Interlocked.Exchange(ref _isClosed, 1);
                InboundChannelOnStruct.Writer.TryComplete();
                InboundChannelOnClassic.Writer.TryComplete();
                gamerooms.TryRemove(Key, out _);
                Program.CommonLogger.LogInformation($"room {Key} deleted - {gamerooms.Count}");
                DelayedClose();
            }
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
        private void ProcessInboundMessages() 
        {
            int processedCount = 0;

            while(InboundChannelOnClassic.Reader.TryRead(out var classicmessage))
            {
                ExecuteClassicMessage(classicmessage);
                processedCount++;

                if (processedCount >= MaxProcessPerTick)
                {
                    // [방어 로직] 스팸/버스트 감지 시
                    // 1. 남은 패킷을 다음 틱으로 이월하거나 드랍
                    // 2. 비정상 패킷을 보낸 세션에 경고/강퇴 플래그 설정
                    //HandleAbnormalTraffic();
                    return;
                }
            }

            // 비동기 대기가 아닌, 현재 시점에 버퍼에 있는 것만 non-blocking으로 즉시 비움
            while (InboundChannelOnStruct.Reader.TryRead(out var message))
            {
                ExecuteMessage(ref message);
                processedCount++;

                if (processedCount >= MaxProcessPerTick)
                {
                    // [방어 로직] 스팸/버스트 감지 시
                    // 1. 남은 패킷을 다음 틱으로 이월하거나 드랍
                    // 2. 비정상 패킷을 보낸 세션에 경고/강퇴 플래그 설정
                    //HandleAbnormalTraffic();
                    return;
                }
            }
        }
        private void UpdateGameWorld() { }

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

        private void EnsureActiveState()
        {
            long now = Environment.TickCount64;

            // 1초에 한 번만 실행되도록 쓰로틀링 (30Hz 틱 루프 부하 원천 차단)
            if (now - _lastHealthCheckTick < HealthCheckIntervalMs)
                return;

            // spam client cut!!
            foreach(var player in thePlayers)
            {
                if(maxAccRequestPerSeconds < player.Value.accRequest)
                {
                    player.Value.linkdead++;
                    player.Value.clientSession.Close();
                }
                else
                {
                    player.Value.accRequest = 0;
                }
            }

            _lastHealthCheckTick = now;
            long stateDuration = now - state_start_tick;

            // 1. 방 수명주기 상태(State)별 타임아웃 검사
            switch (state)
            {
                case GameRoomState.WaitEnter:
                    if (stateDuration > WaitEnterTimeoutMs)
                        throw new GameRoomClosedException();
                    return; // 입장 중에는 플레이어 헬스체크를 건너뜀

                case GameRoomState.WaitReady:
                    if (stateDuration > ReadyTimeoutMs)
                        throw new GameRoomClosedException();
                    break;

                case GameRoomState.WaitClosing:
                    if (stateDuration > ClosingTimeoutMs)
                        throw new GameRoomClosedException();
                    return; // 종료 대기 중에는 추가 헬스체크 불필요

            }

            // 2. 플레이어 네트워크 헬스체크 (InGame, WaitReady 등 플레이 단계)
            CheckPlayersHealth(now);
        }
        /// <summary>
        /// todo 모드별로 다르게 두도록, 실제 alive 유저수가 이 수치 미만일대 방을 폭발!!!
        /// </summary>
        private const int MinRequiredPlayersForAliveRoom = 2;
        private void CheckPlayersHealth(long now)
        {
            if (thePlayers.Count == 0)
                throw new GameRoomClosedException();

            int aliveCount = 0;

            foreach (var player in thePlayers.Values)
            {
                if(0 < player.linkdead)
                {
                    player.linkdead++;
                    continue;
                }
                // Session에서 Volatile.Read로 최신 TickCount를 원자적으로 가져온다고 가정
                long lastRecv = player.clientSession.LastRecvTime;

                if (now - lastRecv <= ZombieTimeoutMs)
                {
                    aliveCount++;
                }
                else
                {
                    player.linkdead++;
                    // 좀비 세션 감지 시 세션 강제 절단 트리거 (선택 사항)
                    // player.clientSession.Close();
                }
            }

            
            if (aliveCount < MinRequiredPlayersForAliveRoom)
            {
                throw new GameRoomClosedException();
            }
        }
    }
}
