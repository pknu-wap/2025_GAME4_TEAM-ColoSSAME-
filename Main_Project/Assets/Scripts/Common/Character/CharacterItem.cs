using System;
using BattleK.Scripts.Data;
using BattleK.Scripts.Data.Stat;
using BattleK.Scripts.Manager;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace Colosseum.Character
{
    public class CharacterItem : MonoBehaviour
    {
        [SerializeField] private Image portraitImage;
        [FormerlySerializedAs("hpText")]
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private Button selectButton;
        [SerializeField] private GameObject selectedHighlight;

        [Header("Optional - 치유소 명부 줄 (비워두면 표시하지 않음)")]
        [SerializeField] private TMP_Text nameText;
        [Tooltip("★ Lv.n")]
        [SerializeField] private TMP_Text tierLevelText;
        [SerializeField] private Image statusTagImage;
        [Tooltip("Healthy, Injury, FatalInjury 순서")]
        [SerializeField] private Sprite[] statusTagSprites;
        [Tooltip("상태 글자 왼쪽 아이콘")]
        [SerializeField] private Image statusIconImage;
        [SerializeField] private Sprite[] statusIconSprites;
        [Tooltip("슬롯이 비었을 때 보일 칸 (슬롯 바깥 형제 오브젝트)")]
        [SerializeField] private GameObject emptyView;
        [Tooltip("선택했을 때 초상화 위에 보일 표")]
        [SerializeField] private GameObject selectedTag;

        private Unit _unit;
        private Action<Unit> _onSelected;
        private int _portraitRequestVersion;

        public string UnitId => _unit?.Id;

        private void Awake()
        {
            if (selectButton == null) selectButton = GetComponent<Button>();
            if (selectButton != null) selectButton.onClick.AddListener(HandleClick);
        }

        public void SetData(Unit unit, CharacterData data, AddressableAssetLoader<Sprite> portraitLoader, MonoBehaviour coroutineHost, Action<Unit> onSelected)
        {
            _unit = unit;
            _onSelected = onSelected;

            if (statusText != null) statusText.SetText(InjuryStatusLocalization.GetDisplayName(unit.currentInjury));
            if (nameText != null) nameText.SetText(Loc.UnitName(data.Unit_ID, data.Unit_Name));
            if (tierLevelText != null) tierLevelText.SetText($"{CharacterBookFormat.Stars(unit.Tier)} Lv.{unit.Level}");
            CharacterBookFormat.ApplyStatusTag(statusTagImage, statusTagSprites, unit.currentInjury);
            CharacterBookFormat.ApplyStatusIcon(statusIconImage, statusIconSprites, statusText, unit.currentInjury);

            gameObject.SetActive(true);
            if (emptyView != null) emptyView.SetActive(false);

            LoadPortrait(data, portraitLoader, coroutineHost);
        }

        public void Hide()
        {
            _unit = null;
            _portraitRequestVersion++;
            gameObject.SetActive(false);
            if (emptyView != null) emptyView.SetActive(true);
        }

        public void SetSelected(bool isSelected)
        {
            if (selectedHighlight != null)
            {
                selectedHighlight.SetActive(isSelected);
            }
            if (selectedTag != null) selectedTag.SetActive(isSelected);
        }

        private void LoadPortrait(CharacterData data, AddressableAssetLoader<Sprite> portraitLoader, MonoBehaviour coroutineHost)
        {
            int requestVersion = ++_portraitRequestVersion;
            SetPortrait(null);

            MonoBehaviour host = coroutineHost != null ? coroutineHost : this;
            host.StartCoroutine(CharacterInfoProvider.LoadPortraitAsync(
                portraitLoader,
                data,
                sprite =>
                {
                    if (requestVersion == _portraitRequestVersion) SetPortrait(sprite);
                },
                () =>
                {
                    if (requestVersion == _portraitRequestVersion) SetPortrait(null);
                    Debug.LogWarning($"[CharacterItem] 포트레이트 로드 실패: {data?.Unit_ID}");
                }
            ));
        }

        private void HandleClick()
        {
            if (_unit != null)
            {
                _onSelected?.Invoke(_unit);
            }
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
