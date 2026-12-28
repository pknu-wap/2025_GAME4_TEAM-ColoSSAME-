using System;
using BattleK.Scripts.AI;
using BattleK.Scripts.Combat.Damage.Formulas;
using BattleK.Scripts.Utils;
using UnityEngine;

namespace BattleK.Scripts.Combat.Damage
{
    public enum DamageSpecGroup
    {
        Skill = 0,
        NormalAttack = 1,
        Item = 2
    }

    [Serializable]
    public class DamageSpec
    {
        [SerializeReference, SelectableReference]
        public IDamageFormula Formula;

        public DamageType Type = DamageType.Physical;
        public DamageFlags Flags = DamageFlags.None;

        [Min(0), Tooltip("계산 결과가 이 값보다 작으면 이 값으로 올린다")]
        public int MinDamage;

        [Tooltip("비워 두면 아래 Fallback Group에 맞는 기본 프로필을 쓴다")]
        public DamageSourceProfileSO Profile;

        [Tooltip("Profile이 비어 있을 때의 통계 분류. 일반 공격 SO는 NormalAttack으로 설정")]
        public DamageSpecGroup FallbackGroup = DamageSpecGroup.Skill;

        private static readonly IDamageSourceProfile SkillFallback =
            new SimpleDamageSourceProfile("Skill", DamageGroups.Skill);
        private static readonly IDamageSourceProfile NormalFallback =
            new SimpleDamageSourceProfile("NormalAttack", DamageGroups.NormalAttack);
        private static readonly IDamageSourceProfile ItemFallback =
            new SimpleDamageSourceProfile("Item", DamageGroups.Item);

        private IDamageSourceProfile ResolveFallback() => FallbackGroup switch
        {
            DamageSpecGroup.NormalAttack => NormalFallback,
            DamageSpecGroup.Item         => ItemFallback,
            _                            => SkillFallback
        };

        public IDamageSourceProfile GetProfileOrDefault(IDamageSourceProfile fallback) => Profile ? (IDamageSourceProfile)Profile : fallback;

        public int Evaluate(StaticAICore owner, StaticAICore target)
        {
            if (Formula == null) return 0;
            var raw = Formula.Evaluate(new DamageFormulaContext(owner, target));
            return Mathf.Max(MinDamage, Mathf.RoundToInt(raw));
        }

        public DamageRequest CreateRequest(StaticAICore owner, StaticAICore target, object origin = null)
        {
            var profile = Profile ? (IDamageSourceProfile)Profile : ResolveFallback();
            return profile.CreateRequest(owner, target, Evaluate(owner, target), Type, Flags, origin);
        }
    }
}