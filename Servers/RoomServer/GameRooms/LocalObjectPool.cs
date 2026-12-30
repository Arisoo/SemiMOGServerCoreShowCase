using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace RoomServer.GameRooms
{
    // pooling 될 T 가 상속받아 구현해야하는 인터페이스
    public interface IPoolable
    {
        void Reset(); // 풀에 반납될 때 상태 초기화 (참조 해제 등)
    }

    public sealed class LocalObjectPool<T> where T : class, IPoolable, new()
    {
        // 단일 스레드 루프에서만 쓰므로 단순 Stack<T>가 세상에서 가장 빠름
        private readonly Stack<T> _pool;
        private readonly int _maxCapacity;

        public LocalObjectPool(int prewarmCount = 16, int maxCapacity = 64)
        {
            _pool = new Stack<T>(Math.Max(prewarmCount, maxCapacity));
            _maxCapacity = maxCapacity;

            // ★ 미리 인스턴스를 생성해서 풀을 가득 채워둠
            for (int i = 0; i < prewarmCount; i++)
            {
                _pool.Push(new T());
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T Rent()
        {
            return _pool.TryPop(out var item) ? item : new T();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Return(T item)
        {
            item.Reset(); // 이전 데이터 클리어 (메모리 누수 방지)

            if (_pool.Count < _maxCapacity)
            {
                _pool.Push(item);
            }
            // maxCapacity를 초과하는 비정상적 스파이크 객체는 그냥 GC에 버림 (메모리 팽창 방지)
        }
    }
}
