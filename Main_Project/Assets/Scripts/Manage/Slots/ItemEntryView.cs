using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TeamManage
{
    /// <summary>아이템 칸. 누르면 장착, 꾹 누르면 상세. 물품이 없으면 빈 칸으로 남는다.</summary>
    public class ItemEntryView : MonoBehaviour, ISlotView<ItemEntryData>
    {
        private static readonly Color EmptySlot = new Color(1f, 1f, 1f, .35f);
        private static readonly Color BusySlot = new Color(.7f, .7f, .7f, 1f);
        private static readonly Color EquippedSlot = new Color(1f, .9f, .66f, 1f);
        private static readonly Color BusyIcon = new Color(.55f, .55f, .55f, 1f);

        [SerializeField] private Image background;
        [Tooltip("물품이 있을 때만 켜지는 내용")]
        [SerializeField] private GameObject content;
        [SerializeField] private Image iconImage;
        [SerializeField] private TMP_Text countText;
        [SerializeField] private GameObject equippedMark;
        [Tooltip("남은 것이 없고 다른 용병이 쓰는 중일 때")]
        [SerializeField] private GameObject lockedMark;
        [SerializeField] private Button button;
        [SerializeField] private LongPress longPress;

        public int ItemId { get; private set; } = EquipmentService.NoItem;
        public event Action<ItemEntryView> Clicked;
        public event Action<ItemEntryView> LongPressed;

        private void Awake()
        {
            button.onClick.AddListener(HandleClicked);
            if (longPress != null) longPress.Pressed += HandleLongPressed;
        }

        private void OnDestroy()
        {
            if (button != null) button.onClick.RemoveListener(HandleClicked);
            if (longPress != null) longPress.Pressed -= HandleLongPressed;
        }

        public void SetItem(ItemEntryData data)
        {
            ItemId = data.Item.id;
            content.SetActive(true);

            StorageBookView.SetIcon(iconImage, data.Item.icon);
            iconImage.color = data.Selectable ? Color.white : BusyIcon;
            background.color = !data.Selectable ? BusySlot : data.EquippedByCurrentUnit ? EquippedSlot : Color.white;
            countText.text = data.OwnedCount.ToString();

            equippedMark.SetActive(data.EquippedByCurrentUnit);
            lockedMark.SetActive(!data.Selectable);
            button.interactable = true;
        }

        public void Clear()
        {
            ItemId = EquipmentService.NoItem;
            content.SetActive(false);
            background.color = EmptySlot;
            button.interactable = false;
        }

        private void HandleClicked()
        {
            if (ItemId != EquipmentService.NoItem) Clicked?.Invoke(this);
        }

        private void HandleLongPressed()
        {
            if (ItemId != EquipmentService.NoItem) LongPressed?.Invoke(this);
        }
    }
}
