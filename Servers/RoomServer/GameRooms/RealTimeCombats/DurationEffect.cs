using Google.Protobuf.WellKnownTypes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RoomServer.GameRooms.RealTimeCombats
{
    public enum EffectType : byte
    {
        Buff = 0,
        Debuff = 1,
        AbnormalState = 2,
        HealOverTime = 3,
        DamageOverTime = 4
    }

    /// <summary>
    /// 지속효과의 일반 클래스/인터페이스
    ///     
    /// </summary>
    public abstract class DurationEffect
    {
        public abstract EffectType Type { get; }


        // 공통 필드
        public int EffectId { get; protected set; }
        /// <summary>
        /// 효과를 발생시킨 시전자, 참고용
        /// </summary>
        public PlayerInGameRoom? CasterId { get; protected set; }
        /// <summary>
        /// 효과가 적용되고 있는 대상, 실제 효과 소유자
        /// </summary>
        public PlayerInGameRoom? TargetId { get; protected set; }
        public float Duration { get; protected set; }
        public float ElapsedTime { get; protected set; }
        public bool IsExpired => ElapsedTime >= Duration;

        public virtual void OnApply() { }

        public virtual void OnTick(float deltaTime)
        {
            ElapsedTime += deltaTime;
        }

        public virtual void OnRemove() { }

        protected void reset()
        {
            EffectId = 0;
            CasterId = null;
            TargetId = null;
            Duration = 0f;
            ElapsedTime = 0f;


        }
    }

    public sealed class BuffEffect : DurationEffect, IPoolable
    {
        public override EffectType Type => EffectType.Buff;
        public int StatType { get; private set; }
        public float ModifierValue { get; private set; }
        public bool IsPercentage { get; private set; }

        public void Init(int effectId, PlayerInGameRoom casterId, PlayerInGameRoom targetId, float duration, int statType, float value, bool isPct)
        {
            EffectId = effectId; CasterId = casterId; TargetId = targetId; Duration = duration;

            // IsPercentage 불필요, 추가형과 증가형은 StatType 자체가 다름
            //  AddedStrength 와 IncreasedStrength 는 엄연히 다른것
            //  따라서 IsPercentage 자체를 논할 필욘 없다.
            //  어떻게 계산식으로 최종 도출될지는 Player.ReCalc() 등에서 책임 진다.
            StatType = statType; ModifierValue = value; IsPercentage = isPct;
        }

        public void Reset()
        {
            base.reset();   
            StatType = 0; ModifierValue = 0f; IsPercentage = false;
        }

        public override void OnApply()
        {
            base.OnApply();
            // target.accBuffState[StatType] += ModifierValue;

            // target.Recalc(); 
        }

        public override void OnRemove()
        {
            base.OnRemove();

            // target.accBuffState[StatType] -= ModifierValue;

            // target.Recalc(); 
        }
    }

    public sealed class DebuffEffect : DurationEffect, IPoolable
    {
        public override EffectType Type => EffectType.Debuff;

        public int StatType { get; private set; }
        public float ReductionValue { get; private set; }
        public int CurrentStack { get; private set; }
        public int MaxStack { get; private set; }

        public void Init(int effectId, PlayerInGameRoom casterId, PlayerInGameRoom targetId, float duration, int statType, float reduction, int maxStack)
        {
            EffectId = effectId; CasterId = casterId; TargetId = targetId; Duration = duration;
            StatType = statType; ReductionValue = reduction; MaxStack = maxStack; CurrentStack = 1;
        }

        public void AddStack() { if (CurrentStack < MaxStack) CurrentStack++; ElapsedTime = 0f; }

        public void Reset()
        {
            base.reset();
            StatType = 0; ReductionValue = 0f; CurrentStack = 0; MaxStack = 0;
        }

        public override void OnApply()
        {
            base.OnApply();
            // target.accDeBuffState[StatType] += ReductionValue;

            // 재계산을 매번 호출하지 않으려면, target.bStatChanged = true; 하지만...
            //  하지만 시점을 잘못 잡으면, 효과가 미적용된체, 다음 효과처리가 일어날수 있다.
            //  예: 공격력 디버프 발동되고, 같은 phase 단계에서 소유자의 공격력 활용 처리가 일어나면, 버그스멜이다.
            //  공격력증가+단일딜 예: BuffEffect 처리가 먼저 일어나고(당연히 데이터 정의에서 먼저 했을시), InsDmgEffect 를 처리한다면
            //      유저경험으론 공격력증가가 반영된 피해처리가 일어나야 한다.
            //      그런데 Recalc를 Update Loop 마지막 맥락에서 한번만 처리하면, 버그가 되는것이다.
            // target.Recalc(); 
        }

        public override void OnRemove()
        {
            base.OnRemove();

            // target.accDeBuffState[StatType] -= ReductionValue;

            // 재계산을 매번 호출하지 않으려면, target.bStatChanged = true; 하지만...
            //  하지만 시점을 잘못 잡으면, 효과가 미적용된체, 다음 효과처리가 일어날수 있다.
            //  예: 공격력 디버프 발동되고, 같은 phase 단계에서 소유자의 공격력 활용 처리가 일어나면, 버그스멜이다.
            // target.Recalc(); 
        }
    }

    public sealed class AbnormalStateEffect : DurationEffect, IPoolable
    {
        public override EffectType Type => EffectType.AbnormalState;

        public int CrowdControlFlags { get; private set; } // Stun, Silence, Root 등 비트플래그
        public bool IsCleansable { get; private set; }

        public void Init(int effectId, PlayerInGameRoom casterId, PlayerInGameRoom targetId, float duration, int ccFlags, bool cleansable)
        {
            EffectId = effectId; CasterId = casterId; TargetId = targetId; Duration = duration;
            CrowdControlFlags = ccFlags; IsCleansable = cleansable;
        }

        public bool HasFlag(int flag) => (CrowdControlFlags & flag) != 0;

        public void Reset()
        {
            base.reset();
            CrowdControlFlags = 0; IsCleansable = false;
        }

        public override void OnApply()
        {
            base.OnApply();
            // target.ccflag[CrowdControlFlags]++;
        }

        /// <summary>
        /// 만료로 제거, 디스펠로 제거, 사망으로 제거 등 필요한 경우에 반드시 호출!
        /// </summary>
        public override void OnRemove()
        {
            base.OnRemove();
            // target.ccflag[CrowdControlFlags]--;
        }
    }

    public sealed class HealOverTimeEffect : DurationEffect, IPoolable
    {
        public override EffectType Type => EffectType.HealOverTime;
        public float TickInterval { get; private set; }
        public float HealPerTick { get; private set; }
        private float _tickTimer;

        public void Init(int effectId, PlayerInGameRoom casterId, PlayerInGameRoom targetId, float duration, float interval, float healPerTick)
        {
            EffectId = effectId; CasterId = casterId; TargetId = targetId; Duration = duration;
            TickInterval = interval; HealPerTick = healPerTick; _tickTimer = 0f;
        }

        public override void OnTick(float deltaTime)
        {
            base.OnTick(deltaTime);
            _tickTimer += deltaTime;
            if (_tickTimer >= TickInterval)
            {
                _tickTimer -= TickInterval;
                ExecuteHeal();
            }
        }

        private void ExecuteHeal() { /* HoT 전용 회복 처리 */ }

        public void Reset()
        {
            base.reset();
            TickInterval = 0f; HealPerTick = 0f; _tickTimer = 0f;
        }
    }

    public sealed class DamageOverTimeEffect : DurationEffect, IPoolable
    {
        public override EffectType Type => EffectType.DamageOverTime;

        public float TickInterval { get; private set; }
        public float DamagePerTick { get; private set; }
        public byte DamageType { get; private set; } // Physical, Magic, True
        private float _tickTimer;

        public void Init(int effectId, PlayerInGameRoom casterId, PlayerInGameRoom targetId, float duration, float interval, float dmgPerTick, byte dmgType)
        {
            EffectId = effectId; CasterId = casterId; TargetId = targetId; Duration = duration;
            TickInterval = interval; DamagePerTick = dmgPerTick; DamageType = dmgType; _tickTimer = 0f;
        }

        public override void OnTick(float deltaTime)
        {
            base.OnTick(deltaTime);
            _tickTimer += deltaTime;
            if (_tickTimer >= TickInterval)
            {
                _tickTimer -= TickInterval;
                ExecuteDamage();
            }
        }

        private void ExecuteDamage() { /* DoT 전용 데미지 처리 */ }

        public void Reset()
        {
            base.reset();
            TickInterval = 0f; DamagePerTick = 0f; DamageType = 0; _tickTimer = 0f;
        }
    }
}
