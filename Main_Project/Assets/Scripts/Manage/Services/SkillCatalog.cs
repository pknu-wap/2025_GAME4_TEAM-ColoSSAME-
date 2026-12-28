using System.Collections.Generic;
using BattleK.Scripts.AI.Skill.Base;
using BattleK.Scripts.Data.Stat;

namespace TeamManage
{
    public enum SkillTier
    {
        Tier3 = 0,
        Tier2 = 1,
        Ultimate = 2,
        Unknown = 3
    }

    public readonly struct SkillEntryData
    {
        public readonly string SkillName;
        public readonly SkillSO Skill;
        public readonly SkillTier Tier;
        public readonly int Level;
        public readonly bool Owned;
        public readonly bool Equipped;
        /// <summary>이 스킬이 열리는 성급까지 올랐는지</summary>
        public readonly bool TierReached;

        public bool Exists => Skill != null;

        public string DisplayName =>
            Skill != null && !string.IsNullOrEmpty(Skill.SkillName) ? Skill.SkillName : SkillName;

        public SkillEntryData(SkillSO skill, SkillTier tier, int level, bool owned, bool equipped, bool tierReached)
        {
            SkillName = skill != null ? skill.name : null;
            Skill = skill;
            Tier = tier;
            Level = level;
            Owned = owned;
            Equipped = equipped;
            TierReached = tierReached;
        }
    }

    public static class SkillCatalog
    {
        // 화면 순서: 궁극기 → 티어 3 → 티어 2 (값은 스킬 풀의 번호)
        private static readonly int[] DisplayOrder = { 4, 2, 3, 0, 1 };

        public static string GetTierLabel(SkillTier tier)
        {
            return tier switch
            {
                SkillTier.Tier3 => Loc.Get("skill_tier3"),
                SkillTier.Tier2 => Loc.Get("skill_tier2"),
                SkillTier.Ultimate => Loc.Get("skill_ultimate"),
                _ => string.Empty
            };
        }

        /// <summary>스킬이 열리는 성급</summary>
        public static int GetRequiredStar(SkillTier tier)
        {
            return tier switch
            {
                SkillTier.Tier2 => 3,
                SkillTier.Tier3 => 4,
                SkillTier.Ultimate => 5,
                _ => 0
            };
        }

        // 스킬 풀 순서: [0,1] = ★3에 열리는 티어 2, [2,3] = ★4에 열리는 티어 3, [4] = 궁극기 (ClassSkillPoolSO와 같음)
        private static SkillTier GetTierByPoolIndex(int index)
        {
            if (index == 0 || index == 1) return SkillTier.Tier2;
            if (index == 2 || index == 3) return SkillTier.Tier3;
            if (index == 4) return SkillTier.Ultimate;
            return SkillTier.Unknown;
        }

        public static SkillSO FindSkill(RandomSkillGrantA grant, Unit unit, string skillName, out SkillTier tier)
        {
            tier = SkillTier.Unknown;

            List<SkillSO> pool = grant.GetAllSkills(unit.UnitClass);
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i] == null || pool[i].name != skillName) continue;
                tier = GetTierByPoolIndex(i);
                return pool[i];
            }

            return null;
        }

        public static string GetDisplayName(RandomSkillGrantA grant, Unit unit, string skillName)
        {
            SkillSO skill = FindSkill(grant, unit, skillName, out _);
            return skill != null && !string.IsNullOrEmpty(skill.SkillName) ? skill.SkillName : skillName;
        }

        /// <summary>직업의 스킬 5개를 화면 순서로 반환한다. 풀에 없는 칸은 Exists가 false다.</summary>
        public static List<SkillEntryData> BuildPoolEntries(RandomSkillGrantA grant, Unit unit)
        {
            var result = new List<SkillEntryData>();
            List<SkillSO> pool = unit != null ? grant.GetAllSkills(unit.UnitClass) : null;
            List<string> equippedNames = EquipmentService.GetEquippedSkillNames(unit);

            foreach (int index in DisplayOrder)
            {
                SkillTier tier = GetTierByPoolIndex(index);
                SkillSO skill = pool != null && index < pool.Count ? pool[index] : null;
                if (skill == null || IsRepeatedInTier(pool, index))
                {
                    result.Add(new SkillEntryData(null, tier, 0, false, false, false));
                    continue;
                }

                // 같은 스킬이 다른 티어에도 들어 있으면, 성급이 모자란 칸까지 열려 보이지 않게 한다.
                bool reached = unit.Tier >= GetRequiredStar(tier);
                bool usable = reached || pool.IndexOf(skill) == index;
                int level = EquipmentService.GetOwnedSkillLevel(unit, skill.name);
                bool equipped = usable && equippedNames.Contains(skill.name);
                bool owned = equipped || (usable && level > 0);
                result.Add(new SkillEntryData(skill, tier, level > 0 ? level : 1, owned, equipped, reached));
            }

            return result;
        }

        /// <summary>티어 2, 티어 3, 궁극기 칸마다 장착 목록의 몇 번째 스킬인지 (없으면 -1). 장착 순서와 상관없다.</summary>
        public static int[] GetEquippedIndexByTier(RandomSkillGrantA grant, Unit unit)
        {
            SkillTier[] tiers = { SkillTier.Tier2, SkillTier.Tier3, SkillTier.Ultimate };
            int[] result = { -1, -1, -1 };
            if (grant == null || unit?.EquippedSkills == null) return result;

            List<SkillSO> pool = grant.GetAllSkills(unit.UnitClass);
            for (int slot = 0; slot < tiers.Length; slot++)
            {
                for (int i = 0; i < unit.EquippedSkills.Count && result[slot] < 0; i++)
                {
                    if (System.Array.IndexOf(result, i) >= 0) continue; // 두 티어에 같이 든 스킬은 한 칸에만
                    string name = unit.EquippedSkills[i]?.skillName;
                    for (int p = 0; p < pool.Count; p++)
                        if (pool[p] != null && pool[p].name == name && GetTierByPoolIndex(p) == tiers[slot])
                            result[slot] = i;
                }
            }

            return result;
        }

        private static bool IsRepeatedInTier(List<SkillSO> pool, int index)
        {
            int first = pool.IndexOf(pool[index]);
            return first < index && GetTierByPoolIndex(first) == GetTierByPoolIndex(index);
        }
    }
}
