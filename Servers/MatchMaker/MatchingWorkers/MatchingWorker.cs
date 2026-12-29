using Common.DTO;
using Grpc.Core;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Org.BouncyCastle.Asn1.Ocsp;
using Server.Network.Grpc;
using System.Collections.Concurrent;
using System.Threading.Channels;

namespace MatchMaker.MatchingWorkers
{
    public enum PlayerMatchState
    {
        Queued,         // 매칭 큐 대기 중
        PendingRoom     // 매칭 성사되어 룸 생성 중
    }

    /// <summary>
    /// queueing 된 매칭참가자들을 매칭 성사 시킨다.
    /// </summary>    
    /// <param name="roomMakerClient">매칭 성사시 roomMaker에게 RPC 요청 대리자</param>
    /// <param name="logger"></param>
    public partial class MatchingWorker(
        MatchMakerServiceImpl matchMakerService,
        RoomMakerService.RoomMakerServiceClient roomMakerClient,
        ILogger<MatchingWorker> logger) : BackgroundService
    {
        // 1. 전체 유저 상태 레지스트리 (Enqueue 시점 즉시 중복 방어용)
        private readonly ConcurrentDictionary<long, PlayerMatchState> _playerStates = new();

        // 2. 워커로 전달되는 인입 큐
        private readonly Channel<QueuedPlayer> _ingressQueue = Channel.CreateUnbounded<QueuedPlayer>(
            new UnboundedChannelOptions { SingleWriter = false, SingleReader = true });

        // 3. 워커 스레드 전용 로컬 매칭 풀 (단일 스레드 전용이므로 Lock 불필요)
        private readonly Dictionary<long, QueuedPlayer> _localQueuePlayers = new();
        private readonly SortedSet<QueuedPlayer> _sortedByMmr = new(Comparer<QueuedPlayer>.Create((a, b) =>
        {
            int cmp = a.Mmr.CompareTo(b.Mmr);
            return cmp != 0 ? cmp : a.PlayerId.CompareTo(b.PlayerId);
        }));

        /// <summary>
        /// todo 모드별로 최소플레이어를 다르게 두도록
        /// </summary>
        private const int MinPlayers = 2;
        private const int MaxBatchRooms = 10;
        private readonly TimeSpan _tickInterval = TimeSpan.FromMilliseconds(2); // 0.002초

        #region 1. Enqueue (호출 즉시 등록 완료 및 검증)

        public ErrorCode Enqueue(string matchTicketId, string gatewayId, long playerId, long sessionId, int gameMode, long mmr)
        {
            // [핵심] 원자적 등록: 이미 큐에 있거나 룸 생성 중이면 즉시 실패 반환
            if (!_playerStates.TryAdd(playerId, PlayerMatchState.Queued))
            {
                if (_playerStates.TryGetValue(playerId, out var state))
                {
                    return state == PlayerMatchState.PendingRoom
                        ? ErrorCode.Match_AlreadyQueued
                        : ErrorCode.Match_AlreadyQueued;
                }
                return ErrorCode.Match_AlreadyQueued;
            }

            var node = new QueuedPlayer
            {
                PlayerId = playerId,
                Mmr = mmr,
                GatewayId = gatewayId,
                MatchTicketId = matchTicketId,
                SessionId = sessionId

            };

            // 워커 인입 큐에 전달
            if (!_ingressQueue.Writer.TryWrite(node))
            {
                // 비정상 종료 상황 시 롤백
                _playerStates.TryRemove(playerId, out _);
                return ErrorCode.InternalError;
            }

            // 실제 등록이 확정된 상태로 즉시 리턴
            return ErrorCode.Success;
        }

        // 매칭 취소 요청 시 (옵션)
        public bool TryCancel(long playerId)
        {
            if (_playerStates.TryGetValue(playerId, out var state) && state == PlayerMatchState.Queued)
            {
                if (_playerStates.TryRemove(playerId, out _))
                {
                    // 로컬 컬렉션에서는 워커가 다음 틱에 감지하거나 방치되어도 매칭 시 상태 체크로 걸러짐
                    return true;
                }
            }
            return false;
        }

        #endregion

        #region 2. 매칭 루프 (순회 시 락 없음)

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(_tickInterval);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    // Step 1: 인입 큐에 들어온 신규 유저들을 로컬 풀로 이관
                    DrainIngressQueue();

                    // Step 2: 락 없이 로컬 풀 순회 및 매칭
                    ProcessMatchFound();
                }
                catch (Exception ex)
                {
                    // 로깅 처리...
                }

                await timer.WaitForNextTickAsync(stoppingToken);
            }
        }

        private void DrainIngressQueue()
        {
            while (_ingressQueue.Reader.TryRead(out var player))
            {
                // 인입되는 도중 취소된 유저가 아니라면 로컬 풀에 적재
                if (_playerStates.ContainsKey(player.PlayerId))
                {
                    _localQueuePlayers[player.PlayerId] = player;
                    _sortedByMmr.Add(player);
                }
            }
        }

        private void ProcessMatchFound()
        {
            int processCnt = 0;

            // 순회 중 발견된 '취소된 유저'들을 임시로 모아둘 리스트
            var invalidPlayers = new List<QueuedPlayer>();

            while (processCnt < MaxBatchRooms && _sortedByMmr.Count >= MinPlayers)
            {
                // 정밀 매칭: MMR이 가장 유사한 유저 MinPlayers명 선택
                var matchedPlayers = new List<QueuedPlayer>(MinPlayers);
                using var enumerator = _sortedByMmr.GetEnumerator();

                while (matchedPlayers.Count < MinPlayers && enumerator.MoveNext())
                {
                    var candidate = enumerator.Current;

                    // 유효성 체크: 도중에 취소한 유저인지 검증
                    if (!_playerStates.ContainsKey(candidate.PlayerId))
                    {
                        // [해결] 지금 바로 컬렉션에서 지우지 않고, 임시 리스트에 기록
                        invalidPlayers.Add(candidate);
                        continue;
                    }

                    matchedPlayers.Add(candidate);
                }

                // 1. 순회가 끝난 직후 취소된 유저들을 안전하게 제거 (메모리 & 순회 성능 정리)
                foreach (var invalid in invalidPlayers)
                {
                    _localQueuePlayers.Remove(invalid.PlayerId);
                    _sortedByMmr.Remove(invalid);
                }

                if (matchedPlayers.Count < MinPlayers)
                {
                    break; // 유효 인원 부족 시 다음 틱으로
                }

                // 로컬 풀에서 제거 & 상태를 PendingRoom으로 원자적 변경
                foreach (var player in matchedPlayers)
                {
                    _localQueuePlayers.Remove(player.PlayerId);
                    _sortedByMmr.Remove(player);
                    _playerStates[player.PlayerId] = PlayerMatchState.PendingRoom;
                }

                // RoomMaker 비동기 호출 위임 (워커 루프는 기다리지 않고 다음 배치 탐색)
                _ = ProcessRoomMakingAsync(matchedPlayers);

                processCnt++;
            }
        }

        #endregion

        #region 3. RoomMaker 완료 및 롤백 처리

        private async Task ProcessRoomMakingAsync(List<QueuedPlayer> matchedPlayers)
        {
            bool success = false;
            try
            {
                // RoomMaker gRPC 호출:
                var req = new CreateRoomRequest();
                CreateRoomResponse? response = null;
                foreach (var player in matchedPlayers) { req.PlayerIds.Add(player.PlayerId); }
                try
                {
                    // todo 300 -> 3 으로 돌려놔
                    var deadline = DateTime.UtcNow.AddSeconds(300);

                    response = await roomMakerClient.CreateRoomAsync(
                        req,
                        deadline: deadline);
                    success = response.Success;
                }
                catch (RpcException ex)
                {
                    
                }
                
                if (success)
                {
                    // 성공: 매칭 사이클 종료 -> 상태 레지스트리에서 완전 제거
                    foreach (var p in matchedPlayers)
                    {
                        _playerStates.TryRemove(p.PlayerId, out _);
                        // Gateway로 진입 정보 알림 Push
                        MatchFindNotification noti = new MatchFindNotification();
                        noti.MatchTicketId = p.MatchTicketId;
                        noti.PlayerId = p.PlayerId;
                        noti.Playersessionid = p.SessionId;
                        noti.RoomIp = response.RoomIp;
                        noti.RoomPort = response.RoomPort;
                        noti.RoomToken = response.RoomToken;
                        matchMakerService.NotifyMatchFound(p.GatewayId, noti);
                    }

                }
                else
                {
                    // issue 계속 실패해서 리큐하면, 무한루프급으로 이벤트가 발생할 수 있음, 방생성이 실패하는건 리소스 부족이나 네트워크장애
                    RollbackPlayers(matchedPlayers);
                }
            }
            catch (Exception)
            {
                // issue 계속 실패해서 리큐하면, 무한루프급으로 이벤트가 발생할 수 있음, 방생성이 실패하는건 리소스 부족이나 네트워크장애
                RollbackPlayers(matchedPlayers);
            }
        }

        private void RollbackPlayers(List<QueuedPlayer> players)
        {
            // 룸 생성 실패 시 다시 큐로 재인입
            foreach (var p in players)
            {
                if (_playerStates.TryGetValue(p.PlayerId, out var state) && state == PlayerMatchState.PendingRoom)
                {
                    _playerStates[p.PlayerId] = PlayerMatchState.Queued;
                    _ingressQueue.Writer.TryWrite(p); // 다시 인입 큐로 환원
                }
            }
        }

        #endregion
    }
}