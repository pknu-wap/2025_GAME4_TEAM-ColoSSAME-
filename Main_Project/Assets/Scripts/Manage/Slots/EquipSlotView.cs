using System;
using Colosseum.Character;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TeamManage
{
    public class EquipSlotView : MonoBehaviour
    {
        [SerializeField] private Image iconImage;
        [SerializeField] private TMP_Text itemDesc;
        [SerializeField] private Button button;

        [Header("선택 사항 (비워두면 표시하지 않음)")]
        [SerializeField] private Image background;
        [SerializeField] private Sprite filledSprite;
        [Tooltip("비었을 때 보일 점선 칸")]
        [SerializeField] private Sprite emptySprite;
        [Tooltip("이름 아래 한 줄 (Lv.n)")]
        [SerializeField] private TMP_Text subText;
        [Tooltip("비었을 때 보일 표시")]
        [SerializeField] private GameObject emptyMark;
        [SerializeField] private string emptyKey = "equip_empty";
        [Tooltip("상점 그림처럼 여백이 많은 가로 그림을 확대해 보여 준다")]
        [SerializeField] private bool fitItemIcon;

        public string Key { get; private set; }
        public bool IsEmpty => string.IsNullOrEmpty(Key);
        public event Action<EquipSlotView> Clicked;

        private void Awake()
        {
            if (button == null) button = GetComponent<Button>();
            if (button != null) button.onClick.AddListener(HandleClicked);

            if (IsEmpty) Clear();
        }

        private void OnDestroy()
        {
            if (button != null) button.onClick.RemoveListener(HandleClicked);
        }

        public void SetContent(Sprite icon, string desc, string sub, string key)
        {
            Key = key;
            if (iconImage != null)
            {
                if (fitItemIcon)
                {
                    StorageBookView.SetIcon(iconImage, icon);
                }
                else
                {
                    iconImage.sprite = icon;
                    iconImage.preserveAspect = true;
                    iconImage.enabled = icon != null;
                }
            }

            SetText(itemDesc, desc, CharacterBookFormat.Ink);
            SetText(subText, sub, CharacterBookFormat.Ink2);
            ApplyEmpty(false);
        }

        public void Clear()
        {
            Key = null;
            if (iconImage != null)
            {
                iconImage.sprite = null;
                iconImage.enabled = false;
            }

            SetText(itemDesc, itemDesc != null ? Loc.Get(emptyKey) : null, CharacterBookFormat.Gray);
            SetText(subText, string.Empty, CharacterBookFormat.Ink2);
            ApplyEmpty(true);
        }

        private void ApplyEmpty(bool empty)
        {
            if (background != null)
            {
                background.sprite = empty ? emptySprite : filledSprite;
                background.type = empty ? Image.Type.Simple : Image.Type.Sliced;
            }
            if (emptyMark != null) emptyMark.SetActive(empty);
        }

        private static void SetText(TMP_Text target, string value, Color color)
        {
            if (target == null) return;
            target.text = value;
            target.color = color;
        }

        private void HandleClicked() => Clicked?.Invoke(this);
    }
}
