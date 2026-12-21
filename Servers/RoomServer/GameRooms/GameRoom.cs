using Mysqlx;
using MySqlX.XDevAPI;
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

        public async Task StopAsync()
        {
            if (Interlocked.Exchange(ref _isClosed, 1) != 0)
                return;

            InboundChannelOnStruct.Writer.TryComplete();
                        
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
            // RunLoopAsync처럼 첫 줄에서 바로 비동기 대기를 시작하는 함수에는 Task.Yield()가 전혀 필요 없으며, 오히려 불필요한 스레드 전환 비용만 추가됩니다.
            // 30Hz 기준 (약 33ms) - .NET 8 PeriodicTimer는 GC 할당 없음 및 누적 드리프트 방지 지원
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(33));

            try
            {
                while (!ct.IsCancellationRequested && await timer.WaitForNextTickAsync(ct))
                {
                    // todo 상태패턴 사용여부

                    // 1. 인바운드 큐/채널 처리 (소비)
                    await ProcessInboundMessages();

                    if (GameRoomState.WaitClosing != state)
                    {
                        // 2. 룸 월드 시뮬레이션 (이동, 스킬, 쿨다운 등)
                        await UpdateGameWorld();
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
                gamerooms.TryRemove(Key, out _);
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
            }
        }

        private const int MaxProcessPerTick = 100; // 2~4인 MOBA에선 100개도 이미 비정상적 수치
        private async Task ProcessInboundMessages() 
        {
            int processedCount = 0;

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
                    break;
                }
            }
        }
        private async Task UpdateGameWorld() { }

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

        private void EnsureActiveState()
        {
            long now = Environment.TickCount64;

            // 1초에 한 번만 실행되도록 쓰로틀링 (30Hz 틱 루프 부하 원천 차단)
            if (now - _lastHealthCheckTick < HealthCheckIntervalMs)
                return;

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

        private void CheckPlayersHealth(long now)
        {
            if (thePlayers.Count == 0)
                throw new GameRoomClosedException();

            int aliveCount = 0;

            foreach (var player in thePlayers.Values)
            {
                // Session에서 Volatile.Read로 최신 TickCount를 원자적으로 가져온다고 가정
                long lastRecv = player.clientSession.LastRecvTime;

                if (now - lastRecv <= ZombieTimeoutMs)
                {
                    aliveCount++;
                }
                else
                {
                    // 좀비 세션 감지 시 세션 강제 절단 트리거 (선택 사항)
                    // player.clientSession.Close();
                }
            }

            // 2인 MOBA 기준: 생존 인원이 2명 미만이면 방 종료 (또는 aliveCount == 0)
            const int MinRequiredPlayers = 2;
            if (aliveCount < MinRequiredPlayers)
            {
                throw new GameRoomClosedException();
            }
        }
    }
}
