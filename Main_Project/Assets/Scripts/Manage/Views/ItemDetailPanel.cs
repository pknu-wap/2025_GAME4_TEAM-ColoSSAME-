using System;
using System.Collections.Generic;
using BattleK.Scripts.Data.Stat;
using Colosseum.Character;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TeamManage
{
    /// <summary>아이템 칸을 꾹 누르면 나오는 상세 설명 (오른쪽 페이지)</summary>
    public class ItemDetailPanel : MonoBehaviour
    {
        [SerializeField] private Image iconImage;
        [SerializeField] private TMP_Text nameText;
        [Tooltip("사용 가능 n / 보유 n")]
        [SerializeField] private TMP_Text countText;
        [SerializeField] private TMP_Text categoryText;
        [SerializeField] private TMP_Text useText;
        [SerializeField] private TMP_Text effectText;
        [Tooltip("바뀌는 내용 (지금 → 이 아이템)")]
        [SerializeField] private TMP_Text changeText;
        [Tooltip("목록에서 몇 번째인지")]
        [SerializeField] private TMP_Text indexText;

        [Header("버튼")]
        [SerializeField] private Button listButton;
        [SerializeField] private Button prevButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private Button equipButton;
        [SerializeField] private TMP_Text equipLabel;

        [SerializeField] private ItemDatabase itemDatabase;

        private const string WinHex = "#2E5E22";

        public event Action ListRequested;
        public event Action<int> StepRequested;
        public event Action EquipRequested;

        private void Awake()
        {
            listButton.onClick.AddListener(() => ListRequested?.Invoke());
            prevButton.onClick.AddListener(() => StepRequested?.Invoke(-1));
            nextButton.onClick.AddListener(() => StepRequested?.Invoke(1));
            equipButton.onClick.AddListener(() => EquipRequested?.Invoke());
        }

        public void Show(Unit unit, ItemEntryData data, int index, int count)
        {
            ItemData item = data.Item;
            StorageBookView.SetIcon(iconImage, item.icon);
            nameText.text = Loc.ItemName(item);
            countText.text = Loc.Get("manage_detail_count", data.AvailableCount, data.OwnedCount);
            countText.color = data.Selectable ? CharacterBookFormat.Ink2 : CharacterBookFormat.Lose;
            categoryText.text = Loc.Get(StorageBookView.CategoryKey(item.category));
            useText.text = Loc.Get(StorageBookView.UseKey(item));
            effectText.text = Loc.ItemDescription(item);
            indexText.text = $"{index + 1} / {count}";
            prevButton.interactable = nextButton.interactable = count > 1;

            ItemData current = unit.equippedItemId != EquipmentService.NoItem ? itemDatabase.GetById(unit.equippedItemId) : null;
            changeText.text = GetChangeLine(data, current);
            changeText.color = data.Selectable ? CharacterBookFormat.Ink : CharacterBookFormat.Lose;
            equipLabel.text = Loc.Get(GetActionKey(data, current));
            equipButton.interactable = data.Selectable;
        }

        private static string GetChangeLine(ItemEntryData data, ItemData current)
        {
            if (data.EquippedByCurrentUnit) return Loc.Get("manage_detail_now");
            if (!data.Selectable) return Loc.Get("manage_detail_used_by", GetWearerNames(data.Item.id));

            string from = current != null ? Loc.ItemName(current) : Loc.Get("manage_detail_none");
            return $"{from} → <color={WinHex}>{Loc.ItemName(data.Item)}</color>";
        }

        private static string GetActionKey(ItemEntryData data, ItemData current)
        {
            if (data.EquippedByCurrentUnit) return "manage_act_remove";
            if (!data.Selectable) return "manage_act_busy";
            return current != null ? "manage_act_swap" : "manage_act_equip";
        }

        private static string GetWearerNames(int itemId)
        {
            var names = new List<string>();
            foreach (Unit unit in UserManager.Instance.user.myUnits)
                if (unit != null && unit.equippedItemId == itemId) names.Add(Loc.UnitName(unit.Id, unit.UnitName));
            return string.Join(", ", names);
        }
    }
}
