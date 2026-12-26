using System.Collections;
using System.Collections.Generic;
using BattleK.Scripts.Data.Stat;
using BattleK.UI.Book;
using Colosseum.Character;
using TMPro;
using UnityEngine;

namespace Colosseum.HealingCenter
{
    public class HealingCenterUI : MonoBehaviour
    {
        [SerializeField] private CharacterList characterList;
        [SerializeField] private CharacterDetail characterDetail;
        [SerializeField] private TextToastUI toastUI;

        [Header("Optional - 책 화면 (비워두면 표시하지 않음)")]
        [Tooltip("왼쪽 요약 한 줄: 치명상 n명 · 부상 n명 · 건강 n명")]
        [SerializeField] private TMP_Text summaryText;
        [Tooltip("진료 기록지 맨 아래 치유사 한 줄 (치료 결과도 여기 표시, 토스트 대신)")]
        [SerializeField] private TMP_Text noteText;
        [Tooltip("용병이 있을 때 보일 기록지 내용")]
        [SerializeField] private GameObject chartContent;
        [Tooltip("용병이 없을 때 보일 안내")]
        [SerializeField] private GameObject emptyChart;

        private static readonly Color InkColor = new Color32(0x75, 0x4B, 0x22, 0xFF);
        private static readonly Color GrayColor = new Color32(0x6E, 0x60, 0x52, 0xFF);
        private static readonly Color GoodColor = new Color32(0x2E, 0x5E, 0x22, 0xFF);
        private static readonly Color BadColor = new Color32(0x7E, 0x20, 0x20, 0xFF);
        private const string BadHex = "#7E2020";

        private BookPage page;
        private string _justHealedUnitId;

        private void Awake()
        {
            // BookPage가 없는 독립 치유소 화면은 OnEnable에서만 갱신한다.
            if (TryGetComponent(out page))
                page.Opened += HandlePageOpened;

            characterList.CoroutineHost = this;
            characterDetail.CoroutineHost = this;

            characterList.OnCharacterSelected += HandleCharacterSelected;
            characterDetail.OnHealRequested += HandleHealRequested;
            Loc.Changed += HandleLanguageChanged;
        }

        private void OnDestroy()
        {
            if (page != null)
                page.Opened -= HandlePageOpened;

            characterList.OnCharacterSelected -= HandleCharacterSelected;
            characterDetail.OnHealRequested -= HandleHealRequested;
            Loc.Changed -= HandleLanguageChanged;
        }

        private void OnEnable()
        {
            StartCoroutine(RefreshNextFrame());
        }

        private void HandlePageOpened()
        {
            StartCoroutine(RefreshNextFrame());
        }

        private void HandleLanguageChanged()
        {
            if (!isActiveAndEnabled) return;
            characterList.Refresh();
            RefreshBookTexts();
        }

        private IEnumerator RefreshNextFrame()
        {
            yield return null;

            _justHealedUnitId = null;
            characterList.Refresh();

            Unit first = FirstPatient();
            if (first != null)
            {
                characterList.Select(first);
            }
            else
            {
                characterDetail.Clear();
            }
            RefreshBookTexts();
        }

        // 가장 심하게 다친 용병, 모두 건강하면 첫 용병
        private Unit FirstPatient()
        {
            Unit worst = characterList.GetFirstUnit();
            foreach (Unit unit in characterList.OwnedUnits)
                if (unit.currentInjury > worst.currentInjury) worst = unit;
            return worst;
        }

        private void HandleCharacterSelected(Unit unit)
        {
            if (unit == null || unit.Id != _justHealedUnitId)
                _justHealedUnitId = null;
            characterDetail.ShowCharacter(unit);
            RefreshBookTexts();
        }

        private void HandleHealRequested(Unit unit)
        {
            HealingResult result = HealingService.Instance.TryHeal(unit);

            if (!result.IsSuccess)
            {
                Debug.Log($"[HealingCenterUI] {result.GetMessage()}");
                if (noteText != null)
                    SetNote(result.GetMessage(), BadColor);
                else if (toastUI != null)
                    toastUI.Show(result.GetMessage(), 2f);
                return;
            }

            _justHealedUnitId = unit.Id;
            if (noteText == null && toastUI != null)
                toastUI.Show(result.GetMessage(), 2f);

            characterList.Refresh();
            characterDetail.Refresh();
            RefreshBookTexts();
        }

        // ===== 책 화면 글 (요약 한 줄 · 치유사 한 줄 · 빈 기록지)

        private void RefreshBookTexts()
        {
            int fatal = 0, injured = 0, total = 0;
            foreach (Unit unit in characterList.OwnedUnits)
            {
                total++;
                if (unit.currentInjury == InjuryStatus.FatalInjury) fatal++;
                else if (unit.currentInjury == InjuryStatus.Injury) injured++;
            }

            RefreshSummary(total, fatal, injured);

            bool hasUnits = total > 0;
            if (chartContent != null) chartContent.SetActive(hasUnits);
            if (emptyChart != null) emptyChart.SetActive(!hasUnits);

            RefreshNote();
        }

        private void RefreshSummary(int total, int fatal, int injured)
        {
            if (summaryText == null) return;

            if (total == 0)
            {
                summaryText.SetText(Loc.Get("healing_summary_empty"));
                summaryText.color = GrayColor;
                return;
            }

            if (fatal == 0 && injured == 0)
            {
                summaryText.SetText(Loc.Get("healing_summary_all_healthy", total));
                summaryText.color = GoodColor;
                return;
            }

            var parts = new List<string>();
            if (fatal > 0) parts.Add($"<color={BadHex}>{Loc.Get("healing_summary_fatal", fatal)}</color>");
            if (injured > 0) parts.Add(Loc.Get("healing_summary_injured", injured));
            parts.Add(Loc.Get("healing_summary_healthy", total - fatal - injured));
            summaryText.SetText(string.Join(" · ", parts));
            summaryText.color = InkColor;
        }

        private void RefreshNote()
        {
            if (noteText == null) return;

            Unit unit = characterDetail.CurrentUnit;
            if (unit == null)
            {
                SetNote(string.Empty, InkColor);
                return;
            }

            if (unit.Id == _justHealedUnitId)
                SetNote(Loc.Get("heal_done"), GoodColor);
            else if (!HealingService.Instance.IsInjured(unit))
                SetNote(Loc.Get("healing_note_healthy"), GrayColor);
            else if (!HealingService.Instance.HasEnoughGold(unit))
                SetNote(Loc.Get("healing_note_short", HealingService.Instance.GetGoldShortfall(unit)), BadColor);
            else
                SetNote(Loc.Get("healing_note_ready"), InkColor);
        }

        private void SetNote(string message, Color color)
        {
            noteText.SetText(message);
            noteText.color = color;
        }
    }
}
