using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ending
{
    /// <summary>책의 오른쪽 쪽: 라운드별 승패 한 줄, 용병이 쓴 글, 다른 용병이 붙인 쪽지</summary>
    public class EndingNotePage : MonoBehaviour
    {
        [SerializeField] private TMP_Text roundText;
        [SerializeField] private RectTransform chipArea;
        [SerializeField] private Image chip;          // 라운드 하나. 복제해서 쓴다
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private TMP_Text authorText;
        [SerializeField] private RectTransform slip;
        [SerializeField] private TMP_Text replyText;
        [SerializeField] private GameObject stain;

        private static readonly Color WinColor = new Color32(168, 35, 28, 255);
        private static readonly Color LoseColor = new Color32(109, 90, 76, 255);
        private static readonly Color DrawColor = new Color32(168, 129, 74, 255);

        private readonly List<Image> chips = new();

        public void Fill(LeagueStory story, Moment moment, string body, string author, string reply, string replier, int order)
        {
            roundText.text = LeagueEnding.RoundLabel(moment.PageFrom, moment.PageTo);
            FillChips(story, moment);
            bodyText.text = body;
            authorText.text = "- " + author;
            replyText.text = reply + "\n- " + replier;
            slip.localEulerAngles = new Vector3(0f, 0f, order % 2 == 0 ? 3f : -2.3f);
            stain.SetActive(order % 3 == 2);
        }

        /// <summary>쓴 사람을 본문 바로 아래에 놓는다. 꺼져 있는 글자는 높이를 잴 수 없어 켜진 뒤에 부른다.</summary>
        public void PlaceAuthor()
        {
            float height = bodyText.GetPreferredValues(bodyText.text, bodyText.rectTransform.rect.width, 0f).y;
            RectTransform author = authorText.rectTransform;
            author.anchoredPosition = new Vector2(author.anchoredPosition.x, bodyText.rectTransform.anchoredPosition.y - height - 10f);
        }

        private void FillChips(LeagueStory story, Moment moment)
        {
            chip.gameObject.SetActive(false);
            int count = moment.PageTo - moment.PageFrom + 1;
            // 6칸까지는 한 줄로 크게, 더 많으면 줄을 나눠 작게
            int columns = count <= 6 ? 6 : Mathf.Max(9, Mathf.CeilToInt(count / 2f)), rows = Mathf.CeilToInt((float)count / columns);
            float gap = 8f, height = (chipArea.rect.height - gap * (rows - 1)) / rows;
            float step = (chipArea.rect.width + gap) / columns;
            for (int i = 0; i < Mathf.Max(count, chips.Count); i++)
            {
                if (i == chips.Count) chips.Add(Instantiate(chip, chipArea));
                chips[i].gameObject.SetActive(i < count);
                if (i >= count) continue;
                int round = moment.PageFrom + i;
                LeagueQuery.Outcome result = story.Result(round);
                RectTransform rect = chips[i].rectTransform;
                rect.sizeDelta = new Vector2(Mathf.Min(step - gap, 58f), height);
                rect.anchoredPosition = new Vector2(i % columns * step, -(i / columns) * (height + gap));
                chips[i].color = result == LeagueQuery.Outcome.Win ? WinColor : result == LeagueQuery.Outcome.Lose ? LoseColor : DrawColor;
                chips[i].GetComponentInChildren<TMP_Text>().text = Loc.Get(result == LeagueQuery.Outcome.Win ? "home_recent_win" : result == LeagueQuery.Outcome.Lose ? "home_recent_lose" : "home_recent_draw");
                chips[i].GetComponent<Outline>().enabled = round >= moment.From && round <= moment.To;
            }
        }
    }
}
