using UnityEngine;

namespace BattleK.Scripts.AI.Skill.Base
{
    public class RuntimeSkill
    {
        public SkillSO Data;
        public float LastUsedTime = -999f;
        private float _readySince = -1f;

        public RuntimeSkill(SkillSO data) => Data = data;

        public bool IsReady => Time.time >= LastUsedTime + Data.Cooldown;

        public float HoldDuration
        {
            get
            {
                if (!IsReady)
                {
                    _readySince = -1f;
                    return 0f;
                }
                if (_readySince < 0f) _readySince = Time.time;
                return Time.time - _readySince;
            }
        }

        public void ResetCooldown()
        {
            LastUsedTime = Time.time;
            _readySince = -1f;
        }
    }
}