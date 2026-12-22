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

        private TeamManageController Controller
        {
            get
            {
                if (controller == null) controller = GetComponentInParent<TeamManageController>(true);
                return controller;
            }
        }

        private void Awake()
        {
            characterList.CoroutineHost = this;
            characterList.OnCharacterSelected += HandleCharacterSelected;
        }

        private void OnDestroy()
        {
            if (characterList != null) characterList.OnCharacterSelected -= HandleCharacterSelected;
        }

        private void OnEnable()
        {
            Loc.Changed += Refresh;
            StartCoroutine(RefreshNextFrame());
        }

        private void OnDisable() => Loc.Changed -= Refresh;

        private void Refresh()
        {
            characterList.Refresh();
            if (countText == null) return;

            int count = 0;
            foreach (Unit _ in characterList.OwnedUnits) count++;
            countText.text = Loc.Get("manage_roster", count, UserManager.MaxOwnedUnits);
        }

        private IEnumerator RefreshNextFrame()
        {
            yield return null;

            Refresh();

            Unit target = Controller != null ? Controller.SelectedUnit : null;
            if (target == null) target = characterList.GetFirstUnit();

            if (target != null) characterList.Select(target);
            else if (Controller != null) Controller.ClearSelection();
        }

        private void HandleCharacterSelected(Unit unit)
        {
            if (unit != null && Controller != null) Controller.SelectUnit(unit.Id);
        }
    }
}
