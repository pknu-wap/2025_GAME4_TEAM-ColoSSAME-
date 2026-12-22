using System;
using Colosseum.Character;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TeamManage
{
    public class SkillEntryView : MonoBehaviour
    {
        private static readonly Color LockedPanel = new Color(.7f, .66f, .62f, 1f);
        private static readonly Color LockedIcon = new Color(.4f, .4f, .4f, 1f);
        private static readonly Color LockedText = new Color32(0x4A, 0x2C, 0x18, 0xFF);

        [SerializeField] private Image background;
        [SerializeField] private Image iconImage;
        [Tooltip("스킬에 아이콘이 없을 때 쓰는 티어 그림")]
        [SerializeField] private Sprite tierIcon;
        [SerializeField] private GameObject lockMark;
        [SerializeField] private TMP_Text nameText;
        [Tooltip("Lv.n · 설명, 못 여는 스킬은 여는 방법")]
        [SerializeField] private TMP_Text lineText;
        [Tooltip("이미 장착 중일 때 켜지는 표시")]
        [SerializeField] private GameObject equippedMark;
        [Tooltip("장착할 수 있을 때 켜지는 표시")]
        [SerializeField] private GameObject equipMark;
        [SerializeField] private Button button;

        public string SkillName { get; private set; }
        public event Action<SkillEntryView> Clicked;

        private void Awake()
        {
            button.onClick.AddListener(HandleClicked);
        }

        private void OnDestroy()
        {
            if (button != null) button.onClick.RemoveListener(HandleClicked);
        }

        public void Bind(SkillEntryData data)
        {
            if (!data.Exists)
            {
                Clear();
                return;
            }

            SkillName = data.SkillName;
            gameObject.SetActive(true);

            iconImage.sprite = data.Skill.Icon != null ? data.Skill.Icon : tierIcon;
            iconImage.color = data.Owned ? Color.white : LockedIcon;
            background.color = data.Owned ? Color.white : LockedPanel;
            lockMark.SetActive(!data.Owned);

            nameText.text = data.DisplayName;
            nameText.color = data.Owned ? CharacterBookFormat.Ink : LockedText;
            lineText.text = GetLine(data);
            lineText.color = data.Owned ? CharacterBookFormat.Ink2 : LockedText;

            equippedMark.SetActive(data.Equipped);
            equipMark.SetActive(data.Owned && !data.Equipped);
            button.interactable = data.Owned;
        }

        public void Clear()
        {
            SkillName = null;
            gameObject.SetActive(false);
        }

        private static string GetLine(SkillEntryData data)
        {
            if (data.Owned)
                return string.IsNullOrEmpty(data.Skill.Description)
                    ? $"Lv.{data.Level}"
                    : $"Lv.{data.Level} · {data.Skill.Description}";

            return data.TierReached
                ? Loc.Get("manage_skill_train")
                : Loc.Get("train_skill_locked", SkillCatalog.GetRequiredStar(data.Tier));
        }

        private void HandleClicked()
        {
            if (!string.IsNullOrEmpty(SkillName)) Clicked?.Invoke(this);
        }
    }
}
