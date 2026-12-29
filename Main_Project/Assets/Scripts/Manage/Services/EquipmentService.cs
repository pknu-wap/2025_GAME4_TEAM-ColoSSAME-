using System;
using System.Collections.Generic;
using BattleK.Scripts.Data.Stat;

namespace TeamManage
{
    public enum EquipResult
    {
        Equipped,
        Unequipped,
        InvalidTarget,
        NotOwned,
        NoFreeSlot,
        ItemUnavailable
    }

    public readonly struct ItemEntryData
    {
        public readonly ItemData Item;
        public readonly int OwnedCount;
        public readonly int AvailableCount;
        public readonly bool EquippedByCurrentUnit;

        public bool Selectable => EquippedByCurrentUnit || AvailableCount > 0;

        public ItemEntryData(ItemData item, int ownedCount, int availableCount, bool equippedByCurrentUnit)
        {
            Item = item;
            OwnedCount = ownedCount;
            AvailableCount = availableCount;
            EquippedByCurrentUnit = equippedByCurrentUnit;
        }
    }

    public static class EquipmentService
    {
        public const int MaxSkillSlots = 3;

        public const int NoItem = Unit.NoEquippedItemId;


        public static List<string> GetEquippedSkillNames(Unit unit)
        {
            var result = new List<string>();
            if (unit?.EquippedSkills == null) return result;

            foreach (UnitSkill skill in unit.EquippedSkills)
            {
                if (skill != null && !string.IsNullOrEmpty(skill.skillName))
                    result.Add(skill.skillName);
            }

            return result;
        }

        public static EquipResult ToggleSkill(Unit unit, string skillName)
        {
            if (unit == null || string.IsNullOrEmpty(skillName)) return EquipResult.InvalidTarget;

            NormalizeEquippedSkills(unit);

            int equippedIndex = unit.EquippedSkills.FindIndex(s => s.skillName == skillName);
            if (equippedIndex >= 0)
            {
                unit.EquippedSkills.RemoveAt(equippedIndex);
                return EquipResult.Unequipped;
            }

            UnitSkill owned = FindOwnedSkill(unit, skillName);
            if (owned == null) return EquipResult.NotOwned;

            if (unit.EquippedSkills.Count >= MaxSkillSlots) return EquipResult.NoFreeSlot;

            unit.EquippedSkills.Add(new UnitSkill(skillName, owned.level));
            return EquipResult.Equipped;
        }

        public static EquipResult UnequipSkill(Unit unit, string skillName)
        {
            if (unit == null || string.IsNullOrEmpty(skillName)) return EquipResult.InvalidTarget;

            NormalizeEquippedSkills(unit);
            int removed = unit.EquippedSkills.RemoveAll(s => s.skillName == skillName);
            return removed > 0 ? EquipResult.Unequipped : EquipResult.InvalidTarget;
        }

        private static void NormalizeEquippedSkills(Unit unit)
        {
            unit.EquippedSkills ??= new List<UnitSkill>();
            var seen = new HashSet<string>(); // 예전 저장에 남은 중복 장착도 하나만 남긴다
            unit.EquippedSkills.RemoveAll(s => s == null || string.IsNullOrEmpty(s.skillName) || !seen.Add(s.skillName));
        }

        /// <summary>훈련소에서 고른 스킬을 그 티어 칸에 장착한다. slot은 0 = 티어 2, 1 = 티어 3, 2 = 궁극기</summary>
        public static void EquipSkillInTier(RandomSkillGrantA grant, Unit unit, int slot, string skillName)
        {
            NormalizeEquippedSkills(unit);
            var picked = new UnitSkill(skillName, GetOrAddOwnedSkill(unit, skillName).level);
            List<UnitSkill> equipped = unit.EquippedSkills;

            int[] shown = SkillCatalog.GetEquippedIndexByTier(grant, unit);
            int target = shown[slot];
            if (target < 0 && equipped.Count >= MaxSkillSlots)
                target = equipped.FindLastIndex(s => Array.IndexOf(shown, equipped.IndexOf(s)) < 0);

            int already = equipped.FindIndex(s => s.skillName == skillName);
            if (already >= 0)
            {
                // 이미 장착한 스킬이면 순서만 바꿔 훈련소 칸에 보이게 한다
                if (target >= 0) (equipped[target], equipped[already]) = (equipped[already], equipped[target]);
            }
            else if (target >= 0) equipped[target] = picked;
            else equipped.Add(picked);
        }

        /// <summary>보유한 스킬을 찾고, 없으면 레벨 1로 추가한다 (주점에서 온 용병은 보유 목록이 비어 있다)</summary>
        public static UnitSkill GetOrAddOwnedSkill(Unit unit, string skillName)
        {
            UnitSkill owned = FindOwnedSkill(unit, skillName);
            if (owned != null) return owned;

            owned = new UnitSkill(skillName, 1);
            unit.OwnedSkills ??= new List<UnitSkill>();
            unit.OwnedSkills.Add(owned);
            return owned;
        }

        /// <summary>보유한 스킬의 레벨 (없으면 0)</summary>
        public static int GetOwnedSkillLevel(Unit unit, string skillName)
        {
            UnitSkill owned = FindOwnedSkill(unit, skillName);
            return owned != null ? owned.level : 0;
        }

        private static UnitSkill FindOwnedSkill(Unit unit, string skillName)
        {
            if (unit.OwnedSkills == null) return null;

            foreach (UnitSkill skill in unit.OwnedSkills)
            {
                if (skill != null && skill.skillName == skillName) return skill;
            }

            return null;
        }


        private static int GetOwnedCount(User user, int itemId)
        {
            if (user?.inventory == null) return 0;
            return user.inventory.TryGetValue(itemId.ToString(), out int count) ? count : 0;
        }

        private static int GetEquippedCount(User user, int itemId)
        {
            if (user?.myUnits == null) return 0;

            int count = 0;
            foreach (Unit unit in user.myUnits)
            {
                if (unit != null && unit.equippedItemId == itemId) count++;
            }

            return count;
        }

        public static EquipResult ToggleItem(User user, Unit unit, int itemId)
        {
            if (user == null || unit == null) return EquipResult.InvalidTarget;

            if (unit.equippedItemId == itemId)
            {
                unit.equippedItemId = NoItem;
                return EquipResult.Unequipped;
            }

            int ownedCount = GetOwnedCount(user, itemId);
            if (ownedCount <= 0) return EquipResult.NotOwned;
            if (ownedCount <= GetEquippedCount(user, itemId)) return EquipResult.ItemUnavailable;

            unit.equippedItemId = itemId;
            return EquipResult.Equipped;
        }

        /// <summary>전투가 끝난 뒤 출전한 용병의 1회용 아이템을 1개 쓰고 장착을 푼다. 바뀐 것이 있으면 true</summary>
        public static bool ConsumeBattleItems(User user, ICollection<string> unitIds, ItemDatabase itemDatabase)
        {
            bool changed = false;
            foreach (Unit unit in user.myUnits)
            {
                if (unit.equippedItemId == NoItem || !unitIds.Contains(unit.Id)) continue;

                ItemData item = itemDatabase.GetById(unit.equippedItemId);
                if (item == null || !item.ShouldConsumeAfterBattle()) continue;

                string key = item.id.ToString();
                int left = GetOwnedCount(user, item.id) - 1;
                if (left > 0) user.inventory[key] = left;
                else user.inventory.Remove(key);

                unit.equippedItemId = NoItem;
                changed = true;
            }

            return changed;
        }

        public static EquipResult UnequipItem(Unit unit)
        {
            if (unit == null || unit.equippedItemId == NoItem) return EquipResult.InvalidTarget;

            unit.equippedItemId = NoItem;
            return EquipResult.Unequipped;
        }

        public static List<ItemEntryData> BuildItemEntries(
            User user,
            Unit selectedUnit,
            ItemDatabase itemDatabase,
            List<ItemCategory> categories)
        {
            var result = new List<ItemEntryData>();
            if (user?.inventory == null || itemDatabase == null) return result;

            bool filterByCategory = categories != null && categories.Count > 0;
            Dictionary<int, int> equippedCounts = null;

            foreach (KeyValuePair<string, int> pair in user.inventory)
            {
                if (pair.Value <= 0) continue;
                if (!int.TryParse(pair.Key, out int itemId)) continue;

                ItemData item = itemDatabase.GetById(itemId);
                if (item == null) continue;
                if (filterByCategory && !categories.Contains(item.category)) continue;

                equippedCounts ??= BuildEquippedCounts(user);
                equippedCounts.TryGetValue(itemId, out int equippedCount);
                int availableCount = Math.Max(0, GetOwnedCount(user, itemId) - equippedCount);
                bool equippedByCurrent = selectedUnit != null && selectedUnit.equippedItemId == itemId;
                result.Add(new ItemEntryData(item, pair.Value, availableCount, equippedByCurrent));
            }

            result.Sort((a, b) => a.Item.id.CompareTo(b.Item.id));
            return result;
        }

        private static Dictionary<int, int> BuildEquippedCounts(User user)
        {
            var counts = new Dictionary<int, int>();
            if (user.myUnits == null) return counts;

            foreach (Unit unit in user.myUnits)
            {
                if (unit == null) continue;

                int itemId = unit.equippedItemId;
                counts.TryGetValue(itemId, out int count);
                counts[itemId] = count + 1;
            }

            return counts;
        }
    }
}
