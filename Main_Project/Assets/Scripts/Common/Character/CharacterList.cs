using System;
using System.Collections.Generic;
using BattleK.Scripts.Data;
using BattleK.Scripts.Data.Stat;
using BattleK.Scripts.Manager;
using UnityEngine;

namespace Colosseum.Character
{
    public enum CharacterSortMode
    {
        Default,
        InjurySeverity,
        Rarity,
        Level
    }

    public class CharacterList : MonoBehaviour
    {
        [SerializeField] private List<CharacterItem> characterSlots;

        public MonoBehaviour CoroutineHost { get; set; }

        private readonly AddressableAssetLoader<Sprite> _portraitLoader = new();
        private readonly List<(Unit Unit, CharacterData Data)> _ownedUnits = new();

        private string _selectedUnitId;
        private CharacterSortMode _sortMode = CharacterSortMode.Default;
        private bool _sortDescending = true;

        public event Action<Unit> OnCharacterSelected;
        public event Action SortChanged;

        public CharacterSortMode SortMode => _sortMode;
        public bool SortDescending => _sortDescending;

        /// <summary>마지막 Refresh 때 모은 현재 가문 용병 (정렬된 순서)</summary>
        public IEnumerable<Unit> OwnedUnits
        {
            get
            {
                foreach ((Unit unit, CharacterData _) in _ownedUnits) yield return unit;
            }
        }

        private void OnDestroy()
        {
            _portraitLoader.ReleaseAll();
        }

        public void Refresh()
        {
            CollectOwnedUnitsInCurrentFamily();

            int slotIndex = 0;
            for (int i = 0; i < _ownedUnits.Count; i++)
            {
                if (slotIndex >= characterSlots.Count)
                {
                    Debug.LogWarning("[CharacterList] 슬롯 개수가 부족합니다. 인스펙터에서 슬롯을 추가하세요.");
                    break;
                }

                (Unit unit, CharacterData data) = _ownedUnits[i];
                characterSlots[slotIndex].SetData(unit, data, _portraitLoader, CoroutineHost, HandleSlotSelected);
                characterSlots[slotIndex].SetSelected(unit.Id == _selectedUnitId);
                slotIndex++;
            }

            for (int i = slotIndex; i < characterSlots.Count; i++)
            {
                characterSlots[i].Hide();
            }
        }

        private void RefreshHighlightOnly()
        {
            foreach (CharacterItem slot in characterSlots)
            {
                if (slot.gameObject.activeSelf)
                {
                    slot.SetSelected(slot.UnitId == _selectedUnitId);
                }
            }
        }

        public void ClearSelection()
        {
            _selectedUnitId = null;
            RefreshHighlightOnly();
        }

        public void SortByDefault() => SetSortMode(CharacterSortMode.Default);
        public void SortByInjurySeverity() => SetSortMode(CharacterSortMode.InjurySeverity);
        public void SortByRarity() => SetSortMode(CharacterSortMode.Rarity);
        public void SortByLevel() => SetSortMode(CharacterSortMode.Level);

        private void SetSortMode(CharacterSortMode mode)
        {
            switch (mode == _sortMode, mode)
            {
                case (true, CharacterSortMode.Default):
                    return;
                case (true, _):
                    _sortDescending = !_sortDescending;
                    break;
                default:
                    _sortMode = mode;
                    _sortDescending = true;
                    break;
            }

            Refresh();
            SortChanged?.Invoke();
        }

        public void Select(Unit unit)
        {
            if (unit == null) return;
            HandleSlotSelected(unit);
        }

        public Unit GetFirstUnit() => _ownedUnits.Count > 0 ? _ownedUnits[0].Unit : null;

        private void HandleSlotSelected(Unit unit)
        {
            _selectedUnitId = unit.Id;
            RefreshHighlightOnly();
            OnCharacterSelected?.Invoke(unit);
        }
        private void CollectOwnedUnitsInCurrentFamily()
        {
            _ownedUnits.Clear();

            string currentFamilyId = FamilyUtility.GetCurrentFamilyId();

            List<Unit> myUnits = UserManager.Instance.user.myUnits;
            if (myUnits == null)
            {
                return;
            }

            foreach (Unit unit in myUnits)
            {
                CharacterData data = CharacterInfoProvider.GetCharacterData(unit.Id);
                if (data != null && data.Family_ID == currentFamilyId)
                {
                    _ownedUnits.Add((unit, data));
                }
            }

            SortOwnedUnits();
        }

        private void SortOwnedUnits()
        {
            if (_sortMode == CharacterSortMode.Default)
            {
                return;
            }

            Comparison<(Unit Unit, CharacterData Data)> comparer = GetComparer();
            _ownedUnits.Sort(_sortDescending ? comparer : (a, b) => comparer(b, a));
        }

        private Comparison<(Unit Unit, CharacterData Data)> GetComparer() => _sortMode switch
        {
            CharacterSortMode.Rarity => CompareByRarity,
            CharacterSortMode.Level => CompareByLevel,
            _ => CompareByInjurySeverity
        };

        private static int CompareByInjurySeverity((Unit Unit, CharacterData Data) a, (Unit Unit, CharacterData Data) b)
        {
            int result = ((int)b.Unit.currentInjury).CompareTo((int)a.Unit.currentInjury);
            if (result != 0) return result;

            result = b.Unit.Tier.CompareTo(a.Unit.Tier);
            return result != 0 ? result : b.Unit.Level.CompareTo(a.Unit.Level);
        }

        private static int CompareByRarity((Unit Unit, CharacterData Data) a, (Unit Unit, CharacterData Data) b)
        {
            int result = b.Unit.Tier.CompareTo(a.Unit.Tier);
            if (result != 0) return result;

            result = ((int)b.Unit.currentInjury).CompareTo((int)a.Unit.currentInjury);
            return result != 0 ? result : b.Unit.Level.CompareTo(a.Unit.Level);
        }

        private static int CompareByLevel((Unit Unit, CharacterData Data) a, (Unit Unit, CharacterData Data) b)
        {
            int result = b.Unit.Level.CompareTo(a.Unit.Level);
            if (result != 0) return result;

            result = ((int)b.Unit.currentInjury).CompareTo((int)a.Unit.currentInjury);
            return result != 0 ? result : b.Unit.Tier.CompareTo(a.Unit.Tier);
        }
    }
}
