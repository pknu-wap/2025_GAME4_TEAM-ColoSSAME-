using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StrategyBook
{
    /// <summary>배치판 한 칸</summary>
    public class StrategyTile : MonoBehaviour
    {
        [SerializeField] private Image background;
        [SerializeField] private RawImage portrait;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text infoText;
        [SerializeField] private Image injury;
        [SerializeField] private Image injuryIcon;
        [SerializeField] private Sprite[] injurySprites;
        [SerializeField] private TMP_Text fitText;
        [SerializeField] private GameObject plus;
        [SerializeField] private GameObject originFrame;
        [SerializeField] private GameObject okFrame;
        [SerializeField] private GameObject noFrame;
        [SerializeField] private GameObject pickedFrame;
        [SerializeField] private Color filledColor = Color.white;
        [SerializeField] private Color emptyColor = Color.white;

        public StrategyPointer Pointer => pointer != null ? pointer : pointer = GetComponent<StrategyPointer>();
        private StrategyPointer pointer;

        public struct Look
        {
            public StrategyUnit Unit;
            public bool Dragged;    // 이 칸의 용병을 끌고 있음
            public bool GoodFit;
            public bool CanPlace;   // 기록을 연 채 눌러서 배치할 수 있음
            public bool HoverOk;
            public bool HoverNo;
            public bool Picked;     // 기록을 보고 있는 용병
        }

        public void Show(Look look)
        {
            bool full = look.Unit != null && !look.Dragged;
            background.color = full ? filledColor : emptyColor;

            portrait.gameObject.SetActive(look.Unit != null);
            if (look.Unit != null) StrategyUnit.ApplyPortrait(portrait, look.Unit.Portrait);
            portrait.color = new Color(1f, 1f, 1f, look.Dragged ? .3f : 1f);

            nameText.gameObject.SetActive(full);
            infoText.gameObject.SetActive(full);
            if (full)
            {
                nameText.text = look.Unit.ShortName;
                infoText.text = look.Unit.ClassAndLevel;
            }
            StrategyNoteCard.ShowInjury(injury, injuryIcon, injurySprites, full ? look.Unit.Injury : 0);

            fitText.gameObject.SetActive(look.GoodFit && look.Unit == null && !look.HoverOk && !look.HoverNo);
            plus.SetActive(look.CanPlace && look.Unit == null);
            originFrame.SetActive(look.Dragged);
            okFrame.SetActive(look.HoverOk);
            noFrame.SetActive(look.HoverNo);
            pickedFrame.SetActive(look.Picked);
        }
    }
}
