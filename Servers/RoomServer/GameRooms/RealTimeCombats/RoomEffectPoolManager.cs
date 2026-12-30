using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RoomServer.GameRooms.RealTimeCombats
{
    public readonly record struct RoomEffectPoolSpec(
    int BuffCount,
    int DebuffCount,
    int AbnormalStateCount,
    int HotCount,
    int DotCount
        );

    public sealed class RoomEffectPoolManager
    {
        private readonly LocalObjectPool<BuffEffect> _buffPool;
        private readonly LocalObjectPool<DebuffEffect> _debuffPool;
        private readonly LocalObjectPool<AbnormalStateEffect> _abnormalPool;
        private readonly LocalObjectPool<HealOverTimeEffect> _hotPool;
        private readonly LocalObjectPool<DamageOverTimeEffect> _dotPool;

        // GameRoom 생성 타스크에서 호출되어 모든 인스턴스를 미리 생성(Prewarm)
        public RoomEffectPoolManager(in RoomEffectPoolSpec spec)
        {
            _buffPool = new LocalObjectPool<BuffEffect>(spec.BuffCount);
            _debuffPool = new LocalObjectPool<DebuffEffect>(spec.DebuffCount);
            _abnormalPool = new LocalObjectPool<AbnormalStateEffect>(spec.AbnormalStateCount);
            _hotPool = new LocalObjectPool<HealOverTimeEffect>(spec.HotCount);
            _dotPool = new LocalObjectPool<DamageOverTimeEffect>(spec.DotCount);
        }

        // 대여 시에는 구체 타입 반환 -> 다운캐스팅 없이 즉시 Init 가능
        public BuffEffect RentBuff() => _buffPool.Rent();
        public DebuffEffect RentDebuff() => _debuffPool.Rent();
        public AbnormalStateEffect RentAbnormalState() => _abnormalPool.Rent();
        public HealOverTimeEffect RentHoT() => _hotPool.Rent();
        public DamageOverTimeEffect RentDoT() => _dotPool.Rent();

        // 반납 시에는 베이스 타입으로 받아 내부 Type enum으로 분기
        public void Return(DurationEffect effect)
        {
            switch (effect.Type)
            {
                case EffectType.Buff:
                    _buffPool.Return((BuffEffect)effect);
                    break;
                case EffectType.Debuff:
                    _debuffPool.Return((DebuffEffect)effect);
                    break;
                case EffectType.AbnormalState:
                    _abnormalPool.Return((AbnormalStateEffect)effect);
                    break;
                case EffectType.HealOverTime:
                    _hotPool.Return((HealOverTimeEffect)effect);
                    break;
                case EffectType.DamageOverTime:
                    _dotPool.Return((DamageOverTimeEffect)effect);
                    break;
            }
        }
    }
}
