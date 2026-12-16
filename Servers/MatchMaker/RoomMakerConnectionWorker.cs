using Grpc.Health.V1;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Grpc.Core;

namespace MatchMaker
{
    /// <summary>
    /// roommaker 에게 헬스체크를 보내고, 연결이 끊기면 재연결한다.
    /// </summary>
    /// <param name="healthClient"></param>
    /// <param name="logger"></param>
    public class RoomMakerConnectionWorker(
    Health.HealthClient healthClient,
    ILogger<RoomMakerConnectionWorker> logger) : BackgroundService
    {
        public bool IsRoomMakerAvailable { get; private set; }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            //var healthClient = clientFactory.CreateClient<Health.HealthClient>("RoomMakerHealth");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var res = await healthClient.CheckAsync(
                        new HealthCheckRequest { Service = "" },
                        deadline: DateTime.UtcNow.AddSeconds(10),
                        cancellationToken: stoppingToken);

                    IsRoomMakerAvailable = res.Status == HealthCheckResponse.Types.ServingStatus.Serving;
                }
                catch (Exception)
                {
                    if (IsRoomMakerAvailable)
                    {
                        logger.LogCritical("[MatchMaker] RoomMaker와의 연결이 단절되었습니다!");
                    }
                    IsRoomMakerAvailable = false;
                }

                // 5초 간격 주기적 Polling
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }
}
