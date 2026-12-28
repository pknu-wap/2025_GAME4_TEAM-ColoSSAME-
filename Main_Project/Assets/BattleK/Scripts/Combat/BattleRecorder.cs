using System.Collections.Generic;
using BattleK.Scripts.AI;
using BattleK.Scripts.Combat.Damage;
using UnityEngine;

namespace BattleK.Scripts.Combat
{
    public class UnitBattleRecord
    {
        public string Name;
        public string UnitClass;
        public int Layer;
        public int Kills;
        
        public long DamageDealt;
        public long DamageTaken;
        public long NormalDealt, SkillDealt, ItemDealt, OtherDealt;
        public long NormalTaken, SkillTaken, ItemTaken, OtherTaken;
        
        public long HealDone;
        public long SkillHeal, ItemHeal, OtherHeal;
    }
    
    public static class DamageGroups
    {
        public const string NormalAttack = "NormalAttack";
        public const string Skill = "Skill";
        public const string Item = "Item";
    }
    
    public class BattleRecorder
    {
        private readonly Dictionary<StaticAICore, UnitBattleRecord> _records = new();
        public IReadOnlyDictionary<StaticAICore, UnitBattleRecord> Records => _records;
        public BattleRecorder(CombatEvents events)
        {
            events.Damaged += OnDamaged;
        }
        
        private float _battleStartTime = -1f;

        public void MarkBattleStart()
        {
            if (_battleStartTime < 0f) _battleStartTime = Time.time;
        }

        public float ElapsedSeconds => _battleStartTime < 0f ? 0f : Time.time - _battleStartTime;

        private void OnDamaged(DamageResult result)
        {
            if (result.Evaded || result.Blocked) return;
            if (!result.Target) return;

            var amount = result.AppliedDamage;
            var group = result.Request.Profile.Group;

            var target = GetOrCreate(result.Target);
            target.DamageTaken += amount;
            switch (group)
            {
                case DamageGroups.NormalAttack: target.NormalTaken += amount; break;
                case DamageGroups.Skill:        target.SkillTaken  += amount; break;
                case DamageGroups.Item:         target.ItemTaken   += amount; break;
                default:                        target.OtherTaken  += amount; break;
            }

            if (!result.Attacker) return;
            var attacker = GetOrCreate(result.Attacker);
            attacker.DamageDealt += amount;
            switch (group)
            {
                case DamageGroups.NormalAttack: attacker.NormalDealt += amount; break;
                case DamageGroups.Skill:        attacker.SkillDealt  += amount; break;
                case DamageGroups.Item:         attacker.ItemDealt   += amount; break;
                default:                        attacker.OtherDealt  += amount; break;
            }
            if (result.Killed) attacker.Kills++;
        }
        
        public void RecordHeal(StaticAICore healer, StaticAICore target, int effective, IDamageSourceProfile profile = null)
        {
            if (effective <= 0) return;
            var owner = healer ? healer : target;
            if (!owner) return;

            var rec = GetOrCreate(owner);
            rec.HealDone += effective;
            switch (profile?.Group)
            {
                case DamageGroups.Skill: rec.SkillHeal += effective; break;
                case DamageGroups.Item:  rec.ItemHeal  += effective; break;
                default:                 rec.OtherHeal += effective; break;
            }
        }

        public long GetDealt(StaticAICore unit) => _records.TryGetValue(unit, out var r) ? r.DamageDealt : 0;
        public long GetTaken(StaticAICore unit) => _records.TryGetValue(unit, out var r) ? r.DamageTaken : 0;

        public void ResetUnit(StaticAICore unit) => _records.Remove(unit);
        public void Clear()
        {
            _records.Clear();
            _battleStartTime = -1f;
        }

        private UnitBattleRecord GetOrCreate(StaticAICore unit)
        {
            if (_records.TryGetValue(unit, out var record)) return record;
            record = new UnitBattleRecord
            {
                Name = unit.name,
                UnitClass = unit.runtimeStat != null ? unit.runtimeStat.UnitClass.ToString() : "Unknown",
                Layer = unit.gameObject.layer
            };
            _records[unit] = record;
            return record;
        }
    }
}