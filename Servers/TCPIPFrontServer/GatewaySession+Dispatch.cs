using Common.DTO;
using Common.DTO.GatewayServer;
using MySqlX.XDevAPI;
using Org.BouncyCastle.Asn1.Ocsp;
using Server.SocketEngine;
using ServerCommon.CacheMediator;
using ServerCommon.DBMediator.Models;
using ServerCommon.Log;
using System;
using System.Buffers.Binary;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TCPIPFrontServer.UserClient.Requests;

namespace TCPIPFrontServer
{
    public partial class GatewaySession : AsyncSocket
    {
        // 허용 패킷을 매번 추가하지 않을려면
        //  request_start = 100, request_end = 50 000 000 , response_start = 60 000 000 , response_end = 999 999 999 형태를 취해 범위로 검사
        //// [정적 캐시] 클라이언트가 보낼 수 있는 합법적인 패킷(C2S)만 모아둔 불변 화이트리스트
        //// .NET 8 FrozenSet: Zero-Allocation, 초고속 O(1) 검색 보장
        //private static readonly FrozenSet<PacketType> AllowedClientPackets = new[]
        //{
        //    PacketType.CheckInMatchingWorldRequest,
        //    PacketType.QueueMatchingRequest,
        //}.ToFrozenSet();


        private async Task ProcessQueueLoopAsync()
        {
            try
            {
                var reader = _packetChannel.Reader;

            
                // 채널에 패킷이 들어올 때까지 비동기로 대기 (CPU 낭비 제로)
                while (await reader.WaitToReadAsync())
                {
                    while (reader.TryRead(out var packet))
                    {
                        // ★ 이전 패킷의 DB/네트워크 비동기 처리가 끝날 때까지 
                        // 다음 패킷으로 넘어가지 않으므로 패킷 순서가 100% 완벽히 보장됩니다!
                        await DispatchAsync(packet.type, packet.body);
                    }
                }
            }
            catch (Exception ex)
            {
                // 비즈니스 로직 중 처리되지 않은 예외 처리 및 소켓 정리
                Console.WriteLine($"[Dispatch Error] {ex}");
                Close();
            }
        }

        // =========================================================================
        // 2. 도메인 로직 진입점 (원하시는 대로 편안하게 async/await 작성)
        // =========================================================================
        protected virtual async Task DispatchAsync(int type, string body)
        {
            try
            {
                // 항상 유저 액션 로그가 남으므로 초기화
                List<useraction_common_log> uac_loglist = new List<useraction_common_log>(10);
                PacketType packetType = (PacketType)type;
                DispatchReturnTuple? rtobj = null;

                // -------------------------------------------------------------
                // [1단계: 사전 검증] '미정의 패킷'과 'Response 패킷' 차단!
                // -------------------------------------------------------------
                //if (!AllowedClientPackets.Contains(packetType))
                //{
                //    // 정의되지 않았거나, 서버 전용(Response 등) 패킷을 쐈다면 즉시 차단
                //    Close();
                //    return;
                //}
                if (packetType <= PacketType.Client_Range_Start || packetType >= PacketType.Client_Range_End)
                {
                    Close();
                    return;
                }


                // -------------------------------------------------------------
                // [2단계: 세션 및 토큰 갱신]
                // -------------------------------------------------------------
                if (packetType != PacketType.CheckInMatchingWorldRequest)
                {
                    // 아직 체크인(로그인)도 안 한 소켓이 다른 패킷을 쏘면 즉시 차단
                    if (accountSessionNode == null)
                    {
                        Close();
                        return;
                    }

                    // 주기적 토큰 갱신 체크 (Redis 부하 분산)
                    if (RedisRefreshGapMS <= (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - _lastRedisRefreshTime))
                    {
                        accountSessionNode = await TokenManager.ValidLogInTokenAsync(
                            accountSessionNode.loginToken,
                            accountSessionNode.contentsToken,
                            accountSessionNode.accidx);

                        // 토큰 만료 시: 에러 응답 주고 즉시 연결 끊기
                        if (accountSessionNode == null)
                        {
                            sendResponse(new ResponseBase { errorcode = (int)ErrorCode.ExpiredSession }, (int)PacketType.CommonErrorResponse);
                            Close();
                            return;
                        }

                        _lastRedisRefreshTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    }
                }

                // -------------------------------------------------------------
                // [3단계: 비즈니스 로직 디스패치]
                // -------------------------------------------------------------
                switch (packetType)
                {
                    case PacketType.CheckInMatchingWorldRequest:
                        // CheckIn 내부에서 토큰 검증 후 accountSessionNode를 세팅함
                        rtobj = await CheckInMatchingWorld.ProcessAsync(this, body, uac_loglist);
                        break;

                    case PacketType.QueueMatchingRequest:
                        rtobj = await QueueMatching.ProcessAsync(this, body, uac_loglist);
                        break;

                    default:
                        Close();
                        return;
                }

                // 로직 처리 실패나 미반환 방어
                if (rtobj == null)
                {
                    Close();
                    return;
                }

                // -------------------------------------------------------------
                // [4단계: 공통 응답 전송 및 비동기 로깅] (CheckIn 포함 모든 패킷 공통)
                // -------------------------------------------------------------
                sendResponse(rtobj.response, rtobj.resPacketType);

                // 성공 응답이고 쌓인 로그가 있다면 백그라운드로 안전하게 전달
                if ((int)ErrorCode.Success == rtobj.response.errorcode && 0 < uac_loglist.Count)
                {
                    _ = LoggingHelper.PostFuncAsync(uac_loglist, CommonLogger);
                }
            }
            catch (Exception ex)
            {
                // 예외 발생 시 보안을 위해 소켓 강제 차단
                Close();
            }
        }

        protected void sendResponse(ResponseBase response, int packettype)
        {
            // [0] 중간 string 생성 없이 UTF-8 바이트로 직렬화
            byte[] bodyBytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(response);

            int headerSize = 8; // Size(4) + PacketType(4)
            int size = headerSize + bodyBytes.Length;

            // -----------------------------------------------------------------
            // [1] size가 MaxPacketSize를 넘어서면?
            // -----------------------------------------------------------------
            // 패킷마다 버퍼를 생성하므로 '버퍼 부족'이 아니라 '프로토콜 규격 위반'을 검사합니다.
            // 단일 응답이 기획상 허용치(예: 64KB)를 넘는 것은 데이터 설계 미스이거나 비정상 상황입니다.
            if (size > MaxPacketSize)
            {
                // todo CommonLogger가 필요
                // 에러 로깅 후 전송 차단 (거대 패킷으로 인한 서버/클라 메모리 폭파 방어)
                Console.WriteLine($"[Protocol Error] Packet size {size} exceeds MaxPacketSize {MaxPacketSize}");
                return;
            }

            // -----------------------------------------------------------------
            // [2] 딱 필요한 크기(size)만큼 버퍼를 생성하고 데이터 기록
            // -----------------------------------------------------------------
            // .NET Core/.NET 8 전용 고속 할당: 0으로 메모리를 밀어버리는 오버헤드를 건너뜁니다.
            byte[] sendBuffer = GC.AllocateUninitializedArray<byte>(size);

            // 헤더 기록 (Size, PacketType)
            BinaryPrimitives.WriteInt32LittleEndian(sendBuffer.AsSpan(0, 4), size);
            BinaryPrimitives.WriteInt32LittleEndian(sendBuffer.AsSpan(4, 4), packettype);

            // 바디 복사 (Header 바로 뒤 8번 오프셋부터)
            Buffer.BlockCopy(bodyBytes, 0, sendBuffer, headerSize, bodyBytes.Length);

            // -----------------------------------------------------------------
            // [3] PostSendAsync 호출
            // -----------------------------------------------------------------
            // 이 sendBuffer는 온전히 이 패킷만의 독립 소유물이므로
            // SendQueue에 들어가서 며칠 동안 대기하다 날아가도 덮어쓰여질 위험이 0%입니다!
            PostSendAsync(sendBuffer, 0, size);
        }

    }
}
