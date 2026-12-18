using Microsoft.Extensions.Logging;
using ServerCommon.CacheMediator;
using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace Server.SocketEngine.ClientSessions
{
    

    //// tcpip 연결유지 + redis 토큰검증 UserClientSession 공통 클래스 준비 중
    ////public partial class TypedPacketSession : AsyncSocket
    //public abstract partial class TypedBinarySession : AsyncSocket
    //{
    //    public AccountSessionNode? accountSessionNode;

    //    protected bool bStringBody = true;

    //    public TypedBinarySession(Socket socket, BufferManager bufferManager, ILogger logger) : base(socket, bufferManager, logger)
    //    {

    //        _packetChannel = Channel.CreateUnbounded<(int type, string body)>(new UnboundedChannelOptions
    //        {
    //            SingleWriter = true,
    //            SingleReader = true
    //        });

    //        _ = ProcessQueueLoopAsync();
    //    }

    //    public long _lastRecvTime;
    //    public long _lastRedisRefreshTime;
    //    protected const long RedisRefreshGapMS = 10 * 1000;

    //    // 1. 패킷 누적용 내부 버퍼 (최대 수용 크기: 예 64KB)
    //    protected const int HeaderSize = 8; // int size(4) + int type(4)
    //    protected const int MaxPacketSize = 1024 * 64; // 1개의 최대 크기

    //    protected const int MaxNagledPacketCount = 10;
    //    /// <summary>
    //    /// 여러개가 뭉쳐 올수 있기에 몇배수 정도 해둔다.
    //    /// </summary>
    //    protected readonly byte[] _accumBuffer = new byte[MaxPacketSize * MaxNagledPacketCount];
    //    protected int _dataSize = 0; // 현재 버퍼에 누적된 유효 바이트 수

    //    // OnReceive에서 write 하고 ProcessQueueLoopAsync() 에서 루프로 read함        
    //    protected readonly Channel<(int type, string body)> _packetChannel;

    //    public override void OnNewSocket()
    //    {
    //        _sessionMap.TryAdd(SessionId, this);
    //    }

    //    protected override void OnReceive(byte[] buffer, int offset, int count)
    //    {
    //        // [오버플로우 방어]: 수신된 데이터가 누적 버퍼를 초과하면 해킹/비정상으로 간주하고 연결 종료
    //        if (_dataSize + count > _accumBuffer.Length)
    //        {
    //            Close();
    //            return;
    //        }

    //        _lastRecvTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    //        // [1] 방금 수신된 바이트들을 누적 버퍼 꼬리에 이어 붙임
    //        Buffer.BlockCopy(buffer, offset, _accumBuffer, _dataSize, count);
    //        _dataSize += count;

    //        int processedOffset = 0; // 지금까지 온전하게 파싱해 낸 바이트 오프셋

    //        // [2] 완성된 패킷을 계속 뽑아내는 루프 (넘쳐서 온 경우: 여러 개 처리)
    //        while (true)
    //        {
    //            int remainingBytes = _dataSize - processedOffset;

    //            // [Case 1: 헤더조차 부족해서 온 경우]
    //            // 적어도 8바이트(Size + Type)는 있어야 패킷 크기를 알 수 있음
    //            if (remainingBytes < HeaderSize)
    //                break;

    //            // 헤더에서 패킷 전체 Size 읽기 (Little Endian)
    //            int packetSize = BinaryPrimitives.ReadInt32LittleEndian(
    //                _accumBuffer.AsSpan(processedOffset, 4));

    //            // [보안 검증]: 패킷 크기가 8보다 작거나 MaxPacketSize보다 크면 패킷 변조
    //            if (packetSize < HeaderSize || packetSize > MaxPacketSize)
    //            {
    //                Close();
    //                return;
    //            }

    //            // [Case 2: 바디가 부족해서 온 경우]
    //            // 패킷의 전체 크기만큼 데이터가 아직 다 도착하지 않음 -> 다음 수신을 기다림
    //            if (remainingBytes < packetSize)
    //                break;

    //            // [Case 3: 완전한 1개의 패킷이 조립된 경우]
    //            int packetType = BinaryPrimitives.ReadInt32LittleEndian(
    //                _accumBuffer.AsSpan(processedOffset + 4, 4));

    //            int bodyLength = packetSize - HeaderSize;
    //            string body = string.Empty;

    //            if (bodyLength > 0)
    //            {
    //                // Body UTF-8 디코딩 (.NET 8/9 Span 최적화)
    //                body = Encoding.UTF8.GetString(
    //                    _accumBuffer.AsSpan(processedOffset + HeaderSize, bodyLength));
    //            }

    //            // 여기서 enqueue등을 하지 않고 곧바로 message processing 해도 됨
    //            // await 하지 않고 채널 큐에 즉시 밀어 넣음 (Non-blocking, 0ms 즉시 반환)
    //            // 실제 await DispatchAsync는 백그라운드 태스크에서 순서대로 하나씩 처리됨!
    //            _packetChannel.Writer.TryWrite((packetType, body));

    //            // 파싱한 만큼 읽기 위치 전진
    //            processedOffset += packetSize;
    //        }

    //        // [3] 자투리 데이터 정리 (Compaction)
    //        // 루프를 돌고 남은 바이트(부족해서 아직 완성되지 못한 조각)를 버퍼 맨 앞으로 당겨옴
    //        int unhandledBytes = _dataSize - processedOffset;
    //        if (unhandledBytes > 0)
    //        {
    //            if (processedOffset > 0)
    //            {
    //                Buffer.BlockCopy(_accumBuffer, processedOffset, _accumBuffer, 0, unhandledBytes);
    //            }
    //        }
    //        _dataSize = unhandledBytes; // 누적된 잔여 바이트 수 갱신
    //    }

    //    protected override void OnClose()
    //    {
    //        _sessionMap.TryRemove(SessionId, out _);
    //    }

    //    protected static readonly ConcurrentDictionary<long, TypedStringPacketSession> _sessionMap = new();


    //    // 외부(매치메이커 완료 패킷 등)에서 세션을 찾을 때
    //    public static TypedStringPacketSession? Find(long sessionId)
    //    {
    //        _sessionMap.TryGetValue(sessionId, out var session);
    //        return session;
    //    }

    //    protected async Task ProcessQueueLoopAsync()
    //    {
    //        try
    //        {
    //            var reader = _packetChannel.Reader;


    //            // 채널에 패킷이 들어올 때까지 비동기로 대기 (CPU 낭비 제로)
    //            while (await reader.WaitToReadAsync())
    //            {
    //                while (reader.TryRead(out var packet))
    //                {
    //                    // ★ 이전 패킷의 DB/네트워크 비동기 처리가 끝날 때까지 
    //                    // 다음 패킷으로 넘어가지 않으므로 패킷 순서가 100% 완벽히 보장됩니다!
    //                    await DispatchAsync(packet.type, packet.body);
    //                }
    //            }
    //        }
    //        catch (Exception ex)
    //        {
    //            // 비즈니스 로직 중 처리되지 않은 예외 처리 및 소켓 정리
    //            Console.WriteLine($"[Dispatch Error] {ex}");
    //            Close();
    //        }
    //    }


    //    /// <summary>
    //    /// 토큰 유효성 체크
    //    ///     
    //    /// </summary>
    //    /// <returns>null 이면 세션만료된것임</returns>
    //    protected async Task<AccountSessionNode?> validLogInTokenAsync()
    //    {
    //        AccountSessionNode? rtobj = accountSessionNode;
    //        // 주기적 토큰 갱신 체크 (Redis 부하 분산)
    //        if (RedisRefreshGapMS <= (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - _lastRedisRefreshTime))
    //        {
    //            rtobj = await TokenManager.ValidLogInTokenAsync(
    //                accountSessionNode.loginToken,
    //                accountSessionNode.contentsToken,
    //                accountSessionNode.accidx);

    //            // 토큰 만료 시: 에러 응답 주고 즉시 연결 끊기
    //            if (rtobj != null)
    //            {
    //                _lastRedisRefreshTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    //            }
    //        }

    //        return rtobj;
    //    }


    //}
}
