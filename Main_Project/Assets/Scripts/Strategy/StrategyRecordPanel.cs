using System;
using System.Collections.Generic;
using BattleK.Scripts.AI.Skill.Base;
using BattleK.Scripts.Data.Stat;
using BattleK.Scripts.Manager;
using Colosseum.Character;
using TeamManage;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StrategyBook
{
    /// <summary>포스트잇 아래의 용병 기록: 능력치, 장착 스킬·아이템, 고른 것의 효과. 장착은 팀 관리에서 바꾼다.</summary>
    public class StrategyRecordPanel : MonoBehaviour
    {
        private const int SkillSlots = EquipmentService.MaxSkillSlots;
        private static readonly Color StarColor = new Color32(0x84, 0x3C, 0x0C, 0xFF);

        [Header("머리")]
        [SerializeField] private TMP_Text indexText;
        [SerializeField] private RawImage portrait;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text infoText;
        [SerializeField] private TMP_Text placeText;
        [SerializeField] private TMP_Text injuryText;

        [Header("능력치 (공격력, 방어력, 체력, 민첩)")]
        [SerializeField] private TMP_Text[] statValues;
        [SerializeField] private StatCorrectionTable statTable;
        [SerializeField] private ClassBaseStatTable classTable;

        [Header("장착 (스킬 3칸, 아이템 1칸)")]
        [SerializeField] private Button[] slots;
        [SerializeField] private Image[] slotIcons;
        [SerializeField] private GameObject[] slotDashes;
        [SerializeField] private GameObject[] slotPicked;
        [SerializeField] private TMP_Text itemText;
        [SerializeField] private RandomSkillGrantA skillGrant;
        [SerializeField] private ItemDatabase itemDatabase;
        [Tooltip("스킬에 아이콘이 없을 때: 티어 3, 티어 2, 궁극기 순서")]
        [SerializeField] private Sprite[] tierIcons;

        [Header("고른 것의 효과")]
        [SerializeField] private GameObject effectRoot;
        [SerializeField] private TMP_Text effectTitle;
        [SerializeField] private TMP_Text effectNote;
        [SerializeField] private TMP_Text effectBody;
        [SerializeField] private TMP_Text effectEmpty;

        [Header("아래 버튼")]
        [SerializeField] private Button closeButton;
        [SerializeField] private Button prevButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private Button placeButton;
        [SerializeField] private TMP_Text placeButtonText;

        public event Action CloseClicked;
        public event Action<int> StepClicked;
        public event Action PlaceClicked;

        private StrategyUnit unit;
        private int picked;

        private void Awake()
        {
            closeButton.onClick.AddListener(() => CloseClicked?.Invoke());
            prevButton.onClick.AddListener(() => StepClicked?.Invoke(-1));
            nextButton.onClick.AddListener(() => StepClicked?.Invoke(1));
            placeButton.onClick.AddListener(() => PlaceClicked?.Invoke());
            for (int i = 0; i < slots.Length; i++)
            {
                int index = i;
                slots[i].onClick.AddListener(() => Pick(index));
            }
        }

        private void Pick(int index)
        {
            picked = index;
            RefreshEquipment();
        }

        /// <param name="column">배치한 줄 이름 (배치 안 했으면 null)</param>
        public void Show(StrategyUnit target, int index, int count, string column, bool boardFull)
        {
            if (unit != target) picked = 0;
            unit = target;

            indexText.text = $"{index + 1} / {count}";
            StrategyUnit.ApplyPortrait(portrait, unit.Portrait);
            nameText.text = unit.FullName;
            infoText.text = $"{unit.ClassName} · Lv.{unit.Level} <color=#{ColorUtility.ToHtmlStringRGB(StarColor)}>{unit.Stars}</color>";
            placeText.text = column != null ? Loc.Get("formation_placed_at", column) : Loc.Get("formation_not_placed");
            injuryText.text = Loc.Get(unit.Injury == 0 ? "injury_healthy" : unit.Injury == 1 ? "injury_injured" : "injury_fatal");
            injuryText.color = unit.Injury == 0 ? CharacterBookFormat.Win : unit.Injury == 1 ? StarColor : CharacterBookFormat.Lose;

            bool hasStats = BattleStats.TryGet(unit.Data, unit.Unit, statTable, classTable, out BattleStats stats);
            int[] values = { stats.Attack, stats.Defense, stats.Hp, stats.Agility };
            for (int i = 0; i < statValues.Length; i++) statValues[i].text = hasStats ? values[i].ToString() : "-";

            prevButton.interactable = nextButton.interactable = count > 1;
            placeButton.interactable = column != null || !boardFull;
            placeButtonText.text = Loc.Get(column != null ? "formation_act_remove" : boardFull ? "formation_act_full" : "formation_act_place");
            RefreshEquipment();
        }

        private void RefreshEquipment()
        {
            List<string> skills = EquipmentService.GetEquippedSkillNames(unit.Unit);
            ItemData item = unit.Unit.equippedItemId != EquipmentService.NoItem ? itemDatabase.GetById(unit.Unit.equippedItemId) : null;
            bool IsFilled(int i) => i < SkillSlots ? i < skills.Count : item != null;
            if (!IsFilled(picked)) picked = skills.Count > 0 ? 0 : SkillSlots;

            for (int i = 0; i < slots.Length; i++)
            {
                bool filled = IsFilled(i);
                slots[i].interactable = filled;
                slotDashes[i].SetActive(!filled);
                slotPicked[i].SetActive(filled && i == picked);
                slotIcons[i].gameObject.SetActive(filled);
                if (!filled) continue;
                if (i < SkillSlots) slotIcons[i].sprite = SkillIcon(skills[i]);
                else StorageBookView.SetIcon(slotIcons[i], item.icon);
            }

            itemText.text = item != null ? Loc.ItemName(item) : Loc.Get("manage_item_none");
            itemText.color = item != null ? CharacterBookFormat.Ink : CharacterBookFormat.Gray;

            bool any = IsFilled(picked);
            effectRoot.SetActive(any);
            effectEmpty.gameObject.SetActive(!any);
            if (!any) return;
            if (picked < SkillSlots) ShowSkill(skills[picked]);
            else
            {
                effectTitle.text = Loc.ItemName(item);
                effectNote.text = Loc.Get(StorageBookView.UseKey(item));
                effectBody.text = Loc.ItemDescription(item);
            }
        }

        private Sprite SkillIcon(string skillName)
        {
            SkillSO skill = SkillCatalog.FindSkill(skillGrant, unit.Unit, skillName, out SkillTier tier);
            if (skill != null && skill.Icon != null) return skill.Icon;
            return tierIcons[Mathf.Min((int)tier, tierIcons.Length - 1)];
        }

        private void ShowSkill(string skillName)
        {
            SkillSO skill = SkillCatalog.FindSkill(skillGrant, unit.Unit, skillName, out SkillTier tier);
            // 아직 이름 대신 파일 이름(GLD_T2_1_S)이 들어 있는 스킬은 티어로 보여 준다
            bool named = skill != null && !string.IsNullOrEmpty(skill.SkillName) && skill.SkillName != skill.name;
            string tierName = SkillCatalog.GetTierLabel(tier);
            int level = Mathf.Max(1, EquipmentService.GetOwnedSkillLevel(unit.Unit, skillName));

            effectTitle.text = named ? skill.SkillName : string.IsNullOrEmpty(tierName) ? skillName : Loc.Get("formation_tier_skill", tierName);
            effectNote.text = named && !string.IsNullOrEmpty(tierName) ? $"{tierName} · Lv.{level}" : $"Lv.{level}";
            effectBody.text = skill != null && !string.IsNullOrEmpty(skill.Description) ? skill.Description : Loc.Get("formation_no_desc");
        }
    }
}
