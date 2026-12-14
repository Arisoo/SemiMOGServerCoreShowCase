using Grpc.Core;
using Server.Network.Grpc;
using Server.Network.Grpc;
using System.Collections.Concurrent;
using System.Threading.Channels;

namespace MatchMaker;

public class MatchMakerServiceImpl : MatchService.MatchServiceBase
{
    // GatewayId -> Outgoing Channel
    private static readonly ConcurrentDictionary<string, ChannelWriter<MatchFindNotification>> GatewaySessions = new();

    // 1. Gateway 연결 세션 유지
    public override async Task SubscribeGatewaySession(
        IAsyncStreamReader<GatewayNotificationAck> requestStream,
        IServerStreamWriter<MatchFindNotification> responseStream,
        ServerCallContext context)
    {
        var gatewayId = context.RequestHeaders.GetValue("gateway-id") ?? Guid.NewGuid().ToString();
        var channel = Channel.CreateUnbounded<MatchFindNotification>(new UnboundedChannelOptions { SingleReader = true });

        GatewaySessions[gatewayId] = channel.Writer;

        var writerTask = Task.Run(async () =>
        {
            await foreach (var noti in channel.Reader.ReadAllAsync(context.CancellationToken))
            {
                await responseStream.WriteAsync(noti);
            }
        });

        try
        {
            // Read keep-alive/ACK
            await foreach (var _ in requestStream.ReadAllAsync(context.CancellationToken)) { }
        }
        catch (OperationCanceledException) { }
        finally
        {
            GatewaySessions.TryRemove(gatewayId, out _);
            channel.Writer.Complete();
            await writerTask;
        }
    }

    public override Task<QueueMatchResponse> QueueMatch(QueueMatchRequest request, ServerCallContext context)
    {
        // 큐 진입 로직 수행...
        return Task.FromResult(new QueueMatchResponse { IsQueued = true, Message = "Queued" });
    }

    // 2. 매칭 성공 시 이벤트 핸들러: Gateway들로 Push (No await / Just Pushing)
    public void NotifyMatchFound(string gatewayId, MatchFindNotification notification)
    {
        if (GatewaySessions.TryGetValue(gatewayId, out var writer))
        {
            // Fire-and-forget: TryWrite를 통해 대기 없이 채널 큐에 인큐만 하고 즉시 리턴
            writer.TryWrite(notification);
        }
    }
}