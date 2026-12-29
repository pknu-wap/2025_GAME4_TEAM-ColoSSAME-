using System.Collections.Generic;
using BattleK.Scripts.Data.Stat;
using BattleK.UI.Book;
using Shop.Item;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 창고 페이지 (책 화면)
/// - 왼쪽 창고: 종류 탭 5개(전체·소모품·재료·장비·기타) + 정사각형 칸(아이콘·개수) + 쪽 넘김
/// - 오른쪽 물품 기록지: 머리(아이콘·이름·한 줄 설명) · ① 사용 효과 · ② 보관 · 아래 한 줄
/// - 칸 하위 이름으로 자동 탐색: IconMask/Icon, Badge, Badge/Count, Selected (칸 루트의 Button으로 선택)
/// - 아이콘은 IconMask(RectMask2D) 안에 맞춤: 정사각형은 꽉 차게, 여백 많은 가로 그림은 확대해 가운데만 보임
/// 보유 수는 user.inventory, 장착 수는 용병의 equippedItemId로 계산 (팀관리 장착 규칙과 같음)
/// </summary>
public class StorageBookView : MonoBehaviour
{
    private static readonly Color Ink = new Color32(0x59, 0x2A, 0x16, 0xFF);
    private static readonly Color Ink2 = new Color32(0x75, 0x4B, 0x22, 0xFF);
    private static readonly Color Gray = Colosseum.Character.CharacterBookFormat.Gray;
    private static readonly Color Win = new Color32(0x2E, 0x5E, 0x22, 0xFF);
    private static readonly Color EmptySlot = new Color(1f, 1f, 1f, .35f);
    private static readonly Color PickedSlot = new Color32(0xE6, 0xCF, 0xB0, 0xFF);

    // 탭 순서: 전체, 소모품, 재료, 장비, 기타
    private static readonly ItemCategory[] CategoryOrder =
        { ItemCategory.Potion, ItemCategory.Material, ItemCategory.Accessory, ItemCategory.Etc };

    private const int EtcTab = 4;
    private float tabsRight;
    private float tabGap;

    [Header("필수")]
    [SerializeField] private ItemDatabase itemDatabase;
    [SerializeField] private BuildingUpgradeManager upgradeManager; // 상점과 같은 할인 가격

    [Header("왼쪽 - 탭 (전체, 소모품, 재료, 장비, 기타)")]
    [SerializeField] private Button[] tabButtons;
    [SerializeField] private Sprite tabNormalSprite;
    [SerializeField] private Sprite tabPressedSprite;

    [Header("왼쪽 - 칸과 쪽 넘김")]
    [SerializeField] private Transform[] slots;
    [SerializeField] private Button prevButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private TMP_Text pageText;

    [Header("오른쪽 - 기록지")]
    [SerializeField] private GameObject recordRoot;
    [SerializeField] private GameObject emptyRoot;
    [SerializeField] private TMP_Text emptyTitle;

    [Header("머리")]
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text shortText;

    [Header("① 사용 효과")]
    [SerializeField] private TMP_Text categoryText;
    [SerializeField] private TMP_Text useText;
    [SerializeField] private TMP_Text effectText;

    [Header("② 보관 - 소모품·재료")]
    [SerializeField] private GameObject stockRoot;
    [SerializeField] private TMP_Text ownedText;
    [SerializeField] private TMP_Text priceText;

    [Header("② 보관 - 장비 (보유, 장착 중, 남은)")]
    [SerializeField] private GameObject gearRoot;
    [SerializeField] private TMP_Text[] gearValues;
    [SerializeField] private TMP_Text whoText;

    [Header("아래 한 줄")]
    [SerializeField] private TMP_Text noteText;

    private readonly List<SlotCache> slotCaches = new List<SlotCache>();
    private readonly List<ItemData> shown = new List<ItemData>();
    private BookPage bookPage;
    private int tab;
    private int page;
    private int selectedId = -1;

    private void Awake()
    {
        CacheSlots();
        if (tabButtons != null)
            for (int i = 0; i < tabButtons.Length; i++)
            {
                if (tabButtons[i] == null) continue;
                int idx = i;
                tabButtons[i].onClick.AddListener(() => SelectTab(idx));
            }
        if (prevButton != null) prevButton.onClick.AddListener(() => MovePage(-1));
        if (nextButton != null) nextButton.onClick.AddListener(() => MovePage(1));

        bookPage = GetComponentInParent<BookPage>();
        if (bookPage != null) bookPage.Opened += ResetView;
    }

    private void OnDestroy()
    {
        if (bookPage != null) bookPage.Opened -= ResetView;
    }

    private void OnEnable()
    {
        Loc.Changed += Refresh;
        ResetView();
    }

    private void OnDisable()
    {
        Loc.Changed -= Refresh;
    }

    // 들어오면 '전체' 탭 첫 쪽, 첫 물품이 골라져 있음 (상점에서 산 물품도 반영)
    private void ResetView()
    {
        tab = 0;
        page = 0;
        selectedId = -1;
        Refresh();
    }

    private void SelectTab(int index)
    {
        tab = index;
        page = 0;
        selectedId = -1;
        Refresh();
    }

    private void MovePage(int delta)
    {
        page += delta;
        selectedId = -1;
        Refresh();
    }

    private void SelectItem(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= shown.Count) return;
        selectedId = shown[slotIndex].id;
        Refresh();
    }

    // =============================
    // 칸 캐싱
    // =============================

    private void CacheSlots()
    {
        slotCaches.Clear();
        if (slots == null) return;
        for (int i = 0; i < slots.Length; i++)
        {
            var root = slots[i];
            var c = new SlotCache();
            if (root != null)
            {
                c.bg = root.GetComponent<Image>();
                c.icon = Find<Image>(root, "IconMask/Icon");
                c.badge = FindGO(root, "Badge");
                c.count = Find<TMP_Text>(root, "Badge/Count");
                c.selected = FindGO(root, "Selected");
                c.button = root.GetComponent<Button>();
                if (c.button != null)
                {
                    int idx = i;
                    c.button.onClick.AddListener(() => SelectItem(idx));
                }
            }
            slotCaches.Add(c);
        }
    }

    private static T Find<T>(Transform root, string path) where T : Component
    {
        var t = root.Find(path);
        return t != null ? t.GetComponent<T>() : null;
    }

    private static GameObject FindGO(Transform root, string path)
    {
        var t = root.Find(path);
        return t != null ? t.gameObject : null;
    }

    // =============================
    // 데이터
    // =============================

    private static User CurrentUser => UserManager.Instance != null ? UserManager.Instance.user : null;

    private static int GetOwned(User user, int id)
    {
        if (user?.inventory == null) return 0;
        return user.inventory.TryGetValue(id.ToString(), out int n) ? n : 0;
    }

    private static List<Unit> GetWearers(User user, int id)
    {
        var list = new List<Unit>();
        if (user?.myUnits == null) return list;
        foreach (var u in user.myUnits)
            if (u != null && u.equippedItemId == id) list.Add(u);
        return list;
    }

    private List<ItemData> GetItems(User user, int tabIndex)
    {
        var list = new List<ItemData>();
        if (user == null || itemDatabase == null) return list;
        foreach (var cat in CategoryOrder)
        {
            if (tabIndex > 0 && CategoryOrder[tabIndex - 1] != cat) continue;
            foreach (var d in InventoryQueryService.GetItemsByCategory(user.inventory, itemDatabase, cat))
                if (d.Count > 0) list.Add(d.Item);
        }
        return list;
    }

    // =============================
    // 갱신
    // =============================

    private void Refresh()
    {
        var user = CurrentUser;
        var all = GetItems(user, 0);
        var items = tab == 0 ? all : GetItems(user, tab);

        int per = Mathf.Max(1, slotCaches.Count);
        int pages = Mathf.Max(1, Mathf.CeilToInt(items.Count / (float)per));
        page = Mathf.Clamp(page, 0, pages - 1);

        shown.Clear();
        for (int i = page * per; i < items.Count && shown.Count < per; i++) shown.Add(items[i]);
        if (selectedId < 0 || shown.Find(x => x.id == selectedId) == null)
            selectedId = shown.Count > 0 ? shown[0].id : -1;

        LayoutTabs(GetItems(user, EtcTab).Count > 0);
        RefreshTabs();
        RefreshSlots(user);
        if (pageText != null) pageText.text = $"{page + 1} / {pages}";
        if (prevButton != null) prevButton.interactable = page > 0;
        if (nextButton != null) nextButton.interactable = page < pages - 1;

        var item = shown.Find(x => x.id == selectedId);
        RefreshRecord(user, item, all.Count == 0);
    }

    // 기타 물품이 없으면 '기타' 탭을 숨기고 나머지 탭이 그 자리까지 나눠 쓴다
    private void LayoutTabs(bool showEtc)
    {
        if (tabButtons == null || tabButtons.Length <= EtcTab) return;
        foreach (var b in tabButtons) if (b == null) return;

        var first = (RectTransform)tabButtons[0].transform;
        if (tabsRight <= 0f)
        {
            var last = (RectTransform)tabButtons[EtcTab].transform;
            tabsRight = last.anchoredPosition.x + last.sizeDelta.x;
            tabGap = ((RectTransform)tabButtons[1].transform).anchoredPosition.x - first.anchoredPosition.x - first.sizeDelta.x;
        }

        tabButtons[EtcTab].gameObject.SetActive(showEtc);
        int n = showEtc ? EtcTab + 1 : EtcTab;
        float left = first.anchoredPosition.x;
        float width = (tabsRight - left - tabGap * (n - 1)) / n;
        for (int i = 0; i < n; i++)
        {
            var rt = (RectTransform)tabButtons[i].transform;
            rt.anchoredPosition = new Vector2(left + i * (width + tabGap), rt.anchoredPosition.y);
            rt.sizeDelta = new Vector2(width, rt.sizeDelta.y);
        }
    }

    private void RefreshTabs()
    {
        if (tabButtons == null) return;
        for (int i = 0; i < tabButtons.Length; i++)
        {
            var b = tabButtons[i];
            if (b == null) continue;
            bool on = i == tab;
            var img = b.GetComponent<Image>();
            if (img != null && tabNormalSprite != null && tabPressedSprite != null)
                img.sprite = on ? tabPressedSprite : tabNormalSprite;
            var label = b.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.color = on ? Ink : Ink2;
        }
    }

    private void RefreshSlots(User user)
    {
        for (int i = 0; i < slotCaches.Count; i++)
        {
            var c = slotCaches[i];
            var item = i < shown.Count ? shown[i] : null;
            bool has = item != null;
            bool picked = has && item.id == selectedId;

            if (c.bg != null) c.bg.color = !has ? EmptySlot : picked ? PickedSlot : Color.white;
            if (c.button != null) c.button.interactable = has;
            if (c.icon != null)
            {
                SetIcon(c.icon, has ? item.icon : null);
            }
            if (c.badge != null) c.badge.SetActive(has);
            if (c.count != null && has) c.count.text = GetOwned(user, item.id).ToString();
            if (c.selected != null) c.selected.SetActive(picked);
        }
    }

    private void RefreshRecord(User user, ItemData item, bool storageEmpty)
    {
        if (recordRoot != null) recordRoot.SetActive(item != null);
        if (emptyRoot != null) emptyRoot.SetActive(item == null);
        if (item == null)
        {
            if (emptyTitle != null) emptyTitle.text = Loc.Get(storageEmpty ? "storage_empty" : "storage_empty_tab");
            return;
        }

        // 머리
        if (iconImage != null)
        {
            SetIcon(iconImage, item.icon);
        }
        if (nameText != null) nameText.text = Loc.ItemName(item);
        if (shortText != null) shortText.text = Loc.GetOr($"item_{item.id}_short", "");

        // ① 사용 효과
        if (categoryText != null) categoryText.text = Loc.Get(CategoryKey(item.category));
        if (useText != null) useText.text = Loc.Get(UseKey(item));
        if (effectText != null) effectText.text = Loc.ItemDescription(item);

        // ② 보관
        int owned = GetOwned(user, item.id);
        bool isGear = item.category == ItemCategory.Accessory;
        bool canEquip = isGear || item.category == ItemCategory.Potion;
        var wearers = canEquip ? GetWearers(user, item.id) : new List<Unit>();
        int free = Mathf.Max(0, owned - wearers.Count);

        if (stockRoot != null) stockRoot.SetActive(!isGear);
        if (gearRoot != null) gearRoot.SetActive(isGear);
        if (!isGear)
        {
            if (ownedText != null) ownedText.text = Loc.Get("storage_owned_count", owned);
            int price = upgradeManager != null ? upgradeManager.GetDiscountedShopPrice(item.price) : item.price;
            if (priceText != null) priceText.text = $"{price:N0} G";
        }
        else
        {
            int[] values = { owned, wearers.Count, free };
            if (gearValues != null)
                for (int i = 0; i < gearValues.Length && i < values.Length; i++)
                {
                    if (gearValues[i] == null) continue;
                    gearValues[i].text = values[i].ToString();
                    gearValues[i].color = i == 2 ? (free > 0 ? Win : Gray) : Ink;
                }
            if (whoText != null)
            {
                if (wearers.Count == 0)
                {
                    whoText.text = Loc.Get("storage_equipped_none");
                    whoText.color = Gray;
                }
                else
                {
                    var names = new List<string>();
                    foreach (var u in wearers) names.Add(Loc.UnitName(u.Id, u.UnitName));
                    whoText.text = Loc.Get("storage_equipped_by", string.Join(", ", names));
                    whoText.color = Ink2;
                }
            }
        }

        // 아래 한 줄
        if (noteText == null) return;
        if (!canEquip) { noteText.text = Loc.Get("storage_note_cannot_equip"); noteText.color = Ink2; }
        else if (free > 0) { noteText.text = Loc.Get("storage_note_more", free); noteText.color = Win; }
        else { noteText.text = Loc.Get("storage_note_all"); noteText.color = Ink2; }
    }

    // 상점 그림은 1408×736처럼 가로로 넓고 여백이 커서, 높이를 1.6배로 키워 가운데를 보여 준다 (상점 시안과 같은 방식)
    public static void SetIcon(Image img, Sprite sprite)
    {
        if (img == null) return;
        img.sprite = sprite;
        img.enabled = sprite != null;
        if (sprite == null) return;

        var rt = img.rectTransform;
        var box = rt.parent as RectTransform;
        if (box == null) return;
        float s = Mathf.Min(box.rect.width, box.rect.height);
        float aspect = sprite.rect.width / Mathf.Max(1f, sprite.rect.height);
        float h = aspect > 1.2f ? s * 1.6f : s;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(aspect > 1.2f ? h * aspect : s, h);
        img.preserveAspect = true;
    }

    public static string CategoryKey(ItemCategory c)
    {
        switch (c)
        {
            case ItemCategory.Potion: return "storage_cat_potion";
            case ItemCategory.Material: return "storage_cat_material";
            case ItemCategory.Accessory: return "storage_cat_gear";
            default: return "storage_cat_etc";
        }
    }

    public static string UseKey(ItemData item)
    {
        if (item.category == ItemCategory.Material) return "storage_use_material";
        return item.UseType == ItemUseType.PermanentAccessory ? "storage_use_perm" : "storage_use_battle";
    }

    private class SlotCache
    {
        public Image bg;
        public Image icon;
        public GameObject badge;
        public TMP_Text count;
        public GameObject selected;
        public Button button;
    }
}
