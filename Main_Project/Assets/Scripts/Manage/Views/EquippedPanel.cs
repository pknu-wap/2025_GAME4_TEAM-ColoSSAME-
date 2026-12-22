using System.Collections.Generic;
using BattleK.Scripts.AI.Skill.Base;
using BattleK.Scripts.Data.Stat;
using BattleK.UI.Book;
using Colosseum.Character;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TeamManage
{
    /// <summary>
    /// 고른 용병의 정보와 장착 중인 스킬·아이템. 메인 오른쪽과 스킬·아이템 화면 왼쪽에서 같이 쓴다.
    /// </summary>
    public class EquippedPanel : MonoBehaviour
    {
        [SerializeField] private CharacterDetail unitPanel;
        [SerializeField] private EquipSlotView[] skillSlots;
        [SerializeField] private EquipSlotView itemSlot;
        [SerializeField] private TMP_Text skillCountText;
        [SerializeField] private ItemDatabase itemDatabase;
        [Tooltip("스킬에 아이콘이 없을 때 쓰는 그림: 티어 3, 티어 2, 궁극기 순서")]
        [SerializeField] private Sprite[] tierIcons;

        [Tooltip("켜면 칸을 눌렀을 때 해제하지 않고 스킬·아이템 화면을 연다 (메인)")]
        [SerializeField] private bool slotsOpenPage;

        [Header("선택 사항 (비워두면 표시하지 않음)")]
        [Tooltip("직업 이름")]
        [SerializeField] private TMP_Text classText;
        [Tooltip("Lv.n / 최고 레벨")]
        [SerializeField] private TMP_Text levelLimitText;
        [SerializeField] private GameObject unitRoot;
        [Tooltip("보유한 용병이 없을 때")]
        [SerializeField] private GameObject emptyRoot;

        [Header("용병 바꾸기 (선택 사항)")]
        [SerializeField] private Button prevButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private TMP_Text indexText;

        private TeamManageController controller;

        private void Awake()
        {
            if (prevButton != null) prevButton.onClick.AddListener(() => controller?.StepUnit(-1));
            if (nextButton != null) nextButton.onClick.AddListener(() => controller?.StepUnit(1));

            foreach (EquipSlotView slot in skillSlots) slot.Clicked += HandleSkillClicked;
            itemSlot.Clicked += HandleItemClicked;
        }

        private void OnDestroy()
        {
            foreach (EquipSlotView slot in skillSlots)
                if (slot != null) slot.Clicked -= HandleSkillClicked;
            if (itemSlot != null) itemSlot.Clicked -= HandleItemClicked;
        }

        public void Show(TeamManageController owner, Unit unit)
        {
            controller = owner;
            if (unitRoot != null) unitRoot.SetActive(unit != null);
            if (emptyRoot != null) emptyRoot.SetActive(unit == null);

            unitPanel.CoroutineHost = owner;
            if (unit == null)
            {
                unitPanel.Clear();
                foreach (EquipSlotView slot in skillSlots) slot.Clear();
                itemSlot.Clear();
                return;
            }

            unitPanel.ShowCharacter(unit);
            if (classText != null)
            {
                CharacterData data = CharacterInfoProvider.GetCharacterData(unit.Id);
                classText.text = data != null ? Loc.GetOr("bar_class_" + (int)data.Class, string.Empty) : string.Empty;
            }
            if (levelLimitText != null)
                levelLimitText.text = $"Lv.{unit.Level} <color=#5E5044>/ {UnitCostCalculator.GetMaxLevelByRarity(unit.Tier)}</color>";

            RefreshSkills(unit);
            RefreshItem(unit);
            RefreshStepper();
        }

        private void RefreshSkills(Unit unit)
        {
            List<string> names = EquipmentService.GetEquippedSkillNames(unit);
            for (int i = 0; i < skillSlots.Length; i++)
            {
                if (i >= names.Count)
                {
                    skillSlots[i].Clear();
                    continue;
                }

                SkillSO skill = SkillCatalog.FindSkill(controller.SkillGrant, unit, names[i], out SkillTier tier);
                Sprite icon = skill != null && skill.Icon != null ? skill.Icon : GetTierIcon(tier);
                int level = Mathf.Max(1, EquipmentService.GetOwnedSkillLevel(unit, names[i]));
                skillSlots[i].SetContent(icon, SkillCatalog.GetTierLabel(tier), $"Lv.{level}", names[i]);
            }

            if (skillCountText != null)
                skillCountText.text = Loc.Get("manage_skill_count", Mathf.Min(names.Count, skillSlots.Length), EquipmentService.MaxSkillSlots);
        }

        private void RefreshItem(Unit unit)
        {
            ItemData item = unit.equippedItemId != EquipmentService.NoItem && itemDatabase != null
                ? itemDatabase.GetById(unit.equippedItemId)
                : null;

            if (item != null) itemSlot.SetContent(item.icon, Loc.ItemName(item), null, item.id.ToString());
            else itemSlot.Clear();
        }

        private void RefreshStepper()
        {
            int count = controller.UnitCount;
            if (indexText != null) indexText.text = $"{controller.SelectedIndex + 1} / {count}";
            if (prevButton != null) prevButton.interactable = count > 1;
            if (nextButton != null) nextButton.interactable = count > 1;
        }

        private Sprite GetTierIcon(SkillTier tier)
        {
            int index = (int)tier;
            return tierIcons != null && index < tierIcons.Length ? tierIcons[index] : null;
        }

        private void HandleSkillClicked(EquipSlotView slot)
        {
            Unit unit = controller != null ? controller.SelectedUnit : null;
            if (unit == null) return;

            if (slotsOpenPage || slot.IsEmpty)
            {
                controller.OpenPage(BookPageId.TeamSkill);
                return;
            }

            string skillName = SkillCatalog.GetDisplayName(controller.SkillGrant, unit, slot.Key);
            controller.CommitEquipment(unit, EquipmentService.UnequipSkill(unit, slot.Key), skillName);
        }

        private void HandleItemClicked(EquipSlotView slot)
        {
            Unit unit = controller != null ? controller.SelectedUnit : null;
            if (unit == null) return;

            if (slotsOpenPage || slot.IsEmpty)
            {
                controller.OpenPage(BookPageId.TeamItem);
                return;
            }

            string itemName = Loc.ItemName(itemDatabase.GetById(unit.equippedItemId));
            controller.CommitEquipment(unit, EquipmentService.UnequipItem(unit), itemName);
        }
    }
}
