using System.Collections.Generic;
using BattleK.Scripts.AI.Skill.Base;
using BattleK.Scripts.Data.Stat;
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

        [Header("선택 사항 (비워두면 표시하지 않음)")]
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
            if (levelLimitText != null)
                levelLimitText.text = $"Lv.{unit.Level} <color=#6E6052>/ {UnitCostCalculator.GetMaxLevelByRarity(unit.Tier)}</color>";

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
            if (unit != null) controller.CommitEquipment(unit, EquipmentService.UnequipSkill(unit, slot.Key));
        }

        private void HandleItemClicked(EquipSlotView slot)
        {
            Unit unit = controller != null ? controller.SelectedUnit : null;
            if (unit != null) controller.CommitEquipment(unit, EquipmentService.UnequipItem(unit));
        }
    }
}
