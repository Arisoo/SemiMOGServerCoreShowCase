using Grpc.Core;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Server.Network.Grpc;
using System.Collections.Concurrent;
using System.Threading.Channels;

namespace RoomMaker;



public partial class RoomMakerServiceImpl : RoomMakerService.RoomMakerServiceBase
{
    private static readonly ConcurrentDictionary<string, RoomServerSession> Rooms = new();
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ILogger<RoomMakerServiceImpl> _logger;

    public RoomMakerServiceImpl(IHostApplicationLifetime lifetime, ILogger<RoomMakerServiceImpl> logger)
    {
        _lifetime = lifetime;
        _logger = logger;

        // [종료처리기 2] RoomMaker 서버 자체 셧다운(SIGTERM/Ctrl+C) 감지 등록
        _lifetime.ApplicationStopping.Register(OnServerShuttingDown);
    }



    // [종료처리기 2 실체] RoomMaker 전체 셧다운 시 호출
    private void OnServerShuttingDown()
    {
        _logger.LogWarning("[RoomMaker] 서버 종료 절차 시작. 모든 연결된 Room 세션을 해제합니다.");

        foreach (var room in Rooms.Values)
        {
            room.CleanupPendingRequests("RoomMaker 서버 셧다운");
            room.OutgoingWriter.TryComplete(); // Room 클라이언트들에게 스트림 종료(EOF) 전파
        }

        Rooms.Clear();
    }
}