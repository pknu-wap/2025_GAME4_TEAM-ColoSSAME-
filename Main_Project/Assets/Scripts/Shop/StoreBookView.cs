using System.Collections.Generic;
using BattleK.UI.Book;
using Shop.Item;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 상점 페이지 (책 화면)
/// - 왼쪽 상점: 탭 4개(소모품·재료·장비·뽑기) + 줄 목록 5줄(아이콘·이름·가격·한 줄 설명·보유) + 쪽 넘김
///   뽑기 탭은 줄 목록 대신 큰 상자 카드와 최근 뽑기 결과 5줄
/// - 오른쪽 구매 기록지: 머리 · ① 사용 효과(뽑기: 나올 수 있는 것과 확률) · ② 구매(개당 가격·보유·구매 수량·합계·구매 후 골드·구매하기) · 아래 한 줄
/// - 구매는 ShopController.TryBuyMany, 뽑기는 ShopController.TryGachaRoll을 횟수만큼 부른다
/// - 줄 하위 이름으로 자동 탐색: IconMask/Icon, Name, Short, Owned, PriceBox/Price, Selected (줄 루트의 Button으로 선택)
/// </summary>
public class StoreBookView : MonoBehaviour
{
    private static readonly Color Ink = new Color32(0x59, 0x2A, 0x16, 0xFF);
    private static readonly Color Ink2 = new Color32(0x75, 0x4B, 0x22, 0xFF);
    private static readonly Color Gray = Colosseum.Character.CharacterBookFormat.Gray;
    private static readonly Color Win = new Color32(0x2E, 0x5E, 0x22, 0xFF);
    private static readonly Color Lose = new Color32(0x7E, 0x20, 0x20, 0xFF);
    private static readonly Color Gold = new Color32(0x84, 0x3C, 0x0C, 0xFF);
    private static readonly Color EmptyRow = new Color(1f, 1f, 1f, .3f);
    private static readonly Color PickedRow = new Color32(0xE6, 0xCF, 0xB0, 0xFF);
    private const int GachaTab = 3;
    private const int MaxCount = 99;

    // 탭 순서: 소모품, 재료, 장비 (+ 뽑기)
    private static readonly ItemCategory[] CategoryOrder =
        { ItemCategory.Potion, ItemCategory.Material, ItemCategory.Accessory };

    // 진열에서 빼는 물품: 0 = 빈 뽑기 물품, 11 = 강화석 이름 중복 (데이터는 그대로)
    private static readonly HashSet<int> Hidden = new HashSet<int> { 0, 11 };

    [Header("필수")]
    [SerializeField] private ItemDatabase itemDatabase;
    [SerializeField] private ShopController shop;
    [SerializeField] private Sprite gachaSprite;
    [SerializeField] private Sprite coinSprite;

    [Header("왼쪽 - 탭 (소모품, 재료, 장비, 뽑기)")]
    [SerializeField] private Button[] tabButtons;
    [SerializeField] private Sprite tabNormalSprite;
    [SerializeField] private Sprite tabPressedSprite;

    [Header("왼쪽 - 줄 목록과 쪽 넘김")]
    [SerializeField] private GameObject listRoot;
    [SerializeField] private Transform[] rows;
    [SerializeField] private Button prevButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private TMP_Text pageText;

    [Header("왼쪽 - 뽑기 (상자 카드 + 최근 결과)")]
    [SerializeField] private GameObject gachaRoot;
    [SerializeField] private Transform[] historyRows; // Coin, IconMask/Icon, Name, Rate
    [SerializeField] private TMP_Text historyEmpty;

    [Header("오른쪽 - 머리")]
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text shortText;

    [Header("① 사용 효과 / 나올 수 있는 것")]
    [SerializeField] private TMP_Text section1Title;
    [SerializeField] private GameObject effectRoot;
    [SerializeField] private TMP_Text categoryText;
    [SerializeField] private TMP_Text useText;
    [SerializeField] private TMP_Text effectText;
    [SerializeField] private GameObject oddsRoot;
    [SerializeField] private Transform[] oddsRows; // Coin, IconMask/Icon, Name, Rate

    [Header("② 구매")]
    [SerializeField] private TMP_Text section2Title;
    [SerializeField] private TMP_Text priceText;
    [SerializeField] private TMP_Text ownedText;
    [SerializeField] private TMP_Text amountLabel;
    [SerializeField] private Button countZeroButton;
    [SerializeField] private Button countDownButton;
    [SerializeField] private Button countUpButton;
    [SerializeField] private Button countMaxButton;
    [SerializeField] private TMP_InputField countInput;
    [SerializeField] private NumberDrag countDrag;
    [SerializeField] private TMP_Text totalText;
    [SerializeField] private TMP_Text afterLabel;
    [SerializeField] private TMP_Text afterText;
    [SerializeField] private Button buyButton;
    [SerializeField] private TMP_Text buyLabel;

    [Header("아래 한 줄")]
    [SerializeField] private TMP_Text noteText;

    private readonly List<ItemData> shown = new List<ItemData>();
    private readonly List<GachaResult> history = new List<GachaResult>();
    private BookPage bookPage;
    private int tab;
    private int page;
    private int selectedId = -1;
    private int count = 1;
    private string note;
    private Color noteColor;

    private void Awake()
    {
        if (tabButtons != null)
            for (int i = 0; i < tabButtons.Length; i++)
            {
                if (tabButtons[i] == null) continue;
                int idx = i;
                tabButtons[i].onClick.AddListener(() => SelectTab(idx));
            }
        if (rows != null)
            for (int i = 0; i < rows.Length; i++)
            {
                var b = rows[i] != null ? rows[i].GetComponent<Button>() : null;
                if (b == null) continue;
                int idx = i;
                b.onClick.AddListener(() => SelectRow(idx));
            }
        if (prevButton != null) prevButton.onClick.AddListener(() => MovePage(-1));
        if (nextButton != null) nextButton.onClick.AddListener(() => MovePage(1));
        if (countZeroButton != null) countZeroButton.onClick.AddListener(() => SetCount(0));
        if (countDownButton != null) countDownButton.onClick.AddListener(() => SetCount(count - 1));
        if (countUpButton != null) countUpButton.onClick.AddListener(() => SetCount(count + 1));
        if (countMaxButton != null) countMaxButton.onClick.AddListener(() => SetCount(MaxAffordable()));
        if (countDrag != null) countDrag.Bind(() => count, SetCount);
        if (countInput != null)
        {
            countInput.contentType = TMP_InputField.ContentType.IntegerNumber;
            countInput.onEndEdit.AddListener(v => { int n; SetCount(int.TryParse(v, out n) ? n : count); });
        }
        if (buyButton != null) buyButton.onClick.AddListener(OnBuy);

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

    // 들어오면 소모품 탭 첫 쪽, 첫 물품이 골라져 있음
    private void ResetView()
    {
        tab = 0;
        page = 0;
        selectedId = -1;
        count = 1;
        note = null;
        Refresh();
    }

    private void SelectTab(int index)
    {
        tab = index;
        page = 0;
        selectedId = -1;
        count = 1;
        note = null;
        Refresh();
    }

    private void MovePage(int delta)
    {
        page += delta;
        selectedId = -1;
        count = 1;
        note = null;
        Refresh();
    }

    private void SelectRow(int index)
    {
        if (index < 0 || index >= shown.Count) return;
        selectedId = shown[index].id;
        count = 1;
        note = null;
        Refresh();
    }

    private void SetCount(int n)
    {
        count = Mathf.Clamp(n, 0, Mathf.Max(0, MaxAffordable()));
        Refresh();
    }

    // =============================
    // 데이터
    // =============================

    private static User CurrentUser => UserManager.Instance != null ? UserManager.Instance.user : null;
    private static int Money => CurrentUser != null ? CurrentUser.money : 0;
    private bool IsGacha => tab == GachaTab;

    private static int GetOwned(int id)
    {
        var user = CurrentUser;
        if (user?.inventory == null) return 0;
        return user.inventory.TryGetValue(id.ToString(), out int n) ? n : 0;
    }

    private List<ItemData> GetItems(int tabIndex)
    {
        var list = new List<ItemData>();
        if (itemDatabase == null || tabIndex < 0 || tabIndex >= CategoryOrder.Length) return list;
        foreach (var d in itemDatabase.items)
            if (d != null && d.category == CategoryOrder[tabIndex] && !Hidden.Contains(d.id)) list.Add(d);
        return list;
    }

    private BuildingUpgradeManager Upgrade => shop != null ? shop.upgradeManager : null;

    private int PriceOf(ItemData item)
    {
        if (item == null) return 0;
        return Upgrade != null ? Upgrade.GetDiscountedShopPrice(item.price) : Mathf.Max(1, item.price);
    }

    private int UnitPrice()
    {
        if (IsGacha) return shop != null ? shop.gachaCost : 200;
        return PriceOf(itemDatabase != null ? itemDatabase.GetById(selectedId) : null);
    }

    private int MaxAffordable()
    {
        int p = UnitPrice();
        return p <= 0 ? 0 : Mathf.Min(MaxCount, Money / p);
    }

    // =============================
    // 구매 · 뽑기
    // =============================

    private void OnBuy()
    {
        if (shop == null || count < 1) return;
        if (IsGacha)
        {
            int gold = 0;
            var items = new Dictionary<int, int>();
            int done = 0;
            for (int i = 0; i < count; i++)
            {
                if (!shop.TryGachaRoll()) break;
                var r = shop.LastGachaResult;
                history.Add(r);
                if (r.isItem) { items.TryGetValue(r.itemId, out int c); items[r.itemId] = c + r.itemCount; }
                else gold += r.goldAmount;
                done++;
            }
            while (history.Count > 20) history.RemoveAt(0);
            if (done > 0)
            {
                // 한 줄에 안 들어가면 이름을 마지막 낱말로 줄인다 (회복의 열매 → 열매)
                string text = Loc.Get("shop_result_got", GachaSummary(gold, items, false));
                if (noteText != null && noteText.GetPreferredValues(text, 9999f, 9999f).x > noteText.rectTransform.rect.width)
                    text = GachaSummary(gold, items, true);
                SetNote(text, Win);
            }
        }
        else
        {
            int n = count;
            if (shop.TryBuyMany(selectedId, UnitPrice(), n))
                SetNote(Loc.Get("shop_result_bought", n), Win);
        }
        count = 1;
        Refresh();
    }

    // 물건 종류만 남긴 이름 (회복의 열매 → 열매, Fruit of Recovery → Fruit, Upgrade Stone → Stone)
    private static string ShortItemName(string itemName)
    {
        int of = itemName.IndexOf(" of ", System.StringComparison.Ordinal);
        if (of > 0) itemName = itemName.Substring(0, of);
        return itemName.Substring(itemName.LastIndexOf(' ') + 1);
    }

    private string GachaSummary(int gold, Dictionary<int, int> items, bool shortNames)
    {
        var parts = new List<string>();
        if (gold > 0) parts.Add($"{gold:N0} G");
        foreach (var kv in items)
        {
            string itemName = Loc.ItemName(itemDatabase.GetById(kv.Key));
            if (shortNames) itemName = ShortItemName(itemName);
            parts.Add($"{itemName} x{kv.Value}");
        }
        return string.Join(", ", parts);
    }

    private void SetNote(string text, Color color)
    {
        note = text;
        noteColor = color;
    }

    // =============================
    // 갱신
    // =============================

    private void Refresh()
    {
        RefreshTabs();
        if (listRoot != null) listRoot.SetActive(!IsGacha);
        if (gachaRoot != null) gachaRoot.SetActive(IsGacha);

        ItemData item = null;
        if (IsGacha)
        {
            shown.Clear();
            RefreshHistory();
        }
        else
        {
            var items = GetItems(tab);
            int per = Mathf.Max(1, rows != null ? rows.Length : 1);
            int pages = Mathf.Max(1, Mathf.CeilToInt(items.Count / (float)per));
            page = Mathf.Clamp(page, 0, pages - 1);
            shown.Clear();
            for (int i = page * per; i < items.Count && shown.Count < per; i++) shown.Add(items[i]);
            if (selectedId < 0 || shown.Find(x => x.id == selectedId) == null)
                selectedId = shown.Count > 0 ? shown[0].id : -1;
            item = shown.Find(x => x.id == selectedId);
            RefreshRows();
            if (pageText != null) pageText.text = $"{page + 1} / {pages}";
            if (prevButton != null) prevButton.interactable = page > 0;
            if (nextButton != null) nextButton.interactable = page < pages - 1;
        }

        RefreshRecord(item);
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

    private void RefreshRows()
    {
        if (rows == null) return;
        int money = Money;
        for (int i = 0; i < rows.Length; i++)
        {
            var r = rows[i];
            if (r == null) continue;
            var item = i < shown.Count ? shown[i] : null;
            bool has = item != null;
            bool picked = has && item.id == selectedId;

            var bg = r.GetComponent<Image>();
            if (bg != null) bg.color = !has ? EmptyRow : picked ? PickedRow : Color.white;
            var btn = r.GetComponent<Button>();
            if (btn != null) btn.interactable = has;
            SetActive(r, "IconBox", has);
            SetActive(r, "IconMask", has);
            SetActive(r, "Name", has);
            SetActive(r, "Short", has);
            SetActive(r, "Owned", has);
            SetActive(r, "PriceBox", has);
            SetActive(r, "Selected", picked);
            if (!has) continue;

            SetIcon(Find<Image>(r, "IconMask/Icon"), item.icon);
            SetText(r, "Name", Loc.ItemName(item));
            SetText(r, "Short", Loc.GetOr($"item_{item.id}_short", ""));
            SetText(r, "Owned", Loc.Get("shop_owned_short", GetOwned(item.id)));
            // 고른 줄은 바탕이 어두워서 보조 글자도 진하게
            var shortLine = Find<TMP_Text>(r, "Short");
            if (shortLine != null) shortLine.color = picked ? Ink : Ink2;
            var ownedLine = Find<TMP_Text>(r, "Owned");
            if (ownedLine != null) ownedLine.color = picked ? Ink : Gray;
            int price = PriceOf(item);
            var pt = Find<TMP_Text>(r, "PriceBox/Price");
            if (pt != null) { pt.text = $"{price:N0} G"; pt.color = money >= price ? Ink : Lose; }
        }
    }

    private void RefreshHistory()
    {
        int n = 0;
        if (historyRows != null)
            for (int i = 0; i < historyRows.Length; i++)
            {
                var r = historyRows[i];
                if (r == null) continue;
                int idx = history.Count - 1 - i;
                bool has = idx >= 0;
                r.gameObject.SetActive(has);
                if (!has) continue;
                n++;
                FillReward(r, history[idx]);
            }
        if (historyEmpty != null) historyEmpty.gameObject.SetActive(n == 0);
    }

    // 보상 한 줄: 골드면 동전 + "n G", 물품이면 아이콘 + 이름. 확률은 뽑기 표 가중치로 계산
    private void FillReward(Transform r, GachaResult res)
    {
        SetActive(r, "Coin", !res.isItem);
        SetActive(r, "IconMask", res.isItem);
        if (res.isItem)
        {
            var d = itemDatabase != null ? itemDatabase.GetById(res.itemId) : null;
            SetIcon(Find<Image>(r, "IconMask/Icon"), d != null ? d.icon : null);
            string itemName = d != null ? Loc.ItemName(d) : $"#{res.itemId}";
            // 칸이 좁아 이름이 넘치면 짧은 이름을 보여 준다
            var nameText = Find<TMP_Text>(r, "Name");
            if (nameText != null && nameText.GetPreferredValues(itemName).x > nameText.rectTransform.rect.width)
                itemName = ShortItemName(itemName);
            SetText(r, "Name", itemName);
        }
        else SetText(r, "Name", $"{res.goldAmount:N0} G");
        SetText(r, "Rate", RateText(res));
    }

    private string RateText(GachaResult res)
    {
        var table = shop != null ? shop.gachaTable : null;
        if (table == null || table.entries == null) return "";
        int total = 0, w = 0;
        foreach (var e in table.entries)
        {
            if (e == null || e.weight <= 0) continue;
            total += e.weight;
            bool same = res.isItem
                ? e.rewardType == GachaTableSO.RewardType.Item && e.itemId == res.itemId
                : e.rewardType == GachaTableSO.RewardType.Money && e.goldAmount == res.goldAmount;
            if (same) w += e.weight;
        }
        return total > 0 ? $"{Mathf.RoundToInt(w * 100f / total)}%" : "";
    }

    private void RefreshRecord(ItemData item)
    {
        bool gacha = IsGacha;
        int money = Money;
        int unit = UnitPrice();
        int maxN = MaxAffordable();
        count = Mathf.Clamp(count, 0, Mathf.Max(maxN, 1));
        int total = unit * count;
        bool shortGold = count > 0 && money < total;

        // 머리
        if (gacha)
        {
            SetIcon(iconImage, gachaSprite);
            if (nameText != null) nameText.text = Loc.Get("shop_gacha_name");
            if (shortText != null) shortText.text = Loc.Get("shop_gacha_short");
        }
        else
        {
            SetIcon(iconImage, item != null ? item.icon : null);
            if (nameText != null) nameText.text = Loc.ItemName(item);
            if (shortText != null) shortText.text = item != null ? Loc.GetOr($"item_{item.id}_short", "") : "";
        }

        // ① 사용 효과 / 나올 수 있는 것
        if (section1Title != null) section1Title.text = Loc.Get(gacha ? "shop_odds" : "storage_effect");
        if (effectRoot != null) effectRoot.SetActive(!gacha);
        if (oddsRoot != null) oddsRoot.SetActive(gacha);
        if (gacha) RefreshOdds();
        else if (item != null)
        {
            if (categoryText != null) categoryText.text = Loc.Get(CategoryKey(item.category));
            if (useText != null) useText.text = Loc.Get(UseKey(item));
            if (effectText != null) effectText.text = Loc.ItemDescription(item);
        }

        // ② 구매
        if (section2Title != null) section2Title.text = Loc.Get(gacha ? "shop_section_gacha" : "shop_section_buy");
        if (priceText != null)
        {
            int basePrice = gacha ? unit : (item != null ? item.price : 0);
            string p = $"<color=#592A16>{unit:N0} G</color>";
            if (!gacha && unit < basePrice)
            {
                int rate = Mathf.RoundToInt((1f - unit / (float)basePrice) * 100f);
                p = $"<color=#5E5044><s>{basePrice:N0}</s></color> {p} <color=#2E5E22>-{rate}%</color>";
            }
            if (gacha) p += $" <color=#5E5044>· {Loc.Get("shop_no_discount")}</color>";
            priceText.text = p;
        }
        if (ownedText != null)
        {
            ownedText.gameObject.SetActive(!gacha);
            if (!gacha && item != null) ownedText.text = Loc.Get("shop_owned", GetOwned(item.id));
        }
        if (amountLabel != null) amountLabel.text = Loc.Get(gacha ? "shop_count_gacha" : "shop_count_buy");
        if (countInput != null && !countInput.isFocused) countInput.SetTextWithoutNotify(count.ToString());
        if (countZeroButton != null) countZeroButton.interactable = count > 0;
        if (countDownButton != null) countDownButton.interactable = count > 0;
        if (countUpButton != null) countUpButton.interactable = count < maxN;
        if (countMaxButton != null) countMaxButton.interactable = count < maxN;
        if (totalText != null) { totalText.text = $"{total:N0} G"; totalText.color = shortGold ? Lose : Gold; }
        if (afterLabel != null) afterLabel.text = Loc.Get(gacha ? "shop_after_gacha" : "shop_after_buy");
        if (afterText != null)
        {
            afterText.text = shortGold ? Loc.Get("shop_short", (total - money).ToString("N0")) : $"{money - total:N0} G";
            afterText.color = shortGold ? Lose : Ink;
        }
        if (buyButton != null) buyButton.interactable = count > 0 && !shortGold && (gacha || item != null);
        if (buyLabel != null)
        {
            string key = gacha ? "shop_gacha_button" : "shop_buy_button";
            buyLabel.text = count > 1 ? Loc.Get(key + "_n", count) : Loc.Get(key);
        }

        // 아래 한 줄
        if (noteText == null) return;
        if (note != null) { noteText.text = note; noteText.color = noteColor; }
        else if (shortGold) { noteText.text = Loc.Get("shop_note_short"); noteText.color = Gray; }
        else { noteText.text = Loc.Get(gacha ? "shop_note_gacha" : "shop_note_buy"); noteText.color = Gray; }
    }

    private void RefreshOdds()
    {
        var table = shop != null ? shop.gachaTable : null;
        int i = 0;
        if (table != null && table.entries != null && oddsRows != null)
            foreach (var e in table.entries)
            {
                if (e == null || e.weight <= 0 || i >= oddsRows.Length) continue;
                var r = oddsRows[i++];
                if (r == null) continue;
                r.gameObject.SetActive(true);
                var res = e.rewardType == GachaTableSO.RewardType.Item
                    ? GachaResult.Item(e.itemId, Mathf.Max(1, e.itemCount))
                    : GachaResult.Money(e.goldAmount);
                FillReward(r, res);
            }
        if (oddsRows != null)
            for (; i < oddsRows.Length; i++)
                if (oddsRows[i] != null) oddsRows[i].gameObject.SetActive(false);
    }

    // =============================
    // 도우미
    // =============================

    private static T Find<T>(Transform root, string path) where T : Component
    {
        var t = root.Find(path);
        return t != null ? t.GetComponent<T>() : null;
    }

    private static void SetActive(Transform root, string path, bool on)
    {
        var t = root.Find(path);
        if (t != null && t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
    }

    private static void SetText(Transform root, string path, string text)
    {
        var t = Find<TMP_Text>(root, path);
        if (t != null) t.text = text;
    }

    // 창고와 같은 방식: 가로로 넓은 상점 그림은 높이를 1.6배로 키워 가운데를 보여 준다
    private static void SetIcon(Image img, Sprite sprite)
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

    private static string CategoryKey(ItemCategory c)
    {
        switch (c)
        {
            case ItemCategory.Potion: return "storage_cat_potion";
            case ItemCategory.Material: return "storage_cat_material";
            case ItemCategory.Accessory: return "storage_cat_gear";
            default: return "storage_cat_etc";
        }
    }

    private static string UseKey(ItemData item)
    {
        if (item.category == ItemCategory.Material) return "storage_use_material";
        return item.UseType == ItemUseType.PermanentAccessory ? "storage_use_perm" : "storage_use_battle";
    }
}
