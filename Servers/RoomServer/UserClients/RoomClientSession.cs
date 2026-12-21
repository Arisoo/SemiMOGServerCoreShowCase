using Common.DTO;
using Common.DTO.GameRoom;
using MemoryPack;
using Microsoft.Extensions.Logging;
using RoomServer.GameRooms;
using Server.SocketEngine;
using Server.SocketEngine.ClientSessions;
using ServerCommon.DBMediator.Models;
using ServerCommon.Log;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace RoomServer.UserClients
{    
    public partial class RoomClientSession : TypedBinarySession
    {
        //protected static Dictionary<PacketType, GameRoomRequestType> tossTypeMaps = new Dictionary<PacketType, GameRoomRequestType>
        //{
        //    { PacketType.GameRoom_Enter_Request, GameRoomRequestType.GameRoom_Enter_Request },
        //    { PacketType.GameRoom_Ready_Request, GameRoomRequestType.GameRoom_Ready_Request },
        //    { PacketType.GameRoom_Char_Move_Request, GameRoomRequestType.GameRoom_Char_Move_Request },
        //    { PacketType.GameRoom_Char_Skill_Request, GameRoomRequestType.GameRoom_Char_Skill_Request },
        //    { PacketType.GameRoom_Leave_Request, GameRoomRequestType.GameRoom_Leave_Request },
        //};
        public enum State
        {
            /// <summary>
            /// 연결만 한 상태
            ///     EnterGameRoom
            /// </summary>
            UnAuth,
            /// <summary>
            /// EnterGameRoom 완료 대기중
            ///     GameRoom안에서 비동기적으로 입장 및 해당 플레이어의 정보를 DB에서 읽어옴
            /// </summary>
            WaitForEnterRoom,
            /// <summary>
            /// EnterGameRoom이 완료되어 정상적으로 Rooom Event를 요청 가능한 상태
            /// InRoom 에서의 Player상태는 RoomPlayer등이 관리함,
            /// RoomClientSession은 송수신역할+토큰인증
            /// Player의 상태까지 RoomClientSession으로 올리면, GameRoom에 토스하지 않고 RoomClientSession 단계서 필터링이 가능하다.
            /// </summary>
            InRoom,
            /// <summary>
            /// 명시적으로 끊었거나, 헬스체크가 안되어 좀비 종료 처리중
            /// </summary>
            InClose,
        }

        public State state = State.UnAuth;

        public RoomClientSession(Socket socket, BufferManager bufferManager, ILogger logger) : base(socket, bufferManager, logger)
        {
            
        }

        protected override async Task DispatchAsync(int type, byte[] bodyBytes)
        {
            // delay closing 중인지 여부만 체크한다.
            //  healthcheck등의 종료 처리는 Server.SocketEngine 계층에서 수행하도록
            if (state == State.InClose) return;
            try
            {
                PacketType packetType = (PacketType)type;
                
                // -------------------------------------------------------------
                // [1단계: 사전 검증] '미정의 패킷'과 'Response 패킷' 차단!
                // -------------------------------------------------------------                
                if (packetType <= PacketType.Client_Range_Start || packetType >= PacketType.Client_Range_End)
                {
                    Close();
                    return;
                }

                // 일단 여기선 상태패턴은 쓰지 않고, 상태값 조사만 간단하게 사용

                // -------------------------------------------------------------
                // [2단계: 세션 및 토큰 갱신]
                // -------------------------------------------------------------
                if (packetType != PacketType.GameRoom_Enter_Request)
                {
                    // 아직 체크인(로그인)도 안 한 소켓이 다른 패킷을 쏘면 즉시 차단
                    if (accountSessionNode == null)
                    {
                        Close();
                        return;
                    }

                    var asn = await validLogInTokenAsync();
                    if (null == asn)
                    {                        
                        var erres = new CommonErrorResponse(type, (int)ErrorCode.ExpiredSession);

                        // 명시적으로 leaveroom을 날려라
                        if (State.InRoom == state || State.WaitForEnterRoom == state)
                        {
                        }
                        
                        state = State.InClose;
                        SendMemoryPack<CommonErrorResponse>((int)PacketType.CommonErrorResponse, ref erres);
                        DelayedClose(3000);
                        return;
                    }
                    accountSessionNode = asn;

                }

                // gc 최소화를 위해 멤버함수 호출 형태로 처리

                // -------------------------------------------------------------
                // [3단계: 비즈니스 로직 디스패치]
                //  TCPIPFrontServer(Gateway)는 request per thread , API 형태로 처리하니 여기서 곧바로 로직 처리를 호출
                // -------------------------------------------------------------
                switch (packetType)
                {
                    case PacketType.GameRoom_Enter_Request: await onEnterGameRoomRequestAsync((int)packetType, bodyBytes); break;

                    case PacketType.GameRoom_Leave_Request: await onLeaveGameAsync((int)packetType, bodyBytes); break;

                    case PacketType.GameRoom_Ready_Request: await onReadyAsync((int)packetType, bodyBytes); break;

                    case PacketType.GameRoom_Move_Push: await onCharMoveAsync((int)packetType, bodyBytes); break;

                    case PacketType.GameRoom_Use_Skill_Push: await onCharSkillAsync((int)packetType, bodyBytes); break;

                    default:
                        Close();
                        return;
                }

            }
            catch(GameRoomClosedException ex)
            {
                state = State.InClose;
                SendCommonErrorResponse(type,(int)ErrorCode.Room_Closed);
                DelayedClose(3000);
            }
            catch (Exception ex)
            {
                // 예외 발생 시 보안을 위해 소켓 강제 차단
                Close();
            }
        }
    }
}
