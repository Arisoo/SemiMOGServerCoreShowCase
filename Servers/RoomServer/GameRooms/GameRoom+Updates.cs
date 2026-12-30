using Microsoft.Extensions.Logging;
using RoomServer.GameRooms.RealTimeCombats;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RoomServer.GameRooms
{
    public partial class GameRoom
    {
        

        private async Task RunLoopAsync(CancellationToken ct)
        {
            // 간격을 늘려 빈도수를 줄이면 더많음 룸인스턴스를 처리할 수 있음
            //  만일 턴제라면 더욱더...지연이 발생해도 큰 문제가 없기에
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(33));

            // gc 최소화를 위해 함수기반으로 처리
            //  꼭 필요한 클래스 인스턴스는 방생성시 미리 풀링해서 사용
            try
            {
                while (!ct.IsCancellationRequested && await timer.WaitForNextTickAsync(ct))
                {
                    // 이 안에서는 await를 쓰지 않고, 빠르게 처리하도록
                    // todo 상태패턴 사용여부

                    // 1. 인바운드 큐/채널 처리 (소비)
                    ProcessInboundMessages();

                    if (GameRoomState.WaitClosing != state)
                    {
                        // 2. 룸 월드 시뮬레이션 (이동, 스킬, 쿨다운 등)
                        UpdateGameWorld();
                    }

                    // 좀비나, 종료처리가 완료된 경우 GameRoomClosedException 예외를 던진다.
                    EnsureActiveState();
                }
            }
            catch (GameRoomClosedException)
            {

            }
            catch (OperationCanceledException)
            {

            }
            catch (Exception ex)
            {
                // 방 단위 로깅 및 크래시 핸들링
                HandleRoomCrash(ex);
            }
            finally
            {
                // delay 방 종료 처리 리스트에 추가한다.
                //  예외로 빠져 나올수도 있으니 종료플래그 셋팅
                //  여튼 더이상 CancelAsync()는 불필요
                Interlocked.Exchange(ref _isClosed, 1);
                InboundChannelOnStruct.Writer.TryComplete();
                InboundChannelOnClassic.Writer.TryComplete();
                gamerooms.TryRemove(Key, out _);
                Program.CommonLogger.LogInformation($"room {Key} deleted - {gamerooms.Count}");
                DelayedClose();
            }
        }

        private void ProcessInboundMessages()
        {
            int processedCount = 0;

            while (InboundChannelOnClassic.Reader.TryRead(out var classicmessage))
            {
                ExecuteClassicMessage(classicmessage);
                processedCount++;

                if (processedCount >= MaxProcessPerTick)
                {
                    // todo 방이 너무 혼잡하다
                    //HandleAbnormalTraffic();
                    return;
                }
            }

            // 비동기 대기가 아닌, 현재 시점에 버퍼에 있는 것만 non-blocking으로 즉시 비움
            while (InboundChannelOnStruct.Reader.TryRead(out var message))
            {
                ExecuteMessage(ref message);
                processedCount++;

                if (processedCount >= MaxProcessPerTick)
                {
                    // todo 방이 너무 혼잡하다
                    //HandleAbnormalTraffic();
                    return;
                }
            }
        }

        private void EnsureActiveState()
        {
            long now = Environment.TickCount64;

            // 1초에 한 번만 실행되도록 쓰로틀링 (30Hz 틱 루프 부하 원천 차단)
            if (now - _lastHealthCheckTick < HealthCheckIntervalMs)
                return;

            // spam client cut!!
            foreach (var player in thePlayers)
            {
                if (maxAccRequestPerSeconds < player.Value.accRequest)
                {
                    player.Value.linkdead++;
                    player.Value.clientSession.Close();
                }
                else
                {
                    player.Value.accRequest = 0;
                }
            }

            _lastHealthCheckTick = now;
            long stateDuration = now - state_start_tick;

            // 1. 방 수명주기 상태(State)별 타임아웃 검사
            switch (state)
            {
                case GameRoomState.WaitEnter:
                    if (stateDuration > WaitEnterTimeoutMs)
                        throw new GameRoomClosedException();
                    return; // 입장 중에는 플레이어 헬스체크를 건너뜀

                case GameRoomState.WaitReady:
                    if (stateDuration > ReadyTimeoutMs)
                        throw new GameRoomClosedException();
                    break;

                case GameRoomState.WaitClosing:
                    if (stateDuration > ClosingTimeoutMs)
                        throw new GameRoomClosedException();
                    return; // 종료 대기 중에는 추가 헬스체크 불필요

            }

            // 2. 플레이어 네트워크 헬스체크 (InGame, WaitReady 등 플레이 단계)
            CheckPlayersHealth(now);
        }
        /// <summary>
        /// todo 모드별로 다르게 두도록, 실제 alive 유저수가 이 수치 미만일대 방을 폭발!!!
        /// </summary>
        private const int MinRequiredPlayersForAliveRoom = 2;
        private void CheckPlayersHealth(long now)
        {
            if (thePlayers.Count == 0)
                throw new GameRoomClosedException();

            int aliveCount = 0;

            foreach (var player in thePlayers.Values)
            {
                if (0 < player.linkdead)
                {
                    player.linkdead++;
                    continue;
                }
                // Session에서 Volatile.Read로 최신 TickCount를 원자적으로 가져온다고 가정
                long lastRecv = player.clientSession.LastRecvTime;

                if (now - lastRecv <= ZombieTimeoutMs)
                {
                    aliveCount++;
                }
                else
                {
                    player.linkdead++;
                    // 좀비 세션 감지 시 세션 강제 절단 트리거 (선택 사항)
                    // player.clientSession.Close();
                }
            }


            if (aliveCount < MinRequiredPlayersForAliveRoom)
            {
                throw new GameRoomClosedException();
            }
        }
        private void UpdateGameWorld() 
        {
            // 1. broadcast bundling 을 위한 준비
            BeginFrameBatch();

            // 게임월드 갱신은 크게 3가지로 나뉜다.
            //  여기에 ai agent가 있으면 ai-logic-update도 추가된다.

            // 2. duration processing

            // 3. move processing
            //  이동액션은 경로를 변경하는등 이동벡터를 변경한다.
            //  넉백같은 경우 이동벡터가 발생한다.
            //  이동 처리는 이동벡터로 실제 위치갱신을 수행한다.
            //  즉 여기는 이동 원인(action, duration) 처리가 아니라, 실제 이동 결과 처리에 해당됨.

            // 4. action processing
            //  action을 먼저 처리하면, 곧바로 틱처리가 일어나서, 예외코드가 많아진다.
            //  따라서 맨 마지막에 처리한다.
            //  액션은 시간흐름에 따라 phase가 변경되면서 부수적인 트리거,충돌처리등이 발생한다.
            //  실제 물리시뮬레이션까지 처리할지는 게임에 맞게
            //ProcessPlayerActions();


            //ProcessAiLogic(deltaTime);

            // 4. 지연 삭제(사망/투사체 소멸) 정리 및 브로드캐스팅
            //CleanupDestroyedEntities();


            // 5. bundling한 메시지를 브로드캐스팅한다.
            EndFrameBatchAndBroadcast();
        }

        /// <summary>
        /// 여기선 만료와 OnTick을 호출한다.
        /// </summary>
        /// <param name="targetEffects">CurrentPlayer.durationEffects, 혹은 GameRoom이 소유해도, DurationEffect 자체에 target(caster가 아니라 적용대상)정보가 있음</param>
        /// <param name="deltaTime">아주 정밀하게 줄 필욘 없으니, 고정 틱간격을 줘도 무관</param>
        public void UpdateEffects(List<DurationEffect> targetEffects, float deltaTime)
        {
            // 역순 순회로 만료된 이펙트를 리스트 제거 비용 최소화(Swap-Back 가능)하며 반납
            for (int i = targetEffects.Count - 1; i >= 0; i--)
            {
                DurationEffect effect = targetEffects[i];
                effect.OnTick(deltaTime);

                if (effect.IsExpired)
                {
                    effect.OnRemove();
                    targetEffects.RemoveAt(i);
                    EffectPools.Return(effect);
                }
            }
        }
    }
}
