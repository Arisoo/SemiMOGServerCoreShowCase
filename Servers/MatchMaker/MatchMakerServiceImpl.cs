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
    private static readonly ConcurrentDictionary<string, ChannelWriter<MatchFindNotification>> GatewaySessions = new();

    // 1. Gateway 연결 세션 유지, Bidi Streaming[양방향 스트리밍(Bidirectional Streaming, Bidi Streaming] 파이프라인    
    public override async Task SubscribeGatewaySession(
        IAsyncStreamReader<GatewayNotificationAck> requestStream,
        IServerStreamWriter<MatchFindNotification> responseStream,
        ServerCallContext context)
    {
        // Gateway가 헤더로 넘긴 ID 추출 (헤더가 없으면 에러 처리)
        var gatewayId = context.RequestHeaders.GetValue("gateway-id");
        if (string.IsNullOrEmpty(gatewayId))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Metadata 'gateway-id'가 누락되었습니다."));
        }
        var channel = Channel.CreateUnbounded<MatchFindNotification>(new UnboundedChannelOptions { SingleReader = true });

        GatewaySessions[gatewayId] = channel.Writer;

        // 송신 루프 파생
        var writerTask = Task.Run(async () =>
        {
            await foreach (var noti in channel.Reader.ReadAllAsync(context.CancellationToken))
            {
                await responseStream.WriteAsync(noti);
            }
        });

        try
        {
            // 수신 루프, gateway -> MatchMaker로는 QueueMatch 처럼 RPC 호출이 된다.
            //  따라서 여기선 종료나 asyncrounous 헬스체크만 감지한다.
            await foreach (var _ in requestStream.ReadAllAsync(context.CancellationToken)) 
            {
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            GatewaySessions.TryRemove(gatewayId, out _);
            channel.Writer.Complete();
            await writerTask;
        }
    }

    #region RPC parts

    public override Task<QueueMatchResponse> QueueMatch(QueueMatchRequest request, ServerCallContext context)
    {
        // [방법 1] Proto Message 필드에서 취득
        var gatewayId = request.GatewayId;

        // [방법 2] Header Metadata에서 취득 (Proto 필드가 비어있을 경우 Fallback)
        if (string.IsNullOrEmpty(gatewayId))
        {
            gatewayId = context.RequestHeaders.GetValue("gateway-id");
        }

        // 1) Gateway 식별자 검증
        if (string.IsNullOrEmpty(gatewayId))
        {
            return Task.FromResult(new QueueMatchResponse
            {
                IsQueued = false,
                Message = "Gateway 식별 불가: gateway_id 누락"
            });
        }

        // todo 큐 진입 로직 수행...
        return Task.FromResult(new QueueMatchResponse { IsQueued = true, Message = "Queued" });
    }

    #endregion

    #region Fire-Forget 통보 파츠
    // 2. 매칭 성공 시 이벤트 핸들러: Gateway들로 Push (No await / Just Pushing)
    public void NotifyMatchFound(string gatewayId, MatchFindNotification notification)
    {
        if (GatewaySessions.TryGetValue(gatewayId, out var writer))
        {
            // Fire-and-forget: TryWrite를 통해 대기 없이 채널 큐에 인큐만 하고 즉시 리턴
            writer.TryWrite(notification);
        }
    }
    #endregion
}