using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace Server.SocketEngine
{
    // tcpip 연결유지 + redis 토큰검증 UserClientSession 공통 클래스 준비 중
    //public partial class TypedPacketSession : AsyncSocket
    //{
    //    public TypedPacketSession(Socket socket, BufferManager bufferManager) : base(socket, bufferManager) { }

    //    private long _lastRedisRefreshTime;

    //    // 1. 패킷 누적용 내부 버퍼 (최대 수용 크기: 예 64KB)
    //    private const int HeaderSize = 8; // int size(4) + int type(4)
    //    private const int MaxPacketSize = 1024 * 64; // 비정상적인 거대 패킷 차단용 (64KB), 요청중 제일 큰 크기의 3배 정도로 충분히 할당

    //    private readonly byte[] _accumBuffer = new byte[MaxPacketSize];
    //    private int _dataSize = 0; // 현재 버퍼에 누적된 유효 바이트 수

    //    public override void OnNewSocket()
    //    {
    //        _sessionMap.TryAdd(SessionId, this);
    //    }

    //    protected override void OnReceive(byte[] buffer, int offset, int count)
    //    {
    //        // size, type, jsongstring-with-aes-base64 단위로 어셈블/디스어셈블해서 dispatch 함

    //        // state에 따라 부가적인 일
    //        //  CheckIn 시 처음으로 보낸 sessionkey+contentskey를 멤버로 가지고 있다가, OnReceive가 발생시 일정시간마다 Redis에서 validation and inc TTL 을 수행
    //        //      2개의 키는 크기 때문에, 연결유지형인걸 활용 진입요청(CheckIn)에서 세션이 들고 있는다.
    //        //sample code
    //        //long now = Environment.TickCount64;
    //        //// 마지막 갱신 후 60초가 지난 경우에만 Redis 갱신
    //        //if (now - _lastRedisRefreshTime > 60_000)
    //        //{
    //        //    _lastRedisRefreshTime = now;
    //        //    _redisClient.KeyExpireAsync($"session:{this.UserId}", TimeSpan.FromMinutes(30));
    //        //}

    //        // [오버플로우 방어]: 수신된 데이터가 누적 버퍼를 초과하면 해킹/비정상으로 간주하고 연결 종료
    //        if (_dataSize + count > MaxPacketSize)
    //        {
    //            Close();
    //            return;
    //        }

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

    //            // 실제 비즈니스 요청 파생 (Dispatch)
    //            Dispatch(packetType, body);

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

    //    private static readonly ConcurrentDictionary<long, GatewaySession> _sessionMap = new();


    //    // 외부(매치메이커 완료 패킷 등)에서 세션을 찾을 때
    //    public static GatewaySession? Find(long sessionId)
    //    {
    //        _sessionMap.TryGetValue(sessionId, out var session);
    //        return session;
    //    }

    //}
}
