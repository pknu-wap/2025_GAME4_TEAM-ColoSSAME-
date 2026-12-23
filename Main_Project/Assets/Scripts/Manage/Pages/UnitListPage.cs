using System.Collections;
using BattleK.Scripts.Data.Stat;
using Colosseum.Character;
using TMPro;
using UnityEngine;

namespace TeamManage
{
    public class UnitListPage : MonoBehaviour
    {
        [SerializeField] private CharacterList characterList;
        [Tooltip("보유 용병 n / 9")]
        [SerializeField] private TMP_Text countText;

        private TeamManageController controller;

        private void Awake()
        {
            controller = GetComponentInParent<TeamManageController>(true);
            characterList.CoroutineHost = this;
            characterList.OnCharacterSelected += HandleCharacterSelected;
        }

        private void OnDestroy() => characterList.OnCharacterSelected -= HandleCharacterSelected;

        private void OnEnable()
        {
            Loc.Changed += Refresh;
            StartCoroutine(RefreshNextFrame());
        }

        private void OnDisable() => Loc.Changed -= Refresh;

        private void Refresh()
        {
            characterList.Refresh();

            int count = 0;
            foreach (Unit _ in characterList.OwnedUnits) count++;
            countText.text = Loc.Get("manage_roster", count, UserManager.MaxOwnedUnits);
        }

        private IEnumerator RefreshNextFrame()
        {
            yield return null;

            Refresh();

            Unit target = controller.SelectedUnit;
            if (target == null) target = characterList.GetFirstUnit();

            if (target != null) characterList.Select(target);
            else controller.ClearSelection();
        }

        private void HandleCharacterSelected(Unit unit) => controller.SelectUnit(unit.Id);
    }
}
