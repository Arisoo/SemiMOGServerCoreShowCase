using Common.DTO;
using MemoryPack;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Server.SocketEngine.ClientSessions
{
    public abstract partial class TypedStringSession : AsyncSocket
    {

        // =========================================================================
        // 1. JSON 기반 응답 (ResponseBase)
        // =========================================================================
        public void SendResponse(ResponseBase response, int packettype)
        {
            // [0] 중간 string 생성 없이 UTF-8 바이트로 직렬화
            byte[] bodyBytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(response);

            // 범용 Send에 위임 (size, headerSize를 굳이 넘길 필요 없음)
            Send(packettype, bodyBytes);
        }

        // =========================================================================
        // 2. MemoryPack 기반 제네릭 전송 (선택 구현: MemoryPack의 고속 직렬화 활용)
        // =========================================================================
        public void SendMemoryPack<T>(int packettype, T message)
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
    }
}
