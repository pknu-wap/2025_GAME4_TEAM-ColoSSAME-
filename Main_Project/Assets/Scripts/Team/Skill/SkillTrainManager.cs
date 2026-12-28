using UnityEngine;
using TMPro;
using System.Collections.Generic;
using BattleK.Scripts.AI.Skill.Base;
using BattleK.Scripts.Data.Stat;
using TeamManage;

public class SkillTrainManager : MonoBehaviour
{
    public TextMeshProUGUI[] skillTexts;
    [SerializeField] private RandomSkillGrantA randomSkillGrantA;
    [SerializeField] private SkillSelectUI skillSelectUI;

    private Unit currentUnit;

    public void RefreshUnit()
    {
        currentUnit = UserManager.Instance != null
            ? UserManager.Instance.GetMyUnitById(UserManager.Instance.selectedUnitId)
            : null;

        ShowSkillInfo();
    }

    // 고른 스킬을 그 티어 칸에 장착한다
    public void EquipSkill(Unit unit, int slotIndex, string skillName)
    {
        EquipmentService.EquipSkillInTier(randomSkillGrantA, unit, slotIndex, skillName);
    }

    public void UpgradeSkill(int skillIndex)
    {
        if (currentUnit == null)
            return;

        UnitSkill skill = GetSelectedSkill(skillIndex);

        if (skill == null)
            return;

        skill.level++;

        UserManager.Instance.SaveUser();

        ShowSkillInfo();
    }

    public void ShowSkillInfo()
    {
         for (int i = 0; i < skillTexts.Length; i++)
        {
            skillTexts[i].text = "";

            UnitSkill skill = GetSelectedSkill(i);

            if (skill != null)
            {
                skillTexts[i].text = $"{SkillCatalog.GetDisplayName(randomSkillGrantA, currentUnit, skill.skillName)} Lv.{skill.level}";
            }
        }

    }

    private UnitSkill GetSelectedSkill(int index)
    {
        if (currentUnit == null)
            return null;

        // 팀 관리에서 순서가 바뀌어도 티어에 맞는 스킬을 찾는다
        int equipped = SkillCatalog.GetEquippedIndexByTier(randomSkillGrantA, currentUnit)[index];
        return equipped < 0
            ? null
            : EquipmentService.GetOrAddOwnedSkill(currentUnit, currentUnit.EquippedSkills[equipped].skillName);
    }

    private void ChangeSkill(int rarity, int slotIndex)
    {
        if (currentUnit == null || randomSkillGrantA == null || skillSelectUI == null)
            return;

        if (currentUnit.Tier < rarity)
            return;

        List<SkillSO> choices =
            randomSkillGrantA.GetSkillChoices(currentUnit.UnitClass, rarity);

        skillSelectUI.Show(choices, currentUnit, slotIndex);
    }

    public void ChangeThreeStarSkill()
    {
        ChangeSkill(3, 0);
    }

    public void ChangeFourStarSkill()
    {
        ChangeSkill(4, 1);
    }
}