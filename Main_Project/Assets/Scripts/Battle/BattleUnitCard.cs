using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BattleScreen
{
    /// <summary>위쪽 용병 칸. 전투 중에는 조용히 상태만 보여 주고 흔들리거나 번쩍이지 않는다.</summary>
    public class BattleUnitCard : MonoBehaviour
    {
        private static readonly Color NameColor = new Color32(0xFC, 0xEC, 0xD0, 255);
        private static readonly Color NameDown = new Color32(0xB9, 0xB0, 0xA8, 255);
        private static readonly Color StarColor = new Color32(0xB0, 0x8A, 0x52, 255);
        private static readonly Color StarDown = new Color32(0x8D, 0x85, 0x80, 255);
        private static readonly Color AllyBar = new Color32(0x6F, 0xA9, 0x9F, 255);
        private static readonly Color FoeBar = new Color32(0xC4, 0x7D, 0x62, 255);
        private static readonly Color LowBar = new Color32(0xD8, 0x45, 0x2F, 255);

        [SerializeField] private Button button;
        [SerializeField] private RawImage portrait;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text starText;
        [SerializeField] private BattleBar hpBar;
        [SerializeField] private BattleBar skillBar;
        [SerializeField] private GameObject selected;

        private BattleUnit unit;
        private int mainSkill;

        public void Bind(BattleUnit target, Action<BattleUnit> onClick)
        {
            unit = target;
            gameObject.SetActive(unit != null);
            if (unit == null) return;

            mainSkill = unit.MainSkill;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => onClick(unit));
            starText.text = unit.Stars;
            skillBar.gameObject.SetActive(mainSkill >= 0);
            RefreshText();
            Tick(false);
        }

        public void RefreshText()
        {
            if (unit != null) nameText.text = unit.Name;
        }

        public void Tick(bool isSelected)
        {
            if (unit == null) return;
            bool down = unit.IsDown;
            BattleStyle.ShowFace(portrait, unit, down);
            nameText.color = down ? NameDown : NameColor;
            starText.color = down ? StarDown : StarColor;
            hpBar.Set(unit.Ratio, unit.IsLow ? LowBar : unit.IsAlly ? AllyBar : FoeBar);
            if (mainSkill >= 0) skillBar.Set(down ? 0f : unit.SkillCharge(mainSkill), BattleStyle.SkillFill);
            if (selected.activeSelf != isSelected) selected.SetActive(isSelected);
        }
    }
}
