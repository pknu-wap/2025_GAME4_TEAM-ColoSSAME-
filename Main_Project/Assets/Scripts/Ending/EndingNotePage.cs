using TMPro;
using UnityEngine;

namespace Ending
{
    /// <summary>책의 오른쪽 쪽: 용병이 쓴 글, 다른 용병이 붙인 쪽지</summary>
    public class EndingNotePage : MonoBehaviour
    {
        [SerializeField] private TMP_Text roundText;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private TMP_Text authorText;
        [SerializeField] private RectTransform slip;
        [SerializeField] private TMP_Text replyText;
        [SerializeField] private GameObject stain;

        public void Fill(Moment moment, string body, string author, string reply, string replier, int order)
        {
            roundText.text = LeagueEnding.RoundLabel(moment.PageFrom, moment.PageTo);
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
    }
}
