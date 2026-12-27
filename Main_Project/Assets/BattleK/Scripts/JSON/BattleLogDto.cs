using System;
using System.Collections.Generic;

namespace BattleK.Scripts.JSON
{
    [Serializable]
    public class DamageBreakdownDto
    {
        public long total;
        public long normalAttack;
        public long skill;
        public long item;
        public long other;
    }

    [Serializable]
    public class HealBreakdownDto
    {
        public long total;
        public long skill;
        public long item;
        public long other;
    }

    [Serializable]
    public class UnitBattleLogDto
    {
        public string name;
        public string unitClass;
        public string team;
        public int kills;
        public DamageBreakdownDto damageDealt;
        public DamageBreakdownDto damageTaken;
        public HealBreakdownDto heal;
    }

    [Serializable]
    public class BattleLogDto
    {
        public string timestamp;
        public string result;
        public float durationSeconds;
        public List<UnitBattleLogDto> units = new();
    }
}