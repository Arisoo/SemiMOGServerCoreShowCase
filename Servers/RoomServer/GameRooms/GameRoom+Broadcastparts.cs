using Common.DTO;
using MemoryPack;
using Server.SocketEngine.ClientSessions;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace RoomServer.GameRooms
{
    public partial class GameRoom
    {
        /*
         * 만약 length가 85,000 바이트(약 83KB) 이상이라면, 
         * 최종전송 단계에서 일반 힙(SOH)이 아닌 LOH(Large Object Heap)에 할당
         * LOH는 메모리 단편화를 유발하고 Gen 2 GC를 자주 발생시킴
         * _tickSendBuffer 가 지정된 크기를 넘어가면?
         */

        // 방마다 1개만 들고 재사용 (힙 할당 0)
        // MTU(1500)를 고려할 때 4KB~8KB면 2~4인 MOBA 1프레임 번들로 차고 넘침
        private readonly byte[] _tickSendBuffer = new byte[8192*10];
        /// <summary>
        /// 이게 곧 사이즈
        /// </summary>
        private int _tickBufferOffset = 0;

        private void BeginFrameBatch()
        {
            _tickBufferOffset = 0;            
        }

        /// <summary>
        /// 프레임 도중 발생하는 패킷을 버퍼 뒤에 바로 직렬화해서 붙임
        /// </summary>
        public void AppendSubPacket<T>(PacketType type, in T packet) where T : struct
        {
            // issue _tickSendBuffer 크기를 넘어가면??
            var span = _tickSendBuffer.AsSpan(_tickBufferOffset);

            ReadOnlySpan<byte> bodyBytes = MemoryPackSerializer.Serialize(packet);

            int size = TypedBinarySession.HeaderSize + bodyBytes.Length;
            int written = 0;

            BinaryPrimitives.WriteInt32LittleEndian(span, size);
            written += sizeof(int);

            BinaryPrimitives.WriteInt32LittleEndian(span.Slice(written), (int)type);
            written += sizeof(int);

            bodyBytes.CopyTo(span.Slice(written));
            written += bodyBytes.Length;

            _tickBufferOffset += written;
        }

        private void EndFrameBatchAndBroadcast()
        {
            if (_tickBufferOffset == 0) return;

            // 완성된 단 하나의 ReadOnlyMemory<byte> 조각을 세션들의 Send 큐로 브로드캐스트
            // 1. 0 초기화(Zero-init)를 생략하여 할당 속도 극대화 (.NET 5 이상)
            byte[] destination = GC.AllocateUninitializedArray<byte>(_tickBufferOffset);
            _tickSendBuffer.AsSpan(0, _tickBufferOffset).CopyTo(destination);

            foreach (var receiver in thePlayers.Values)
            {
                receiver.clientSession.SendRawPacket(destination, destination.Length);
            }
        }
    }
}
