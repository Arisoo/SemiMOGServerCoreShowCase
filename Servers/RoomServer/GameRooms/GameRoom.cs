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
        public readonly string Key;
        private readonly CancellationTokenSource _cts = new();
        /// <summary>
        /// RoomClientSession 들이 보내는 메시지를 보관하고 루프 첫 단계서 처리함
        /// </summary>
        protected readonly Channel<Compact64BMessage> InboundChannelOnStruct = Channel.CreateUnbounded<Compact64BMessage>(new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

        protected int _isClosed = 0;

        public bool PushCompactMessage(ref Compact64BMessage message)
        {
            if (0 != Volatile.Read(ref _isClosed))
            {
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
                    // 1. 인바운드 큐/채널 처리 (소비)
                    await ProcessInboundMessages();

                    // 2. 룸 월드 시뮬레이션 (이동, 스킬, 쿨다운 등)
                    await UpdateGameWorld();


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
    }
}
