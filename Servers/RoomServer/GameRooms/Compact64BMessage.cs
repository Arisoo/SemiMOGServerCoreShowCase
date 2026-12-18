using Common.DTO;
using Common.DTO.GameRoom;
using RoomServer.UserClients;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace RoomServer.GameRooms
{
    /*
     * SAEA 계층에서 MemoryPack으로 넘겨받은 body를 별도의 복제 없이 GameRoom에 그대로 넘겨주기 위한 구조
     * Tagged Union (공용체) 구조체 — ⚡ 극한의 Zero-GC
     * 
        1. PacketPayloadUnion에 등록될 구조체의 제약
            MovePacket, AttackPacket 등 유니온 필드로 들어갈 모든 struct는 **내부에 참조형 멤버가 전혀 없는 순수 값 타입(unmanaged 구조체)**이어야 합니다.
            만약 패킷 내부에 닉네임(string)이나 가변 길이 아이템 목록(List<T>)이 있다면
                해당 패킷은 유니온에 넣지 않고 RefPayload를 통해 넘겨야 합니다.

        2. ClientMessage 구조체 전체 크기 (캐시 라인 고려)
            x86/x64 CPU의 L1 캐시 라인 크기는 64 Bytes입니다.
            ClientMessage의 크기 계산:
                PacketId (enum 2~4B) + 패딩
                Sender (참조 포인터 8B)
                RefPayload (참조 포인터 8B)
                Payload (Union 내부에서 가장 큰 패킷의 크기)
            가장 큰 패킷 크기를 40~44바이트 이내로 억제할 수 있다면
                ClientMessage 전체 크기가 정확히 64바이트(1 캐시라인) 안에 들어옵니다.
                이렇게 되면 SAEA 스레드에서 채널로 복사(Write)할 때 CPU 캐시 미스 없이 단 한 번의 메모리 트랜잭션으로 복사됩니다.
            캐시라인 64B 규칙: 메타데이터가 24B를 먹으므로, PacketPayloadUnion을 40B 이내로 설계하면 ClientMessage 전체가 64B가 됩니다. 
                (만약 80B가 되어도 2 캐시라인 수준이라 문제없음)
     */

    // c++의 union 같은 개념
    [StructLayout(LayoutKind.Explicit)]
    public struct PacketPayloadUnion
    {
        // 이름은 패킷이름과 동일하게!
        [FieldOffset(0)] public EnterPlayerRequest GameRoom_Enter_Request;
        [FieldOffset(0)] public GameRoom_Ready_Request GameRoom_Ready_Request;
        [FieldOffset(0)] public GameRoom_Char_Move_Request GameRoom_Char_Move_Request;
        [FieldOffset(0)] public GameRoom_Char_Skill_Request GameRoom_Char_Skill_Request;
        [FieldOffset(0)] public GameRoom_Leave_Request GameRoom_Leave_Request;
    }

    /// <summary>
    /// 64 바이트 이내의 SAEA에서 생성된 바디를 토스할때
    /// 서버내에서 완료처리등이 필요할때(예: CompletedPlayerInfoLoading)
    /// </summary>
    public struct Compact64BMessage
    {
        public GameRoomRequestType PacketId;
        public RoomClientSession Sender;
        /// <summary>
        /// PacketI에 맞는 Payload.??? 을 쓰도록
        ///     그대로 ref를 넘기기 위해 이 구조를 사용했음
        /// </summary>
        public PacketPayloadUnion Payload;

        public Compact64BMessage(GameRoomRequestType id, RoomClientSession rc)
        {
            PacketId = id;
            Sender = rc;
        }
    }

    /* ClientMessage and GameRoom._inboundChannel
 1. new struct의 성능 (어느 정도인가?)
    결론부터 말씀드리면, **비용이 거의 0에 수렴(Sub-nanosecond, 1ns 미만)**하며 GC 할당은 0 Byte입니다.
    ① 힙(Heap) 할당이 아닌 스택(Stack) 또는 CPU 레지스터 연산
    class의 new:
    힙 메모리 공간 확보 → 가비지 컬렉터(GC)에 객체 등록 → 동기화 블록 인덱스/타입 핸들 기록 → 필드 0 초기화
    수 나노초(ns) 이상 소요 + 나중에 GC 가비지 수집 비용 발생
    struct의 new:
    이미 확보되어 있는 현재 함수의 스택 포인터(ESP/RSP) 영역에 데이터를 쓰거나, 심지어 .NET 8 RyuJIT에 의해 **CPU 레지스터에 바로 매핑(Enregistration)**됩니다.
    즉, 별도의 메모리 할당 루틴 자체가 실행되지 않고, 단순 어셈블리 명령어(mov, xor) 몇 개로 변환됩니다.

    ② .NET 8 JIT의 최적화 (초기화 생략)
    과거에는 new Struct() 호출 시 전체 메모리를 0으로 미는 initblk 명령어가 강제되었지만, 최신 .NET 8은 SRA(Scalar Replacement of Aggregates) 최적화를 통해 코드에서 바로 값을 덮어쓰는 필드는 초기화 과정 자체를 아예 생략(Dead Store Elimination)합니다.    

2. 채널로 넘어갈 때의 동작과 실질적인 비용
    new 자체는 공짜에 가깝지만, **"채널에 넣는 과정(Channel.Writer.TryWrite(msg))"**에서 발생하는 동작을 이해하셔야 합니다.
    채널 내부 버퍼 복사 (Value Copy)
    Channel<T>의 내부는 기본적으로 원형 큐(Array) 형태의 연속된 메모리 공간을 가지고 있습니다.
    SAEA 스레드의 스택에 있던 ClientMessage(약 64바이트)는 TryWrite 호출 시 **채널의 내부 버퍼 배열로 비트 단위 복사(Memcpy)**됩니다.
    64바이트는 AVX/SSE SIMD 레지스터(128256bit)를 사용하는 현대 x64 CPU에서 **단 24번의 CPU 사이클(1~2ns 내외)**이면 완벽히 복사됩니다.
    GC 0 유지
    채널 내부의 슬롯 배열은 이미 힙에 넉넉하게 잡혀있고, 슬롯 안의 데이터만 덮어쓰기(Overwrite)되므로 채널에 넣고 뺄 때도 GC 수집 대상이 전혀 발생하지 않습니다.
3. 제약 사항 및 주의점 (반드시 알아야 할 점)
    ① 크기 팽창에 따른 복사 오버헤드 (가장 치명적인 제약)
    new struct 자체는 크기가 1KB여도 스택에 잡히므로 빠르지만, 이를 함수 인자로 넘기거나 채널로 푸시할 때 발생하는 '값 복사(Copy)' 비용은 크기에 정비례합니다.
    ClientMessage가 **64바이트 이내(1 캐시라인)**일 때는 복사 비용이 사실상 무시되지만, 만약 128~512바이트 이상으로 커지면 매번 L1 캐시 미스를 유발하고 메모리 버스 대역폭을 갉아먹게 됩니다.
    앞선 안건에서 대형 구조체(Utf8String512 등)를 포함한 실 구조체를 유니온에서 제외하고 RefPayload로 빼낸 이유가 바로 이 제약 때문입니다.

    ② 박싱(Boxing) 함정
    만약 실수로 msg를 object, ValueType, 또는 인터페이스로 캐스팅하거나, 인터페이스 제약이 없는 제네릭 메서드로 넘기는 순간 즉시 힙 할당(박싱)이 일어나며 GC가 발생합니다.
    Channel<ClientMessage>처럼 채널의 제네릭 타입을 구체적인 struct 타입으로 엄격하게 고정해 두면 박싱 문제는 100% 예방됩니다.

    ③ 참조 필드의 GC 추적 비용 (Write Barrier)
    ClientMessage 내부를 보면:

        public RoomClientSession Sender; // 힙 객체 참조 (8바이트)
        public object? RefPayload;        // 힙 객체 참조 (8바이트)
    구조체 자체는 스택/값 타입이지만, 내부에 힙 객체를 가리키는 참조 포인터가 포함되어 있습니다.
    이 구조체가 Channel 내부의 힙 배열로 복사될 때, .NET GC는 세대별 가비지 수집을 추적하기 위해 아주 미세한 GC Write Barrier 코드를 실행합니다.
    비용이 매우 작아 무시할 수준이지만, 순수 unmanaged struct(포인터 없는 구조체)보다는 극미한 추가 연산이 들어간다는 점만 인지하시면 됩니다.
요약 및 결론
성능: 200개 방에서 초당 수만 개씩 new ClientMessage를 호출해도 CPU 점유율이나 GC에 전혀 영향을 주지 않습니다. (최고 수준의 제로 할당 성능)
핵심 관리 포인트: ClientMessage의 전체 크기가 **64바이트(CPU 캐시라인 1개)**를 초과하지 않도록 유지하는 것만 지켜주시면, 현재 설계하신 방안 B는 .NET 8 환경에서 낼 수 있는 가장 빠르고 안전한 구조입니다.     
     
     */
}
