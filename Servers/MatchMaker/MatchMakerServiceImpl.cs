using Amazon.S3.Model.Internal.MarshallTransformations;
using Common.DTO;
using Grpc.Core;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Server.Network.Grpc;
using System.Collections.Concurrent;
using System.Threading.Channels;

namespace MatchMaker;

/// <summary>
/// 의존성 컨테이너에 추가하고, 실제 큐처리기는 IBackgroundService 상속받고 Execute에서 MatchMakerServiceImpl 을 주입받기
/// </summary>
public partial class MatchMakerServiceImpl : MatchService.MatchServiceBase
{
    // GatewayId -> Outgoing Channel
    private static readonly ConcurrentDictionary<string, ChannelWriter<MatchMakerToGatewayMessage>> GatewaySessions = new();

    // 1. Gateway 연결 세션 유지, Bidi Streaming[양방향 스트리밍(Bidirectional Streaming, Bidi Streaming] 파이프라인    
    /// <summary>
    /// SubscribeGatewaySession RPC 대응 처리
    ///     양방향 스트리밍 처리가 시작된다
    /// </summary>
    /// <param name="requestStream">게이트웨이가 비동기 콜하는 건 없다. 그래서 더미성 message만 정의, 헬스체크와는 다르다</param>
    /// <param name="responseStream"></param>
    /// <param name="context"></param>
    /// <returns></returns>
    /// <exception cref="RpcException"></exception>
    #region 1. Bidi Streaming Session (Envelope 기반)
    public override async Task SubscribeGatewaySession(
        IAsyncStreamReader<GatewayToMatchMakerMessage> requestStream,
        IServerStreamWriter<MatchMakerToGatewayMessage> responseStream,
        ServerCallContext context)
    {
        string? currentGatewayId = null;
        var channel = Channel.CreateUnbounded<MatchMakerToGatewayMessage>(new UnboundedChannelOptions { SingleReader = true });

        // 송신 파이프라인 (MatchMaker -> Gateway)
        var writerTask = Task.Run(async () =>
        {
            await foreach (var msg in channel.Reader.ReadAllAsync(context.CancellationToken))
            {
                await responseStream.WriteAsync(msg);
            }
        });

        try
        {
            // 수신 루프 (Gateway -> MatchMaker)
            await foreach (var msg in requestStream.ReadAllAsync(context.CancellationToken))
            {
                // 첫 패킷 수신 시 세션 등록
                if (currentGatewayId == null && !string.IsNullOrEmpty(msg.GatewayId))
                {
                    currentGatewayId = msg.GatewayId;
                    GatewaySessions[currentGatewayId] = channel.Writer;
                }

                // Envelope Payload에 따른 분기 처리
                switch (msg.PayloadCase)
                {
                    case GatewayToMatchMakerMessage.PayloadOneofCase.Heartbeat:
                        // Heartbeat 수신: 세션 유지 확인 (필요 시 RTT 계산)
                        break;
                }
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            if (currentGatewayId != null)
            {
                GatewaySessions.TryRemove(currentGatewayId, out _);
            }
            channel.Writer.Complete();
            await writerTask;
        }
    }
    #endregion

    #region 2. QueueMatch RPC
    public override Task<QueueMatchResponse> QueueMatch(QueueMatchRequest request, ServerCallContext context)
    {
        try
        {
            // 1) GatewayId 유효성 및 세션 생존 여부 검증
            if (string.IsNullOrEmpty(request.GatewayId) || !GatewaySessions.ContainsKey(request.GatewayId))
            {
                return Task.FromResult(new QueueMatchResponse
                {
                    IsQueued = false,
                    Errorcode = (int)ErrorCode.InternalError
                });
            }

            // 2) 매칭 큐에 티켓 인큐
            var rt = Program.theMatchingWorker.Enqueue(request.MatchTicketId, request.GatewayId, request.PlayerId, request.Playersessionid, request.GameMode, 0);

            var res = new QueueMatchResponse();
            res.Errorcode = (int)rt;
            res.IsQueued = ErrorCode.Success == rt ? true : false;

            return Task.FromResult(res);
        }
        catch
        {
            var res = new QueueMatchResponse();
            res.Errorcode = (int)ErrorCode.InternalError;
            res.IsQueued = false;

            return Task.FromResult(res);
        }
    }
    #endregion

        #region 3. Fire-and-Forget Push
        /// <summary>
        /// 매칭성사 유저에게 알리기
        /// </summary>
        /// <param name="gatewayId"></param>
        /// <param name="notification"></param>
    public void NotifyMatchFound(string gatewayId, MatchFindNotification notification)
    {
        if (GatewaySessions.TryGetValue(gatewayId, out var writer))
        {
            // Envelope로 래핑하여 Non-blocking Push
            var envelope = new MatchMakerToGatewayMessage
            {
                MatchFound = notification
            };

            writer.TryWrite(envelope);
        }
    }


    #endregion
}