using System.Collections.Generic;
using BattleK.Scripts.Data.Stat;
using BattleK.UI.Book;
using Colosseum.Character;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TeamManage
{
    public class ItemPage : BookPage
    {
        [Header("왼쪽 페이지")]
        [SerializeField] private EquippedPanel equippedPanel;

        [Header("오른쪽 페이지 - 목록")]
        [SerializeField] private GameObject listRoot;
        [SerializeField] private ItemEntryView[] itemEntries;
        [Tooltip("분류 버튼: 전체, 그다음은 displayCategories 순서")]
        [SerializeField] private Button[] categoryButtons;
        [SerializeField] private Sprite categoryNormalSprite;
        [SerializeField] private Sprite categorySelectedSprite;
        [Tooltip("한 쪽에 다 들어가면 숨긴다")]
        [SerializeField] private GameObject pagerRoot;
        [SerializeField] private Button prevPageButton;
        [SerializeField] private Button nextPageButton;

        [Header("오른쪽 페이지 - 상세")]
        [SerializeField] private ItemDetailPanel detailPanel;

        [Header("아이템 데이터")]
        [SerializeField] private ItemDatabase itemDatabase;
        [Tooltip("장착할 수 있는 카테고리")]
        [SerializeField] private List<ItemCategory> displayCategories = new List<ItemCategory>();

        [Header("아래 한 줄")]
        [SerializeField] private TMP_Text messageText;

        private readonly List<ItemCategory> filter = new List<ItemCategory>();
        private List<ItemEntryData> entries = new List<ItemEntryData>();
        private PagedSlotFiller<ItemEntryData> pager;
        private TeamManageController controller;
        private int category;
        private int detailItemId = EquipmentService.NoItem;
        private bool collected;
        private bool isOpen;

        private TeamManageController Controller
        {
            get
            {
                if (controller == null) controller = GetComponentInParent<TeamManageController>(true);
                return controller;
            }
        }

        private Unit SelectedUnit => Controller != null ? Controller.SelectedUnit : null;

        private bool IsDetailOpen => detailItemId != EquipmentService.NoItem;

        protected override void OnPageOpened()
        {
            isOpen = true;
            category = 0;
            detailItemId = EquipmentService.NoItem;
            Subscribe(true);
            SetMessage(string.Empty);
            Refresh(false);
        }

        protected override void OnPageClosed()
        {
            isOpen = false;
            Subscribe(false);
        }

        private void OnDestroy()
        {
            Subscribe(false);
            if (!collected) return;

            foreach (ItemEntryView entry in itemEntries)
            {
                if (entry == null) continue;
                entry.Clicked -= HandleEntryClicked;
                entry.LongPressed -= HandleEntryLongPressed;
            }
        }

        private void Subscribe(bool on)
        {
            Loc.Changed -= HandleLanguageChanged;
            if (on) Loc.Changed += HandleLanguageChanged;
            if (Controller == null) return;

            Controller.EquipmentChanged -= HandleUnitChanged;
            Controller.UnitStepped -= HandleUnitChanged;
            Controller.MessageRaised -= SetMessage;
            if (!on) return;

            Controller.EquipmentChanged += HandleUnitChanged;
            Controller.UnitStepped += HandleUnitChanged;
            Controller.MessageRaised += SetMessage;
        }

        private void HandleUnitChanged(Unit unit)
        {
            if (isOpen) Refresh(true);
        }

        private void HandleLanguageChanged()
        {
            if (!isOpen) return;
            SetMessage(string.Empty);
            Refresh(true);
        }

        // 알릴 것이 없으면 사용 방법을 보여 준다.
        private void SetMessage(string message)
        {
            bool hint = string.IsNullOrEmpty(message);
            SetMessage(hint ? Loc.Get("manage_hint_item") : message, hint ? CharacterBookFormat.Ink2 : CharacterBookFormat.Lose);
        }

        private void SetMessage(string message, Color color)
        {
            if (messageText == null) return;
            messageText.text = message;
            messageText.color = color;
        }

        private void Refresh(bool keepPage)
        {
            EnsureCollected();

            Unit unit = SelectedUnit;
            equippedPanel.Show(Controller, unit);

            filter.Clear();
            if (category == 0) filter.AddRange(displayCategories);
            else filter.Add(displayCategories[category - 1]);

            entries = unit != null && UserManager.Instance != null
                ? EquipmentService.BuildItemEntries(UserManager.Instance.user, unit, itemDatabase, filter)
                : new List<ItemEntryData>();
            pager.SetItems(entries, keepPage);
            pagerRoot.SetActive(entries.Count > itemEntries.Length);

            for (int i = 0; i < categoryButtons.Length; i++)
                categoryButtons[i].image.sprite = i == category ? categorySelectedSprite : categoryNormalSprite;

            int index = entries.FindIndex(e => e.Item.id == detailItemId);
            if (index < 0) detailItemId = EquipmentService.NoItem;
            listRoot.SetActive(!IsDetailOpen);
            detailPanel.gameObject.SetActive(IsDetailOpen);
            if (IsDetailOpen) detailPanel.Show(unit, entries[index], index, entries.Count);
        }

        private void SelectCategory(int index)
        {
            category = index;
            SetMessage(string.Empty);
            Refresh(false);
        }

        private void ToggleItem(int itemId)
        {
            Unit unit = SelectedUnit;
            if (unit == null || UserManager.Instance == null) return;

            EquipResult result = EquipmentService.ToggleItem(UserManager.Instance.user, unit, itemId);
            Controller.CommitEquipment(unit, result);

            string itemName = Loc.ItemName(itemDatabase.GetById(itemId));
            if (result == EquipResult.Equipped)
                SetMessage(Loc.Get("manage_msg_on", itemName), CharacterBookFormat.Win);
            else if (result == EquipResult.Unequipped)
                SetMessage(Loc.Get("manage_msg_off", itemName), CharacterBookFormat.Ink2);
        }

        private void OpenDetail(int itemId)
        {
            detailItemId = itemId;
            SetMessage(string.Empty);
            Refresh(true);
        }

        private void StepDetail(int step)
        {
            int index = entries.FindIndex(e => e.Item.id == detailItemId);
            if (index >= 0) OpenDetail(entries[(index + step + entries.Count) % entries.Count].Item.id);
        }

        private void HandleEntryClicked(ItemEntryView entry) => ToggleItem(entry.ItemId);

        private void HandleEntryLongPressed(ItemEntryView entry) => OpenDetail(entry.ItemId);

        private void EnsureCollected()
        {
            if (collected) return;

            foreach (ItemEntryView entry in itemEntries)
            {
                entry.Clicked += HandleEntryClicked;
                entry.LongPressed += HandleEntryLongPressed;
            }

            pager = new PagedSlotFiller<ItemEntryData>(itemEntries);
            prevPageButton.onClick.AddListener(pager.PrevPage);
            nextPageButton.onClick.AddListener(pager.NextPage);

            for (int i = 0; i < categoryButtons.Length; i++)
            {
                int index = i;
                categoryButtons[i].onClick.AddListener(() => SelectCategory(index));
            }

            detailPanel.ListRequested += () => OpenDetail(EquipmentService.NoItem);
            detailPanel.StepRequested += StepDetail;
            detailPanel.EquipRequested += () => ToggleItem(detailItemId);

            collected = true;
        }
    }
}
