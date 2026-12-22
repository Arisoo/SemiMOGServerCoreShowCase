using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Server.SocketEngine.ClientSessions
{
    public abstract partial class TypedStringSession : AsyncSocket
    {
        private static CancellationTokenSource? _checkerCTS;
        private static Task? _checkerTask;

        /// <summary>
        /// 헬스체크 수동 시작
        /// </summary>
        /// <param name="checkInterval">검사 주기 (예: 5초)</param>
        /// <param name="timeout">세션 연결 끊김 판정 시간 (예: 15초 ~ 30초)</param>
        public static void StartHealthCheck(TimeSpan checkInterval, TimeSpan timeout)
        {
            if (_checkerCTS != null)
                throw new InvalidOperationException("HealthChecker is already running.");

            _checkerCTS = new CancellationTokenSource();
            _checkerTask = RunHealthCheckLoopAsync(checkInterval, timeout, _checkerCTS.Token);
        }

        /// <summary>
        /// 헬스체크 수동 정지 (서버 셧다운 시)
        /// </summary>
        public static async Task StopHealthCheckAsync()
        {
            if (_checkerCTS == null) return;

            _checkerCTS.Cancel();
            if (_checkerTask != null)
            {
                try { await _checkerTask; }
                catch (OperationCanceledException) { }
            }
            _checkerCTS.Dispose();
            _checkerCTS = null;
        }

        private static async Task RunHealthCheckLoopAsync(TimeSpan checkInterval, TimeSpan timeout, CancellationToken ct)
        {
            using var timer = new PeriodicTimer(checkInterval);
            long timeoutMs = (long)timeout.TotalMilliseconds;

            try
            {
                while (!ct.IsCancellationRequested && await timer.WaitForNextTickAsync(ct))
                {
                    long now = Environment.TickCount64;

                    // ConcurrentDictionary의 열거(Enumerator)는 Lock-free 스냅샷이므로
                    // 순회 도중 세션이 추가/삭제되어도 안전(Thread-safe)합니다.
                    foreach (var kvp in _sessionMap)
                    {
                        var session = kvp.Value;

                        // 마지막 수신 시각과 현재 시각 차이 비교
                        if (now - session.LastRecvTime > timeoutMs)
                        {
                            session.Close();
                        }
                    }

                }
            }
            catch (OperationCanceledException) { /* 정상 정지 */ }
        }
    }
}
