using BattleK.Scripts.Data.ClassInfo;
using BattleK.Scripts.Data.Stat;
using BattleK.Scripts.Manager;

namespace Colosseum.Character
{
    /// <summary>
    /// 시설 화면(훈련소·치유소·주점)에 보여 주는 능력치. 전투와 같은 StatCalculator로 계산한다.
    /// </summary>
    public readonly struct BattleStats
    {
        public readonly int Attack, Defense, Hp, Agility;

        private BattleStats(int attack, int defense, int hp, int agility)
        {
            Attack = attack;
            Defense = defense;
            Hp = hp;
            Agility = agility;
        }

        /// <summary>level을 넣으면 그 레벨이 되었을 때의 능력치</summary>
        public static bool TryGet(CharacterData data, Unit unit, StatCorrectionTable statTable, ClassBaseStatTable classTable,
            out BattleStats stats, int level = 0)
        {
            stats = default;
            if (data == null || unit == null || statTable == null) return false;

            UnitBaseStat baseStat = UnitBaseStat.FromFamilyAndSave(data, unit);
            if (level > 0) baseStat.Level = level;
            // 이동·공격 속도는 쓰지 않는다. 데이터의 직업 번호가 표에 없으면 경고가 나므로 표에 있는 직업으로 맞춰 계산한다.
            baseStat.UnitClass = UnitClass.Gladiator;
            FinalStat final = StatCalculator.Calculate(baseStat, statTable, classTable);
            stats = new BattleStats(final.AttackDamage, final.Defense, final.MaxHp, baseStat.BaseAgi);
            return true;
        }
    }
}
