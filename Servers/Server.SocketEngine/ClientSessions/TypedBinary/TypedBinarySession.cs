using Amazon.Runtime;
using Common.DTO;
using MemoryPack;
using Microsoft.Extensions.Logging;
using Org.BouncyCastle.Crypto.Paddings;
using ServerCommon.CacheMediator;
using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace Server.SocketEngine.ClientSessions
{


    /// <summary>
    /// 메시지(int size, int type, byte[] body) 형태 + MemoryPack[c/c++ struct serialization similar]
    ///     내부에서 _sessionmap 을 통해 연결리스트를 관리함
    /// </summary>
    public abstract partial class TypedBinarySession : AsyncSocket
    {
       public long AccountID {  get { return accountSessionNode?.accidx ?? 0; } }

        public AccountSessionNode? accountSessionNode;

        // 세션당 영구 Task 없음! 큐와 플래그만 존재
        private readonly ConcurrentQueue<(int type, byte[]? body)> _packetQueue = new();

        // 0: 대기 중, 1: 현재 비동기 처리 루프가 돌고 있음
        private int _isProcessing = 0;

        public TypedBinarySession(Socket socket, BufferManager bufferManager, ILogger logger) : base(socket, bufferManager, logger)
        {            
        }

        protected void OnPacketParsed(int packetType, byte[]? body)
        {
            // 큐에 패킷 삽입
            _packetQueue.Enqueue((packetType, body));

            // [핵심] 현재 이 세션을 처리 중인 Task가 없다면(0), 내가 1로 바꾸고 펌프 가동!
            // 이미 누군가 처리 중(1)이라면, 큐에 넣었으니 그 녀석이 알아서 꺼내갈 것이므로 그냥 리턴.
            if (Interlocked.CompareExchange(ref _isProcessing, 1, 0) == 0)
            {
                // 이 시점에만 일회성으로 Task가 ThreadPool로 던져짐
                _ = ProcessQueueAsync();
            }
        }
        // =========================================================================
        // 2. 비동기 펌프 (큐가 빌 때까지만 살아서 돌다가 스스로 사라짐)
        // =========================================================================
        private async Task ProcessQueueAsync()
        {
            while (true)
            {
                // 큐에 있는 모든 패킷을 순서대로 하나씩 await 실행
                while (_packetQueue.TryDequeue(out var packet))
                {
                    try
                    {
                        // 순서 100% 보장, 마음껏 async/await 사용
                        await DispatchAsync(packet.type, packet.body);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[Dispatch Error] {ex}");
                    }
                }

                // 큐가 완전히 비었으므로 플래그를 0으로 내림 (처리 종료 선언)
                Interlocked.Exchange(ref _isProcessing, 0);

                // [Race Condition 방어] 
                // 플래그를 0으로 내리는 찰나에 OnPacketParsed에서 새 패킷을 큐에 넣고 지나갔을 가능성 체크!
                if (!_packetQueue.IsEmpty && Interlocked.CompareExchange(ref _isProcessing, 1, 0) == 0)
                {
                    // 새 패킷이 들어왔고, 다시 권한을 얻었으므로 루프 계속 수행
                    continue;
                }

                // 정말로 할 일이 없으면 Task 종료 (메모리 완전 해제)
                break;
            }
        }

        protected long _lastRecvTime = Environment.TickCount64;
        /// <summary>
        /// SAEA 수신 핸들러에서 패킷을 1바이트라도 정상 수신했을 때 호출
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void UpdateLastRecvTime()
        {
            // 락 없이 원자적으로 최신 틱 갱신
            Interlocked.Exchange(ref _lastRecvTime, Environment.TickCount64);
        }
        public long LastRecvTime => Volatile.Read(ref _lastRecvTime);
        public long _lastRedisRefreshTime;
        protected const long RedisRefreshGapMS = 15 * 1000;

        // 1. 패킷 누적용 내부 버퍼 (최대 수용 크기: 예 64KB)
        public const int HeaderSize = 8; // int size(4) + int type(4)
        public const int MaxPacketSize = 1024 * 64; // 1개의 최대 크기

        protected const int MaxNagledPacketCount = 10;
        /// <summary>
        /// 여러개가 뭉쳐 올수 있기에 몇배수 정도 해둔다.
        /// </summary>
        protected readonly byte[] _accumBuffer = new byte[MaxPacketSize * MaxNagledPacketCount];
        protected int _dataSize = 0; // 현재 버퍼에 누적된 유효 바이트 수

        protected abstract Task DispatchAsync(int type, byte[]? bodyBytes);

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

            //_lastRecvTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            UpdateLastRecvTime();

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

                if (bodyLength > 0)
                {
                    //_accumBuffer.AsSpan(processedOffset + HeaderSize, bodyLength);
                    // [2] 딱 필요한 크기(size)만큼 버퍼를 생성하고 데이터 기록
                    byte[] body = GC.AllocateUninitializedArray<byte>(bodyLength);
                    Buffer.BlockCopy(_accumBuffer, processedOffset + HeaderSize, body, 0, bodyLength);

                    OnPacketParsed(packetType, body);
                }
                else
                {
                    // body는 없고, type만 있는 경우
                    OnPacketParsed(packetType, null);
                }
                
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

        protected override void OnProcessAfterClose()
        {
            _sessionMap.TryRemove(SessionId, out _);
        }

        protected static readonly ConcurrentDictionary<long, TypedBinarySession> _sessionMap = new();


        // 외부(매치메이커 완료 패킷 등)에서 세션을 찾을 때
        public static TypedBinarySession? Find(long sessionId)
        {
            _sessionMap.TryGetValue(sessionId, out var session);
            return session;
        }

        /// <summary>
        /// 토큰 유효성 체크
        ///     
        /// </summary>
        /// <returns>null 이면 세션만료된것임</returns>
        protected async Task<AccountSessionNode?> validLogInTokenAsync()
        {
            AccountSessionNode? rtobj = accountSessionNode;
            // 주기적 토큰 갱신 체크 (Redis 부하 분산)
            if (RedisRefreshGapMS <= (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - _lastRedisRefreshTime))
            {
                rtobj = await TokenManager.ValidLogInTokenAsync(
                    accountSessionNode.loginToken,
                    accountSessionNode.contentsToken,
                    accountSessionNode.accidx);

                // 토큰 만료 시: 에러 응답 주고 즉시 연결 끊기
                if (rtobj != null)
                {
                    _lastRedisRefreshTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                }
            }

            return rtobj;
        }


        // =========================================================================
        // 2. MemoryPack 기반 제네릭 전송 (선택 구현: MemoryPack의 고속 직렬화 활용)
        // =========================================================================
        public void SendMemoryPack<T>(int packettype, ref T message)
        {
            // MemoryPack을 통해 byte[] 직렬화
            byte[] bodyBytes = MemoryPackSerializer.Serialize(message);

            Send(packettype, bodyBytes);
        }

        // =========================================================================
        // 3. 일반화된 패킷 전송 (Span 지원으로 MemoryPack, Protobuf 등 모두 수용)
        // =========================================================================
        /// <summary>
        /// 바디 데이터를 헤더(8B)와 결합하여 독립 패킷으로 복제 뒤 전송 큐에 넣습니다.
        /// </summary>
        public void Send(int packettype, ReadOnlySpan<byte> bodyBytes)
        {
            int size = HeaderSize + bodyBytes.Length;

            // [보안 및 규격 검증] 
            // SendResponse뿐만 아니라 외부에서 Send를 직접 부를 때도 모두 보호되도록 검증을 일원화!
            if (size > MaxPacketSize)
            {
                // TODO: CommonLogger 로깅
                Console.WriteLine($"[Protocol Error] Packet size {size} exceeds MaxPacketSize {MaxPacketSize}");
                return;
            }

            // [2] 딱 필요한 크기(size)만큼 버퍼를 생성하고 데이터 기록
            byte[] sendBuffer = GC.AllocateUninitializedArray<byte>(size);

            // 헤더 기록 (Size, PacketType)
            BinaryPrimitives.WriteInt32LittleEndian(sendBuffer.AsSpan(0, 4), size);
            BinaryPrimitives.WriteInt32LittleEndian(sendBuffer.AsSpan(4, 4), packettype);

            // 바디 복사 (Buffer.BlockCopy 대신 Span.CopyTo 사용: Span/배열 모두 지원)
            bodyBytes.CopyTo(sendBuffer.AsSpan(HeaderSize));

            // [3] PostSendAsync 호출
            PostSendAsync(sendBuffer, 0, size);
        }

        // =========================================================================
        // 4. [보너스 최적화] 브로드캐스트 전용 메서드 (N명 전송 시 메모리 1번만 할당)
        // =========================================================================
        /// <summary>
        /// 이미 헤더까지 조립이 끝난 완성본 패킷을 그대로 큐에 밀어 넣습니다. broadcast등에 사용
        /// </summary>
        public void SendRawPacket(byte[] completePacketBuffer, int size)
        {
            // 완성된 byte[]는 불변(Read-only) 데이터이므로 
            // 100명의 SendQueue가 동일한 참조를 공유해도 100% 안전합니다!
            PostSendAsync(completePacketBuffer, 0, size);
        }

        public static byte[]? MakeMessage<T>(int packettype, ref T message)
        {
            byte[] bodyBytes = MemoryPackSerializer.Serialize(message);
            int size = HeaderSize + bodyBytes.Length;

            // [보안 및 규격 검증] 
            // SendResponse뿐만 아니라 외부에서 Send를 직접 부를 때도 모두 보호되도록 검증을 일원화!
            if (size > MaxPacketSize)
            {
                // TODO: CommonLogger 로깅
                Console.WriteLine($"[Protocol Error] Packet size {size} exceeds MaxPacketSize {MaxPacketSize}");
                return null;
            }

            // [2] 딱 필요한 크기(size)만큼 버퍼를 생성하고 데이터 기록
            byte[] sendBuffer = GC.AllocateUninitializedArray<byte>(size);

            // 헤더 기록 (Size, PacketType)
            BinaryPrimitives.WriteInt32LittleEndian(sendBuffer.AsSpan(0, 4), size);
            BinaryPrimitives.WriteInt32LittleEndian(sendBuffer.AsSpan(4, 4), packettype);

            // 바디 복사 (Buffer.BlockCopy 대신 Span.CopyTo 사용: Span/배열 모두 지원)
            bodyBytes.CopyTo(sendBuffer.AsSpan(HeaderSize));
            return sendBuffer;
        }

        /// <summary>
        /// 일명 브로드캐스팅
        ///     1개의 공유된 메시지를 receivers들에게 전송
        ///     원본(message)을 훼손하지 않기에 내부에선 receivers 수만큼 복제할 필요가 없다.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="packettype"></param>
        /// <param name="message"></param>
        /// <param name="receivers"></param>
        public static void SendSharedMessage<T>(int packettype, ref T message, List<TypedBinarySession> receivers)
        {
            byte[]? bodyBytes = MakeMessage<T>(packettype, ref message);
            if (null == bodyBytes) return;

            foreach (var receiver in receivers)
            {
                receiver.SendRawPacket(bodyBytes, bodyBytes.Length);
            }
        }
    }
}
