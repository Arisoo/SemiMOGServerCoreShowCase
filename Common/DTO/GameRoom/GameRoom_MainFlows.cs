using MemoryPack;
using System;
using System.Collections.Generic;
using System.Text;

namespace Common.DTO.GameRoom
{
    /// <summary>
    /// error응답은 이 구조로 보낸다.
    ///     response 마다 ercode를 담으면 4바이트 손해가 있으니
    ///     그래서 클라이언트는 CommonErrorResponse와 최근에 보낸 reqtype을 저장해둬야한다.
    ///     당연히 request-response 짝이 필요한 요청은 response가 올때까지 다음 request를 날려선 안된다.
    ///     Push라고 끝나는 클라이언트가 보내는 메시지는 응답을 기다려야하는 구조가 아닌 경우엔 매번 날리면된다.
    ///     error 응답은 request가 아닌 상황에서 일방적으로 올 수 있다.
    ///         예: 치트판단으로 인한 연결 종료, 중복로그인등으로 인한 세션만료
    /// </summary>
    [MemoryPackable]
    public readonly partial struct CommonErrorResponse
    {
        public readonly int reqtype;
        public readonly int ercode;

        public CommonErrorResponse(int reqtype, int ercode)
        {
            this.reqtype = reqtype;
            this.ercode = ercode;
        }
    }
    /*
     * 송신(unity) 예제
     *  
        var req = new GameRoom_Enter_Request();
        req.LoginToken.Set("unity_user_session_token_xyz789");
        req.ContentsTicket = 987654321L;
        req.RoomToken.Set("ROOM_BATTLE_01");

        // 직렬화 (MemoryPack이 통째로 바이너리 카피 처리)
        byte[] sendBytes = MemoryPackSerializer.Serialize(req);
        _networkSession.Send(sendBytes);

     *
     * 수신 예제
        // 역직렬화 (Zero Allocation)
        var req = MemoryPackSerializer.Deserialize<GameRoom_Enter_Request>(payloadSpan);

        // 1. 값 꺼내기 (string 할당 없이 바이트 비교)
        if (req.RoomToken.AsSpan().SequenceEqual("ROOM_BATTLE_01"u8)) // u8 접미사가 utf8을 뜻함, req.RoomToken.ToString() 해도 됨
        {
            // 정상 방 확인
        }

        // 2. 인증/DB 처리를 위해 string이 필요한 경우
        string loginToken = req.LoginToken.ToString();
        long ticket = req.ContentsTicket;

        값 넘길때 주의
            public void ProcessEnter(in GameRoom_Enter_Request request) // 꼭 in 을 명시해서 값 복사 일어나지 않게, in => const T& (참조를 넘기고, 읽기전용)

            in 키워드를 쓸 때 정말 주의해야 할 하드웨어/컴파일러 수준의 함정이 있습니다.
            만약 넘겨받은 구조체가 readonly struct가 아닌 일반 struct인데, in 파라미터의 **메서드나 프로퍼티(Getter)**를 호출하면 컴파일러는 원본이 훼손될까 봐 스택에 몰래 복사본(Defensive Copy)을 만들어 호출합니다. 
            즉, 복사를 막으려고 in을 썼는데 오히려 복사가 일어나는 역효과가 납니다.
            해결책: 구조체 자체를 readonly struct로 선언

    성능분석
        ① 생성(Allocation) 성능: 비용 0 (수 나노초 미만)
        스택(Stack) 할당입니다.
        C#에서 스택 할당은 운영체제나 런타임에 메모리를 요청하는 것이 아니라, **CPU 레지스터의 스택 포인터(rsp)를 584바이트만큼 내리는 어셈블리 명령어 단 1줄(sub rsp, 0x248)**로 끝납니다.
        수행 시간: 사실상 0초 (0.1ns). GC 할당량: 0 Byte.
        ② 소멸(Deallocation) 성능: 비용 완전 무료 (0 CPU Instruction)
        해당 요청을 처리하는 핸들러 메서드가 끝날 때 스택 포인터가 원래 위치로 되돌아갑니다(add rsp 또는 ret).
        C++의 소멸자처럼 파괴 루틴이 호출될 필요가 없으므로 제거 비용은 0입니다. GC 감시 대상도 아닙니다.
        ③ 빈도(Frequency) 관점에서의 안전성: 극도로 안전
        이 패킷은 30Hz로 쏟아지는 인게임 패킷이 아니라, **"게임 룸에 입장할 때 딱 1번(Once per Game)"**만 실행되는 패킷입니다.
        200개 룸, 400명의 유저가 동시에 접속하더라도 프로세스 전체 수명 주기 동안 몇백 번만 실행되므로 서버 CPU나 메모리에 미치는 영향이 0.0001%도 되지 않습니다.
    요약 결론

        GameRoom_Enter_Request: 584B짜리 대형 구조체라도 스택에서 생성/소멸되고 입장 시 1회성 패킷이므로 성능/GC 부하는 전혀 없습니다. 단, 메서드 파라미터로 전달 시 복사를 막기 위해 in 키워드만 붙여주시면 완벽합니다.


    // [클라이언트] 생성 및 직렬화
    var request = new GameRoom_Enter_Request("my_jwt_token_...", 12345, "room_uuid_...");

    // MemoryPack 직렬화 (클라이언트)
    byte[] sendBytes = MemoryPackSerializer.Serialize(request);
    */
    [MemoryPackable]
    public readonly partial struct GameRoom_Enter_Request
    {
        public readonly Utf8String512 LoginToken;
        public readonly long ContentsTicket;
        public readonly Utf8String64 RoomToken;

        public GameRoom_Enter_Request(string loginToken, long contentsTicket, string roomToken)
        {
            // ❌ LoginToken.Set(loginToken) -> readonly 위반 컴파일 에러
            // ⭕ 완성된 struct 인스턴스를 직접 대입
            LoginToken = new Utf8String512(loginToken); // 또는 Utf8String512.From(loginToken)
            ContentsTicket = contentsTicket;
            RoomToken = new Utf8String64(roomToken);
        }
    }

    [MemoryPackable]
    public readonly partial struct GameRoom_Enter_Response
    {
        public readonly long AccountIdx;

        public GameRoom_Enter_Response(long accidx)
        {
            AccountIdx = accidx;
        }
    }

    /// <summary>
    /// RoomClientSession이 GameRoom에 보낼대는 이걸 보낸다.
    /// client don't use it
    /// for server internal
    /// </summary>
    public readonly partial struct EnterPlayerRequest
    {        
        public readonly long AccountIdx;

        public EnterPlayerRequest(long accidx)
        {
            AccountIdx = accidx;
        }
    }

    [MemoryPackable]
    public readonly partial struct GameRoom_BeReady_Notification
    {
        public readonly int timeoutmax;

        public GameRoom_BeReady_Notification(int tomax)
        {
            timeoutmax = tomax;
        }
    }

    [MemoryPackable]
    public readonly partial struct GameRoom_Ready_Request
    {
        public readonly long AccountIdx;

        public GameRoom_Ready_Request(long accidx)
        {
            AccountIdx = accidx;
        }
    }

    [MemoryPackable]
    public readonly partial struct GameRoom_Ready_Response
    {
        public readonly long AccountIdx;

        public GameRoom_Ready_Response(long accidx)
        {
            AccountIdx = accidx;
        }
    }

    [MemoryPackable]
    public readonly partial struct GameRoom_Start_Notification
    {
        public readonly int tc;

        public GameRoom_Start_Notification(int _tc)
        {
            tc = _tc;
        }
    }

    [MemoryPackable]
    public readonly partial struct GameRoom_Move_Push
    {
        public readonly long AccountIdx;
        public readonly float x;
        public readonly float y;
        public readonly float z;

        public GameRoom_Move_Push(long accidx, float x, float y, float z)
        {
            AccountIdx = accidx;
            this.x = x;
            this.y = y;
            this.z = z;
        }
    }
    [MemoryPackable]
    public readonly partial struct GameRoom_Use_Skill_Push
    {
        public readonly long AccountIdx;
        public readonly float x;
        public readonly float y;
        public readonly float z;
        public readonly int skillid;

        public GameRoom_Use_Skill_Push(long accidx, float x, float y, float z, int skillid)
        {
            AccountIdx = accidx;
            this.x = x;
            this.y = y;
            this.z = z;
            this.skillid = skillid;
        }
    }
    [MemoryPackable]
    public readonly partial struct GameRoom_Leave_Request
    {
        public readonly long AccountIdx;

        public GameRoom_Leave_Request(long accidx)
        {
            AccountIdx = accidx;
        }
    }

    [MemoryPackable]
    public readonly partial struct GameRoom_Leave_Response
    {
        public readonly long AccountIdx;

        public GameRoom_Leave_Response(long accidx)
        {
            AccountIdx = accidx;
        }
    }
}
