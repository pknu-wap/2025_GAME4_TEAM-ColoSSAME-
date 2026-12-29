using System.Collections.Generic;
using BattleK.Scripts.AI;
using BattleK.Scripts.AI.CCState;
using BattleK.Scripts.AI.Skill.Base;
using BattleK.Scripts.Data.ClassInfo;
using BattleK.Scripts.Data.Type.AIDataType.CC;
using BattleK.Scripts.HP;
using BattleK.Scripts.Manager;
using Skill;
using StrategyBook;
using UnityEngine;

namespace BattleScreen
{
    /// <summary>전투 화면이 보여 주는 용병 한 명. 값은 모두 전투 쪽에서 읽기만 한다.</summary>
    public class BattleUnit
    {
        public const float LowRatio = .3f;
        private static readonly IReadOnlyList<RuntimeSkill> NoSkills = new List<RuntimeSkill>();

        public readonly StaticAICore Core;
        public readonly bool IsAlly;
        public readonly string Id;
        public readonly int Tier;
        public readonly int Level;
        public readonly Sprite Portrait;

        private readonly string savedName;
        private readonly int classId; // 다른 화면과 같은 캐릭터 데이터의 직업 번호 (전투 쪽 UnitClass와 순서가 다르다)

        public BattleUnit(StaticAICore core, bool isAlly)
        {
            Core = core;
            IsAlly = isAlly;
            Id = core.TryGetComponent(out CharacterID id) ? id.characterKey : null;
            if (UnitStatRepository.TryGet(Id, out UnitDisplayInfo info))
            {
                savedName = info.UnitName;
                Tier = info.Tier;
                Level = info.Level;
            }
            Portrait = core.runtimeStat.CharacterImage;
            CharacterData data = CharacterInfoProvider.GetCharacterData(Id);
            classId = data != null ? (int)data.Class : 0;
        }

        public string Name => StrategyUnit.Shorten(Id, Loc.UnitName(Id, savedName));
        public string ClassName => Loc.GetOr("bar_class_" + classId, string.Empty);
        public string Stars => new string('★', Mathf.Clamp(Tier, 0, 5));

        public int Hp => Core.Health.Current;
        public int MaxHp => Core.Health.Max;
        public float Ratio => Core.Health.Ratio;
        public bool IsDown => Hp <= 0;
        public bool IsLow => !IsDown && Ratio <= LowRatio;
        /// <summary>표시할 상태. 1 독, 2 화상, 3 둘 다. 쓰러지면 0.</summary>
        public int Status => IsDown ? 0 : (Core.HasVisualStatus(StatusVisualType.Poison) ? 1 : 0) + (Core.HasVisualStatus(StatusVisualType.Burn) ? 2 : 0);
        public int Injury => Mathf.Clamp((int)Core.runtimeStat.InjuryLevel, 0, 2);
        public ItemData Item => Core.runtimeStat.Item;

        public (float Base, float Total, float Delta) Attack =>
            Core.GetDisplayValue(FlatStatusType.AttackDamageFlat, StatusType.AttackDamageMultiplier, Core.runtimeStat.AttackDamage);
        public (float Base, float Total, float Delta) Defense =>
            Core.GetDisplayValue(FlatStatusType.DefenseFlat, StatusType.DefenseMultiplier, Core.runtimeStat.Defense);

        // =============================
        // 스킬
        // =============================

        public IReadOnlyList<RuntimeSkill> Skills => Core.SkillState != null ? Core.SkillState.Skills : NoSkills;

        /// <summary>0: 3성 스킬, 1: 4성 스킬, 2: 궁극기. 직업 스킬 목록의 순서([0,1] [2,3] [4])로 정해진다.</summary>
        public int SkillTier(int index)
        {
            List<ClassSkillPoolSO.SkillRef> equipped = Core.runtimeStat.EquippedSkills;
            ClassSkillPoolSO pool = Core.runtimeStat.SkillPoolSo;
            if (pool == null || equipped == null || equipped.Count != Skills.Count) return 0;
            return Mathf.Clamp(pool.skills.IndexOf(equipped[index]) / 2, 0, 2);
        }

        /// <summary>카드와 발밑 막대에 보여 줄 스킬. 가장 높은 등급 하나.</summary>
        public int MainSkill
        {
            get
            {
                int best = -1;
                for (int i = 0; i < Skills.Count; i++)
                    if (best < 0 || SkillTier(i) > SkillTier(best)) best = i;
                return best;
            }
        }

        public float SkillRemain(int index) =>
            Mathf.Max(0f, Skills[index].LastUsedTime + Skills[index].Data.Cooldown - Time.time);

        /// <summary>스킬이 찬 정도. 1이면 바로 쓸 수 있다.</summary>
        public float SkillCharge(int index)
        {
            float cooldown = Skills[index].Data.Cooldown;
            return cooldown <= 0f ? 1f : 1f - Mathf.Clamp01(SkillRemain(index) / cooldown);
        }
    }
}
