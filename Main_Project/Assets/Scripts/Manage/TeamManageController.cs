using System;
using System.Collections.Generic;
using BattleK.Scripts.Data.Stat;
using Colosseum.Character;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TeamManage
{
    public class TeamManageController : MonoBehaviour
    {
        [Header("메인 오른쪽 페이지")]
        [SerializeField] private EquippedPanel detailPanel;
        [Tooltip("유닛을 선택하기 전에는 비활성으로 두는 버튼 (이동은 BookPageButton이 처리)")]
        [SerializeField] private Button skillButton;
        [SerializeField] private Button itemButton;

        [Header("안내 메시지 (선택 사항)")]
        [SerializeField] private TMP_Text messageText;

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

        public event Action<string> MessageRaised;

        private void OnEnable()
        {
            Loc.Changed += RefreshMainDetail;
            RefreshMainDetail();
            SetDetailButtonsInteractable(SelectedUnit != null);
        }

        private void OnDisable() => Loc.Changed -= RefreshMainDetail;

        public void SelectUnit(string unitId)
        {
            Unit unit = UserManager.Instance != null ? UserManager.Instance.GetMyUnitById(unitId) : null;
            if (unit == null) return;

            SelectedUnitId = unit.Id;
            UserManager.Instance.SetSelectedUnit(unit.Id);

            RefreshMainDetail();
            SetDetailButtonsInteractable(true);
            ShowMessage(string.Empty);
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
            SetDetailButtonsInteractable(false);
        }

        public void CommitEquipment(Unit unit, EquipResult result)
        {
            switch (result)
            {
                case EquipResult.Equipped:
                case EquipResult.Unequipped:
                    UserManager.Instance.SaveUser();
                    ShowMessage(string.Empty);
                    RefreshMainDetail();
                    EquipmentChanged?.Invoke(unit);
                    break;
                case EquipResult.NoFreeSlot:
                    ShowMessage(Loc.Get("manage_skill_full"));
                    break;
                case EquipResult.ItemUnavailable:
                    ShowMessage(Loc.Get("manage_item_in_use"));
                    break;
                case EquipResult.NotOwned:
                    ShowMessage(Loc.Get("manage_not_owned"));
                    break;
            }
        }

        private void RefreshMainDetail()
        {
            if (detailPanel != null) detailPanel.Show(this, SelectedUnit);
        }

        private void SetDetailButtonsInteractable(bool interactable)
        {
            if (skillButton != null) skillButton.interactable = interactable;
            if (itemButton != null) itemButton.interactable = interactable;
        }

        private void ShowMessage(string message)
        {
            if (messageText != null) messageText.text = message;
            else if (!string.IsNullOrEmpty(message)) Debug.Log($"[TeamManage] {message}");

            MessageRaised?.Invoke(message);
        }
    }
}
