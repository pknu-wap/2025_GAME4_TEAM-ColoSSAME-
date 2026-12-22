using System;
using BattleK.Scripts.Data;
using BattleK.Scripts.Data.Stat;
using BattleK.Scripts.Manager;
using Colosseum.HealingCenter;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Serialization;

namespace Colosseum.Character
{
    public class CharacterDetail : MonoBehaviour
    {
        [Header("캐릭터 기본 정보")]
        [SerializeField] private Image portraitImage;
        [SerializeField] private TMP_Text nameText;
        [Header("이전 씬의 체력 텍스트 (초기화 전용)")]
        [FormerlySerializedAs("hpText")]
        [SerializeField] private TMP_Text legacyHpText;

        [Header("레벨 및 기본 능력치")]
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private TMP_Text attackText;
        [SerializeField] private TMP_Text agilityText;
        [SerializeField] private TMP_Text defenseText;
        [FormerlySerializedAs("healthText")]
        [SerializeField] private TMP_Text baseHealthText;
        
        [Header("Optional - HealingCenter 화면용 (비워두면 표시하지 않음)")]
        [SerializeField] private Button healButton;
        [SerializeField] private TMP_Text healingCostText;
        [SerializeField] private TMP_Text injuryStatusText;

        [Header("Optional - 진료 기록지 (비워두면 표시하지 않음)")]
        [SerializeField] private TMP_Text tierText;
        [Tooltip("Lv.n")]
        [SerializeField] private TMP_Text levelShortText;
        [SerializeField] private Image statusTagImage;
        [Tooltip("Healthy, Injury, FatalInjury 순서")]
        [SerializeField] private Sprite[] statusTagSprites;
        [Tooltip("상태 글자 왼쪽 아이콘")]
        [SerializeField] private Image statusIconImage;
        [SerializeField] private Sprite[] statusIconSprites;
        [Tooltip("넣으면 원본 값 대신 전투와 같은 능력치를 표시")]
        [SerializeField] private StatCorrectionTable statTable;
        [SerializeField] private ClassBaseStatTable classTable;
        [Tooltip("치료비 옆 금화 (건강하면 숨김)")]
        [SerializeField] private GameObject costIcon;
        [Tooltip("켜면 라벨 없이 값만 표시 (능력치 숫자, 상태 이름, 'n G')")]
        [SerializeField] private bool valueOnly;


        public MonoBehaviour CoroutineHost { get; set; }

        private readonly AddressableAssetLoader<Sprite> _portraitLoader = new();

        private Unit _currentUnit;
        private int _portraitRequestVersion;

        public event Action<Unit> OnHealRequested;

        public Unit CurrentUnit => _currentUnit;

        private void Awake()
        {
            if (healButton != null) healButton.onClick.AddListener(HandleHealClicked);
            Loc.Changed += HandleLanguageChanged;
        }

        private void OnDestroy()
        {
            if (healButton != null) healButton.onClick.RemoveListener(HandleHealClicked);
            Loc.Changed -= HandleLanguageChanged;
            _portraitLoader.ReleaseAll();
        }

        private void HandleLanguageChanged()
        {
            if (isActiveAndEnabled) Refresh();
        }

        public void ShowCharacter(Unit unit)
        {
            _currentUnit = unit;
            Refresh();
        }

        public void Clear()
        {
            _currentUnit = null;
            SetText(nameText, string.Empty);
            SetText(legacyHpText, string.Empty);
            SetText(injuryStatusText, string.Empty);
            SetText(healingCostText, string.Empty);
            SetText(levelText, string.Empty);
            SetText(attackText, string.Empty);
            SetText(agilityText, string.Empty);
            SetText(defenseText, string.Empty);
            SetText(baseHealthText, string.Empty);
            SetText(tierText, string.Empty);
            SetText(levelShortText, string.Empty);
            if (costIcon != null) costIcon.SetActive(false);
            _portraitRequestVersion++;
            if (portraitImage != null) SetPortrait(null);
            if (healButton != null) healButton.interactable = false;
        }
        public void Refresh()
        {
            if (_currentUnit == null)
            {
                Clear();
                return;
            }

            CharacterData characterData = CharacterInfoProvider.GetCharacterData(_currentUnit.Id);
            if (characterData == null)
            {
                Debug.LogWarning($"[CharacterDetail] 캐릭터 데이터를 찾을 수 없습니다: {_currentUnit.Id}");
                Clear();
                return;
            }

            SetText(nameText, Loc.UnitName(characterData.Unit_ID, characterData.Unit_Name));
            RefreshHealingInfo();
            RefreshStats(characterData);

            int requestVersion = ++_portraitRequestVersion;
            if (portraitImage != null) SetPortrait(null);

            MonoBehaviour host = CoroutineHost != null ? CoroutineHost : this;
            host.StartCoroutine(CharacterInfoProvider.LoadPortraitAsync(
                _portraitLoader,
                characterData,
                sprite =>
                {
                    if (requestVersion == _portraitRequestVersion && portraitImage != null) SetPortrait(sprite);
                },
                () =>
                {
                    if (requestVersion == _portraitRequestVersion && portraitImage != null) SetPortrait(null);
                    Debug.LogWarning($"[CharacterDetail] 포트레이트 로드 실패: {characterData.Unit_ID}");
                }
            ));
        }

        private void RefreshHealingInfo()
        {
            if (injuryStatusText == null && healingCostText == null && healButton == null) return;
            if (HealingService.Instance == null) return;

            bool isInjured = HealingService.Instance.IsInjured(_currentUnit);
            string statusName = HealingService.Instance.GetInjuryStatusText(_currentUnit);
            SetText(injuryStatusText, valueOnly ? statusName : Loc.Get("character_status", statusName));
            CharacterBookFormat.ApplyStatusTag(statusTagImage, statusTagSprites, _currentUnit.currentInjury);
            CharacterBookFormat.ApplyStatusIcon(statusIconImage, statusIconSprites, injuryStatusText, _currentUnit.currentInjury);

            int cost = HealingService.Instance.GetHealingCost(_currentUnit);
            if (valueOnly)
                SetText(healingCostText, isInjured ? $"{cost} G" : "—");
            else
                SetText(healingCostText, isInjured ? Loc.Get("cost_gold", cost) : Loc.Get("cost_none"));
            if (costIcon != null) costIcon.SetActive(isInjured);

            bool hasEnoughGold = HealingService.Instance.HasEnoughGold(_currentUnit);
            if (healButton != null) healButton.interactable = isInjured && hasEnoughGold;
        }
        private void RefreshStats(CharacterData characterData)
        {
            SetText(levelText, $"LV : {_currentUnit.Level}");
            SetText(levelShortText, $"Lv.{_currentUnit.Level}");
            SetText(tierText, CharacterBookFormat.Stars(_currentUnit.Tier, true));

            Stat_Distribution stats = characterData.Stat_Distribution;
            if (stats == null) return;

            if (BattleStats.TryGet(characterData, _currentUnit, statTable, classTable, out BattleStats battle))
            {
                SetText(attackText, battle.Attack.ToString());
                SetText(agilityText, battle.Agility.ToString());
                SetText(defenseText, battle.Defense.ToString());
                SetText(baseHealthText, battle.Hp.ToString());
                return;
            }

            if (valueOnly)
            {
                SetText(attackText, stats.ATK.ToString());
                SetText(agilityText, stats.AGI.ToString());
                SetText(defenseText, stats.DEF.ToString());
                SetText(baseHealthText, stats.HP.ToString());
                return;
            }

            SetText(attackText, Loc.Get("stat_atk", stats.ATK));
            SetText(agilityText, Loc.Get("stat_agi_short", stats.AGI));
            SetText(defenseText, Loc.Get("stat_def", stats.DEF));
            SetText(baseHealthText, Loc.Get("stat_hp", stats.HP));
        }

        private static void SetText(TMP_Text target, string value)
        {
            if (target != null) target.SetText(value);
        }

        private void HandleHealClicked()
        {
            if (_currentUnit == null)
            {
                Debug.LogWarning("[CharacterDetail] 선택된 캐릭터가 없습니다.");
                return;
            }

            OnHealRequested?.Invoke(_currentUnit);
        }

        // 초상화가 없을 때(불러오는 중·실패) 흰 칸 대신 비워 둔다.
        private void SetPortrait(Sprite sprite)
        {
            if (portraitImage == null) return;
            portraitImage.sprite = sprite;
            portraitImage.enabled = sprite != null;
        }
    }
}
