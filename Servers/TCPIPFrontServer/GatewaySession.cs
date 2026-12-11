using Common.DTO;
using Microsoft.Extensions.Logging;
using Org.BouncyCastle.Asn1.X509;
using Server.SocketEngine;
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

namespace TCPIPFrontServer
{
    public partial class DispatchReturnTuple
    {
        public bool preValidToken { get; set; }
        public int resPacketType {  get; set; }
        public ResponseBase response { get; set; }
    }
    /// <summary>
    /// 이 객체가 클라이언트 연결 컨트롤러에 해당 된다.
    ///     재사용될 부분을 Server.SocketEngine.TypedPacketSession 으로 뺀다.
    /// </summary>
    public partial class GatewaySession : AsyncSocket
    {
        public AccountSessionNode? accountSessionNode;

        public GatewaySession(Socket socket, BufferManager bufferManager, ILogger logger) : base(socket, bufferManager, logger) 
        {
            // OnReceive(단일 Writer) -> ProcessQueueLoopAsync(단일 Reader)
            _packetChannel = Channel.CreateUnbounded<(int type, string body)>(new UnboundedChannelOptions
            {
                SingleWriter = true,
                SingleReader = true
            });

            // 세션 생성 즉시 비동기 디스패치 루프 가동 Fire-and-Forget(실행만 시켜두고 결과는 기다리지 않음)
            _ = ProcessQueueLoopAsync();
        }

        public long _lastRecvTime;
        public long _lastRedisRefreshTime;
        private const long RedisRefreshGapMS = 10 * 1000;

        // 1. 패킷 누적용 내부 버퍼 (최대 수용 크기: 예 64KB)
        private const int HeaderSize = 8; // int size(4) + int type(4)
        private const int MaxPacketSize = 1024 * 64; // 1개의 최대 크기

        private const int MaxNagledPacketCount = 10;
        /// <summary>
        /// 여러개가 뭉쳐 올수 있기에 몇배수 정도 해둔다.
        /// </summary>
        private readonly byte[] _accumBuffer = new byte[MaxPacketSize * MaxNagledPacketCount];
        private int _dataSize = 0; // 현재 버퍼에 누적된 유효 바이트 수

        // [핵심] 순서 보장을 위한 세션 전용 비동기 채널 (Unbounded, 1:1 통신 최적화)
        private readonly Channel<(int type, string body)> _packetChannel;

        public override void OnNewSocket()
        {
            _sessionMap.TryAdd(SessionId, this);
        }

        protected override void OnReceive(byte[] buffer, int offset, int count)
        {            
            // [오버플로우 방어]: 수신된 데이터가 누적 버퍼를 초과하면 해킹/비정상으로 간주하고 연결 종료
            if (_dataSize + count > _accumBuffer.Length)
            {
                Close();
                return;
            }

            _lastRecvTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            // [1] 방금 수신된 바이트들을 누적 버퍼 꼬리에 이어 붙임
            Buffer.BlockCopy(buffer, offset, _accumBuffer, _dataSize, count);
            _dataSize += count;

            int processedOffset = 0; // 지금까지 온전하게 파싱해 낸 바이트 오프셋

            // [2] 완성된 패킷을 계속 뽑아내는 루프 (넘쳐서 온 경우: 여러 개 처리)
            while (true)
            {
                int remainingBytes = _dataSize - processedOffset;

                // [Case 1: 헤더조차 부족해서 온 경우]
                // 적어도 8바이트(Size + Type)는 있어야 패킷 크기를 알 수 있음
                if (remainingBytes < HeaderSize)
                    break;

                // 헤더에서 패킷 전체 Size 읽기 (Little Endian)
                int packetSize = BinaryPrimitives.ReadInt32LittleEndian(
                    _accumBuffer.AsSpan(processedOffset, 4));

                // [보안 검증]: 패킷 크기가 8보다 작거나 MaxPacketSize보다 크면 패킷 변조
                if (packetSize < HeaderSize || packetSize > MaxPacketSize)
                {
                    Close();
                    return;
                }

                // [Case 2: 바디가 부족해서 온 경우]
                // 패킷의 전체 크기만큼 데이터가 아직 다 도착하지 않음 -> 다음 수신을 기다림
                if (remainingBytes < packetSize)
                    break;

                // [Case 3: 완전한 1개의 패킷이 조립된 경우]
                int packetType = BinaryPrimitives.ReadInt32LittleEndian(
                    _accumBuffer.AsSpan(processedOffset + 4, 4));

                int bodyLength = packetSize - HeaderSize;
                string body = string.Empty;

                if (bodyLength > 0)
                {
                    // Body UTF-8 디코딩 (.NET 8/9 Span 최적화)
                    body = Encoding.UTF8.GetString(
                        _accumBuffer.AsSpan(processedOffset + HeaderSize, bodyLength));
                }

                // await 하지 않고 채널 큐에 즉시 밀어 넣음 (Non-blocking, 0ms 즉시 반환)
                // 실제 await DispatchAsync는 백그라운드 태스크에서 순서대로 하나씩 처리됨!
                _packetChannel.Writer.TryWrite((packetType, body));

                // 파싱한 만큼 읽기 위치 전진
                processedOffset += packetSize;
            }

            // [3] 자투리 데이터 정리 (Compaction)
            // 루프를 돌고 남은 바이트(부족해서 아직 완성되지 못한 조각)를 버퍼 맨 앞으로 당겨옴
            int unhandledBytes = _dataSize - processedOffset;
            if (unhandledBytes > 0)
            {
                if (processedOffset > 0)
                {
                    Buffer.BlockCopy(_accumBuffer, processedOffset, _accumBuffer, 0, unhandledBytes);
                }
            }
            _dataSize = unhandledBytes; // 누적된 잔여 바이트 수 갱신
        }

        protected override void OnClose()
        {
            _sessionMap.TryRemove(SessionId, out _);
        }

        private static readonly ConcurrentDictionary<long, GatewaySession> _sessionMap = new();


        // 외부(매치메이커 완료 패킷 등)에서 세션을 찾을 때
        public static GatewaySession? Find(long sessionId)
        {
            _sessionMap.TryGetValue(sessionId, out var session);
            return session;
        }

    }
}
