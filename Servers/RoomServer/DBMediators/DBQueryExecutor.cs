using RoomServer.GameRooms;
using Server.Network.Grpc;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Channels;
using System.Threading.Tasks;
using static Mysqlx.Expect.Open.Types.Condition.Types;

namespace RoomServer.DBMediators
{
    public partial class DBQueryExecutor
    {
        private const int MaxConcurrentQueries = 16; // 2코어 환경 추천: 8 ~ 32개 내외
        private readonly SemaphoreSlim _concurrencySemaphore = new(MaxConcurrentQueries, MaxConcurrentQueries);

        protected readonly Channel<DBQueryRequest> InboundChannelOnStruct = Channel.CreateUnbounded<DBQueryRequest>(new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

        protected int _isClosed = 0;

        public bool PushCompactMessage(DBQueryRequest message)
        {
            if (0 != Volatile.Read(ref _isClosed))
            {
                // 예외를 던져서 처리되게하자
                throw new InvalidOperationException("DBQueryExecutor is closed.");
            }

            // issue 통과하고 푸슁하는 찰나 종료처리 될 수 있다.
            //  GameRoom 실제 종료 및 멤버 제거 처리는 delayed_remove_rooms 로 처리
            InboundChannelOnStruct.Writer.TryWrite(message);

            return true;
        }
        private readonly CancellationTokenSource _cts = new();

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
            try
            {
                // ReadAllAsync는 채널이 비어있으면 스스로 효율적으로 비동기 대기합니다.
                await foreach (var msg in InboundChannelOnStruct.Reader.ReadAllAsync(ct))
                {
                    // 1. 동시 실행 슬롯이 남을 때까지 비동기 대기 (N개 꽉 차면 여기서 자연스럽게 멈춤)
                    await _concurrencySemaphore.WaitAsync(ct);

                    // 2. Task.Run 대신 비동기 메서드를 파이어-앤-포겟으로 발화
                    // (DB I/O 완료 시 Semaphore 해제 보장)
                    _ = ExecuteDbQueryAsync(msg, ct);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                // 치명적 루프 에러 로깅
            }
            finally
            {
                Volatile.Write(ref _isClosed, 1);
                InboundChannelOnStruct.Writer.TryComplete();
            }
        }

        private async Task ExecuteDbQueryAsync(DBQueryRequest msg, CancellationToken ct)
        {
            try
            {
                await msg.ProcessAsync();
            }
            catch (Exception ex)
            {
                // DB 쿼리 실패 로깅 / 재시도 처리
            }
            finally
            {
                // 쿼리 성공/실패 여부와 상관없이 반드시 슬롯 반납
                _concurrencySemaphore.Release();
            }
        }
    }
}
