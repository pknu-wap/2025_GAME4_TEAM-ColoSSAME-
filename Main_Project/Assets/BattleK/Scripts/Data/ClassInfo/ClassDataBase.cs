using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BattleK.Scripts.AI.Skill.Base;
using BattleK.Scripts.Data.Stat;
using Skill;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.Serialization;

namespace BattleK.Scripts.Data.ClassInfo
{
    [System.Serializable]
    public class UnitRuntimeStat
    {
        public string Name;
        public Sprite CharacterImage;

        [Header("부상")]
        public InjuryStatus InjuryLevel;
    
        [Header("클래스")]
        public UnitClass UnitClass;
        public bool IsRanged;

        [Header("시야 범위")]
        public float SightRange;
    
        [Header("스킬")]
        [FormerlySerializedAs("Skills")]
        public List<ClassSkillPoolSO.SkillRef> EquippedSkills = new();
        public ClassSkillPoolSO SkillPoolSo;
        
        [Header("아이템")]
        public ItemData Item;
    
        [Header("능력치")]
        public int MaxHP;
        public int CurrentHP;
        public int AttackDamage;
        public int SkillPoint;
        public float AttackSpeed;
        public float AttackRange;
        public float AttackDelay;
        public int Defense;
        public float MoveSpeed;
        public float EvasionRate;

        // 스킬 풀의 AssetReference는 모든 용병이 함께 쓰므로, 불러온 핸들은 용병마다 따로 보관한다.
        private readonly List<AsyncOperationHandle<SkillSO>> _skillHandles = new();
        
        public void LoadEquipped(List<UnitSkill> savedSkills)
        {
            if (SkillPoolSo == null || SkillPoolSo.skills.Count == 0)
            {
                EquippedSkills = new List<ClassSkillPoolSO.SkillRef>();
                return;
            }

            var savedNames = new HashSet<string>((savedSkills ?? Enumerable.Empty<UnitSkill>())
                .Where(u => u != null).Select(u => u.skillName));
            EquippedSkills = SkillPoolSo.skills
                .Where(s => s != null && (
                    (!string.IsNullOrEmpty(s.skillName) && savedNames.Contains(s.skillName)) ||
                    (!string.IsNullOrEmpty(s.assetName) && savedNames.Contains(s.assetName))))
                .ToList();
        }
        
        public async Task<List<SkillSO>> ResolveEquippedSkillsAsync()
        {
            ReleaseEquippedSkills();
            var result = new List<SkillSO>();
            if (EquippedSkills == null || EquippedSkills.Count == 0) return result;

            foreach (var skillRef in EquippedSkills)
            {
                if (skillRef?.asset == null || !skillRef.asset.RuntimeKeyIsValid()) continue;

                // skillRef.asset.LoadAssetAsync()는 해제 전까지 한 번만 부를 수 있어, 같은 스킬을 둘이 쓰면 실패한다.
                var handle = Addressables.LoadAssetAsync<SkillSO>(skillRef.asset.RuntimeKey);
                _skillHandles.Add(handle);
                var skill = await handle.Task;
                if (skill != null)
                {
                    result.Add(skill);
                }
                else
                {
                    Debug.LogWarning($"[UnitRuntimeStat] 스킬 로드 실패: {skillRef.skillName}");
                }
            }

            return result;
        }
        
        public void ReleaseEquippedSkills()
        {
            foreach (var handle in _skillHandles)
            {
                if (handle.IsValid()) Addressables.Release(handle);
            }
            _skillHandles.Clear();
        }
        
        public void SaveTo(Unit unit)
        {
            unit.currentInjury = InjuryLevel;
            unit.equippedItemId = Item != null ? Item.id : -1;
            unit.EquippedSkills = EquippedSkills?.Where(s => s != null)
                .Select(s => new UnitSkill(!string.IsNullOrEmpty(s.assetName) ? s.assetName : s.skillName, 1))
                .ToList() ?? new List<UnitSkill>();
        }

        public void LoadFrom(Unit unit, ItemDatabase itemDb)
        {
            if (unit == null) return;
            InjuryLevel = unit.currentInjury;
            Item = itemDb?.GetById(unit.equippedItemId);
            LoadEquipped(unit.EquippedSkills);
        }
    }
}