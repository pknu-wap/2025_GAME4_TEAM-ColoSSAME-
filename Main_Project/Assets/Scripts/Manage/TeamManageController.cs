using System;
using System.Collections.Generic;
using BattleK.Scripts.Data.Stat;
using BattleK.UI.Book;
using Colosseum.Character;
using UnityEngine;
using UnityEngine.UI;

namespace TeamManage
{
    public class TeamManageController : MonoBehaviour
    {
        [Header("메인 오른쪽 페이지")]
        [SerializeField] private EquippedPanel detailPanel;
        [Tooltip("유닛을 선택하기 전에는 비활성으로 두는 버튼 (이동은 BookPageButton이 처리)")]
        [SerializeField] private Button equipButton;

        private CharacterList characterList;
        private SkillPage skillPage;

        private string SelectedUnitId { get; set; }

        /// <summary>직업별 스킬 풀 (씬에서 SkillPage에 연결한 것)</summary>
        public RandomSkillGrantA SkillGrant
        {
            get
            {
                if (skillPage == null) skillPage = GetComponentInChildren<SkillPage>(true);
                return skillPage != null ? skillPage.SkillGrant : null;
            }
        }

        /// <summary>메인 왼쪽 목록과 같은 순서의 보유 용병</summary>
        private List<Unit> OrderedUnits
        {
            get
            {
                if (characterList == null) characterList = GetComponentInChildren<CharacterList>(true);
                return characterList != null ? new List<Unit>(characterList.OwnedUnits) : new List<Unit>();
            }
        }

        public int UnitCount => OrderedUnits.Count;

        public int SelectedIndex => OrderedUnits.FindIndex(u => u.Id == SelectedUnitId);

        public Unit SelectedUnit =>
            UserManager.Instance != null ? UserManager.Instance.GetMyUnitById(SelectedUnitId) : null;

        public event Action<Unit> EquipmentChanged;

        /// <summary>스킬·아이템 화면에서 ◀ ▶로 용병을 바꿨을 때</summary>
        public event Action<Unit> UnitStepped;

        /// <summary>한 줄 알림과 글자색. 빈 글자면 기본 안내로 되돌린다.</summary>
        public event Action<string, Color> MessageRaised;

        private void OnEnable()
        {
            Loc.Changed += RefreshMainDetail;
            RefreshMainDetail();
            SetEquipButtonInteractable(SelectedUnit != null);
        }

        private void OnDisable() => Loc.Changed -= RefreshMainDetail;

        public void SelectUnit(string unitId)
        {
            Unit unit = UserManager.Instance != null ? UserManager.Instance.GetMyUnitById(unitId) : null;
            if (unit == null) return;

            SelectedUnitId = unit.Id;
            UserManager.Instance.SetSelectedUnit(unit.Id);

            RefreshMainDetail();
            SetEquipButtonInteractable(true);
            ShowMessage(string.Empty, CharacterBookFormat.Ink2);
        }

        /// <summary>이전·다음 용병으로 바꾼다. 끝에서는 반대쪽으로 넘어간다.</summary>
        public void StepUnit(int step)
        {
            List<Unit> units = OrderedUnits;
            if (units.Count == 0) return;

            int index = Mathf.Max(0, units.FindIndex(u => u.Id == SelectedUnitId));
            SelectUnit(units[(index + step + units.Count) % units.Count].Id);
            UnitStepped?.Invoke(SelectedUnit);
        }

        public void ClearSelection()
        {
            SelectedUnitId = null;
            RefreshMainDetail();
            SetEquipButtonInteractable(false);
        }

        public void OpenPage(BookPageId pageId)
        {
            var pages = GetComponentInParent<BookPageController>();
            if (pages != null) pages.OpenPage(pageId);
        }

        public void CommitEquipment(Unit unit, EquipResult result, string targetName)
        {
            switch (result)
            {
                case EquipResult.Equipped:
                case EquipResult.Unequipped:
                    UserManager.Instance.SaveUser();
                    bool equipped = result == EquipResult.Equipped;
                    ShowMessage(Loc.Get(equipped ? "manage_msg_on" : "manage_msg_off", targetName),
                        equipped ? CharacterBookFormat.Win : CharacterBookFormat.Ink2);
                    RefreshMainDetail();
                    EquipmentChanged?.Invoke(unit);
                    break;
                case EquipResult.NoFreeSlot:
                    ShowMessage(Loc.Get("manage_skill_full"), CharacterBookFormat.Lose);
                    break;
                case EquipResult.ItemUnavailable:
                    ShowMessage(Loc.Get("manage_item_in_use"), CharacterBookFormat.Lose);
                    break;
                case EquipResult.NotOwned:
                    ShowMessage(Loc.Get("manage_not_owned"), CharacterBookFormat.Lose);
                    break;
            }
        }

        private void RefreshMainDetail()
        {
            if (detailPanel != null) detailPanel.Show(this, SelectedUnit);
        }

        private void SetEquipButtonInteractable(bool interactable)
        {
            if (equipButton != null) equipButton.interactable = interactable;
        }

        private void ShowMessage(string message, Color color) => MessageRaised?.Invoke(message, color);
    }
}
