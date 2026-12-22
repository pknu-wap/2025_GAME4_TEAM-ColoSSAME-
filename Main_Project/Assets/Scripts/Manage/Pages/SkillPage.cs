using System.Collections.Generic;
using BattleK.Scripts.Data.Stat;
using BattleK.UI.Book;
using Colosseum.Character;
using TMPro;
using UnityEngine;

namespace TeamManage
{
    public class SkillPage : BookPage
    {
        [Header("왼쪽 페이지")]
        [SerializeField] private EquippedPanel equippedPanel;

        [Header("오른쪽 페이지")]
        [Tooltip("위에서부터 궁극기, 티어 3 두 개, 티어 2 두 개")]
        [SerializeField] private SkillEntryView[] skillEntries;
        [Tooltip("티어 제목: 궁극기, 티어 3, 티어 2")]
        [SerializeField] private GameObject[] tierHeaders;
        [Tooltip("직업의 스킬이 하나도 없을 때")]
        [SerializeField] private GameObject emptyRoot;

        [Header("스킬 데이터")]
        [SerializeField] private RandomSkillGrantA skillGrant;

        [Header("아래 한 줄")]
        [SerializeField] private TMP_Text messageText;

        // skillEntries의 각 줄이 속한 tierHeaders 번호
        private static readonly int[] HeaderOfEntry = { 0, 1, 1, 2, 2 };

        private TeamManageController controller;
        private bool collected;
        private bool isOpen;

        public RandomSkillGrantA SkillGrant => skillGrant;

        private TeamManageController Controller
        {
            get
            {
                if (controller == null) controller = GetComponentInParent<TeamManageController>(true);
                return controller;
            }
        }

        protected override void OnPageOpened()
        {
            isOpen = true;
            Subscribe(true);
            ShowHint();
            Refresh();
        }

        protected override void OnPageClosed()
        {
            isOpen = false;
            Subscribe(false);
        }

        private void OnDestroy()
        {
            Subscribe(false);
            if (!collected) return;
            foreach (SkillEntryView entry in skillEntries)
                if (entry != null) entry.Clicked -= HandleEntryClicked;
        }

        private void Subscribe(bool on)
        {
            Loc.Changed -= HandleLanguageChanged;
            if (on) Loc.Changed += HandleLanguageChanged;
            if (Controller == null) return;

            Controller.EquipmentChanged -= HandleUnitChanged;
            Controller.UnitStepped -= HandleUnitChanged;
            Controller.MessageRaised -= SetMessage;
            if (!on) return;

            Controller.EquipmentChanged += HandleUnitChanged;
            Controller.UnitStepped += HandleUnitChanged;
            Controller.MessageRaised += SetMessage;
        }

        private void HandleUnitChanged(Unit unit)
        {
            if (isOpen) Refresh();
        }

        private void HandleLanguageChanged()
        {
            if (!isOpen) return;
            ShowHint();
            Refresh();
        }

        private void ShowHint() => SetMessage(string.Empty, CharacterBookFormat.Ink2);

        // 알릴 것이 없으면 사용 방법을 보여 준다.
        private void SetMessage(string message, Color color)
        {
            if (messageText == null) return;
            bool hint = string.IsNullOrEmpty(message);
            messageText.text = hint ? Loc.Get("manage_hint_skill", EquipmentService.MaxSkillSlots) : message;
            messageText.color = hint ? CharacterBookFormat.Ink2 : color;
        }

        private void Refresh()
        {
            EnsureCollected();

            Unit unit = Controller != null ? Controller.SelectedUnit : null;
            equippedPanel.Show(Controller, unit);

            List<SkillEntryData> entries = SkillCatalog.BuildPoolEntries(skillGrant, unit);
            var headerUsed = new bool[tierHeaders.Length];
            bool any = false;
            for (int i = 0; i < skillEntries.Length; i++)
            {
                skillEntries[i].Bind(entries[i]);
                if (!entries[i].Exists) continue;
                headerUsed[HeaderOfEntry[i]] = true;
                any = true;
            }

            for (int i = 0; i < tierHeaders.Length; i++) tierHeaders[i].SetActive(headerUsed[i]);
            if (emptyRoot != null) emptyRoot.SetActive(!any);
            if (messageText != null) messageText.gameObject.SetActive(any);
        }

        private void HandleEntryClicked(SkillEntryView entry)
        {
            Unit unit = Controller != null ? Controller.SelectedUnit : null;
            if (unit == null) return;

            Controller.CommitEquipment(unit, EquipmentService.ToggleSkill(unit, entry.SkillName),
                SkillCatalog.GetDisplayName(skillGrant, unit, entry.SkillName));
        }

        private void EnsureCollected()
        {
            if (collected) return;
            foreach (SkillEntryView entry in skillEntries) entry.Clicked += HandleEntryClicked;
            collected = true;
        }
    }
}
