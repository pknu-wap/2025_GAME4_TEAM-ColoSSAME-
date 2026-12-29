using UnityEngine;
using TMPro;
using BattleK.Scripts.AI.Skill.Base;

public class SkillSelectButton : MonoBehaviour
{
    [SerializeField] private TMP_Text skillNameText;

    private SkillSO skill;
    private SkillSelectUI skillSelectUI;


    public void SetSkill(SkillSO skill, SkillSelectUI ui)
    {
        this.skill = skill;
        this.skillSelectUI = ui;

        skillNameText.text = string.IsNullOrEmpty(skill.SkillName) ? skill.name : skill.SkillName; // 팀 관리와 같은 이름
    }


    public void OnClick()
    {
        skillSelectUI.SelectSkill(skill);
    }
}