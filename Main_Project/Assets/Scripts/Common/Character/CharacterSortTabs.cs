using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Colosseum.Character
{
    /// <summary>
    /// CharacterList 정렬 버튼 4개의 눌림 그림과 ▼/▲ 표시.
    /// 버튼 onClick(SortBy...)은 그대로 두고 표시만 맡는다.
    /// </summary>
    public class CharacterSortTabs : MonoBehaviour
    {
        [SerializeField] private CharacterList characterList;
        [Tooltip("Default, InjurySeverity, Rarity, Level 순서")]
        [SerializeField] private Image[] buttonImages = new Image[4];
        [SerializeField] private TMP_Text[] labels = new TMP_Text[4];
        [SerializeField] private string[] labelKeys = { "sort_default", "sort_injury", "sort_rarity", "sort_level" };
        [SerializeField] private Sprite normalSprite;
        [SerializeField] private Sprite selectedSprite;
        [SerializeField] private Color normalColor = new Color32(0x75, 0x4B, 0x22, 0xFF);
        [SerializeField] private Color selectedColor = new Color32(0x59, 0x2A, 0x16, 0xFF);

        private void OnEnable()
        {
            if (characterList != null) characterList.SortChanged += Refresh;
            Loc.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (characterList != null) characterList.SortChanged -= Refresh;
            Loc.Changed -= Refresh;
        }

        private void Refresh()
        {
            if (characterList == null) return;
            int current = (int)characterList.SortMode;

            for (int i = 0; i < buttonImages.Length; i++)
            {
                bool on = i == current;
                if (buttonImages[i] != null)
                {
                    Sprite sprite = on ? selectedSprite : normalSprite;
                    if (sprite != null) buttonImages[i].sprite = sprite;
                }

                if (i >= labels.Length || labels[i] == null || i >= labelKeys.Length) continue;
                string label = Loc.Get(labelKeys[i]);
                if (on && characterList.SortMode != CharacterSortMode.Default)
                    label += characterList.SortDescending ? " ▼" : " ▲";
                labels[i].SetText(label);
                labels[i].color = on ? selectedColor : normalColor;
            }
        }
    }
}
