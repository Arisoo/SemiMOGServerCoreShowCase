using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Server.SocketEngine
{
    // ==========================================
    // 2. BufferManager (풀 고갈 시 동적 폴백 지원)
    // ==========================================
    public class BufferManager
    {
        private readonly int _bufferSize;
        private readonly ConcurrentStack<byte[]> _pool;

        public BufferManager(int initialCount, int bufferSize)
        {
            _bufferSize = bufferSize;
            _pool = new ConcurrentStack<byte[]>();
            for (int i = 0; i < initialCount; i++)
            {
                _pool.Push(new byte[_bufferSize]);
            }
        }

        // 대여: 풀이 비었으면 ArrayPool.Shared를 통해 동적으로 임시 할당(서버 크래시 방지)
        public byte[] Rent(out bool isFromSharedPool)
        {
            if (_pool.TryPop(out byte[]? buffer))
            {
                isFromSharedPool = false;
                return buffer;
            }

            // [풀 고갈 시 대처법]
            // 고정 풀이 고갈되었을 때 ArrayPool에서 유동적으로 빌려와 OOM과 Allocation Spike를 방어
            isFromSharedPool = true;
            return ArrayPool<byte>.Shared.Rent(_bufferSize);
        }

        public void Return(byte[] buffer, bool isFromSharedPool)
        {
            if (isFromSharedPool)
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
            else
            {
                _pool.Push(buffer);
            }
        }
    }
}
