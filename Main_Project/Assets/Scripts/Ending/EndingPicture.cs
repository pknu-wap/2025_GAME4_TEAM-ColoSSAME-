using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ending
{
    /// <summary>회상 장면 하나를 1000×560 그림으로 꾸민다. 좌표는 왼쪽 위가 (0, 0)이고, 용병은 발 위치로 놓는다.</summary>
    public class EndingPicture : MonoBehaviour
    {
        private readonly struct Pose
        {
            public readonly int Who;      // 내 용병은 0부터, 상대는 -1부터 거꾸로
            public readonly float X, Y, Size, Turn;
            public readonly bool FaceRight, Down;

            public Pose(int who, float x, float y, float size, bool faceRight, float turn = 0f, bool down = false)
            {
                Who = who; X = x; Y = y; Size = size; FaceRight = faceRight; Turn = turn; Down = down;
            }
        }

        private class Look
        {
            public Color Tint;
            public float Saturation = 1f;
            public Color Veil = Color.clear;
            public Vector4 Glow; // x, y, 반지름, 진하기
            public Pose[] Poses;
        }

        // 용병 그림 전체의 크기와, 크기 값 1에 해당하는 그림 높이
        public static readonly Vector2 UnitImage = new(1100f, 618.75f);
        public const float UnitBody = 530f;

        [SerializeField] private Image field;
        [SerializeField] private Image glow;
        [SerializeField] private Image veil;
        [SerializeField] private GameObject banner;
        [SerializeField] private Image crest;
        [SerializeField] private TMP_Text bannerText;
        [SerializeField] private GameObject confetti;
        [SerializeField] private Image[] units;
        [SerializeField] private Material tint;
        [SerializeField] private Material fallen;

        private Material fieldMaterial;

        public RectTransform Root => (RectTransform)transform;

        private static readonly Dictionary<MomentKind, Look> Looks = new()
        {
            [MomentKind.FirstWin] = new Look
            {
                Tint = Hex("FFF0DC"), Saturation = .7f,
                Poses = new[] { new Pose(-1, 770, 440, 150, true, -77, true), new Pose(3, 470, 374, 150, true), new Pose(1, 330, 492, 150, true), new Pose(0, 540, 486, 190, true) }
            },
            [MomentKind.Loss] = new Look
            {
                Tint = Hex("9A8A98"), Saturation = .35f, Veil = new Color32(70, 16, 6, 60),
                Poses = new[]
                {
                    new Pose(3, 250, 410, 150, false, 77, true), new Pose(1, 150, 510, 150, false, 77, true), new Pose(2, 390, 520, 150, false, 77, true),
                    new Pose(0, 520, 470, 170, true, 9), new Pose(-2, 890, 400, 180, false), new Pose(-3, 900, 535, 190, false), new Pose(-1, 730, 470, 205, false)
                }
            },
            [MomentKind.Streak] = new Look
            {
                Tint = Hex("F5C48A"), Saturation = .95f,
                Poses = new[]
                {
                    new Pose(-1, 760, 400, 150, true, -77, true), new Pose(-2, 890, 480, 150, true, -77, true), new Pose(-3, 720, 530, 150, true, -77, true),
                    new Pose(1, 180, 398, 150, true, 7), new Pose(2, 210, 518, 150, true, 7), new Pose(3, 380, 428, 160, true, 7), new Pose(0, 520, 508, 205, true, 7)
                }
            },
            [MomentKind.Revenge] = new Look
            {
                Tint = Hex("E08A5C"), Saturation = 1f, Glow = new Vector4(520, 330, 330, .5f),
                Poses = new[] { new Pose(-1, 800, 470, 200, true, -77, true), new Pose(1, 190, 406, 140, true), new Pose(3, 250, 527, 145, true), new Pose(0, 500, 500, 250, true, 6) }
            },
            [MomentKind.Top] = new Look
            {
                Tint = Hex("FFE2A0"), Saturation = .8f, Glow = new Vector4(500, 300, 340, .6f),
                Poses = new[] { new Pose(1, 230, 440, 155, true), new Pose(3, 350, 524, 155, true), new Pose(2, 770, 436, 155, false), new Pose(4, 650, 520, 155, false), new Pose(0, 500, 520, 200, false) }
            },
            [MomentKind.Clinch] = new Look
            {
                Tint = Hex("FFEAB4"), Saturation = .9f, Glow = new Vector4(400, 330, 420, .6f),
                Poses = new[]
                {
                    new Pose(-1, 700, 400, 150, true, -77, true), new Pose(-2, 850, 455, 150, true, -77, true), new Pose(-3, 730, 535, 150, true, -77, true),
                    new Pose(1, 130, 406, 140, true), new Pose(2, 120, 516, 140, true), new Pose(3, 250, 456, 140, true), new Pose(0, 430, 520, 300, true)
                }
            },
            [MomentKind.Calm] = new Look
            {
                Tint = Hex("F2DFC4"), Saturation = .7f,
                Poses = new[]
                {
                    new Pose(1, 230, 410, 150, true), new Pose(2, 190, 520, 150, true), new Pose(0, 400, 490, 190, true),
                    new Pose(-2, 790, 410, 150, false), new Pose(-3, 830, 520, 150, false), new Pose(-1, 640, 490, 190, false)
                }
            }
        };

        public void Compose(MomentKind kind, IReadOnlyList<Sprite> allies, IReadOnlyList<Sprite> foes, Sprite crestSprite)
        {
            Look look = Looks[kind];
            if (fieldMaterial == null) field.material = fieldMaterial = new Material(tint);
            fieldMaterial.SetFloat("_Saturation", look.Saturation);
            field.color = look.Tint;
            veil.color = look.Veil;

            glow.gameObject.SetActive(look.Glow.w > 0f);
            Place(glow.rectTransform, look.Glow.x, look.Glow.y);
            glow.rectTransform.sizeDelta = Vector2.one * (look.Glow.z * 2f);
            glow.color = new Color(1f, .9f, .62f, look.Glow.w);

            banner.SetActive(kind == MomentKind.Top);
            confetti.SetActive(kind == MomentKind.Clinch);
            crest.sprite = crestSprite;
            bannerText.text = Loc.Get("ending_rank_1");

            for (int i = 0; i < units.Length; i++)
            {
                bool on = i < look.Poses.Length;
                Pose pose = on ? look.Poses[i] : default;
                IReadOnlyList<Sprite> side = pose.Who < 0 ? foes : allies;
                int index = pose.Who < 0 ? -pose.Who - 1 : pose.Who;
                on &= index < side.Count;
                units[i].gameObject.SetActive(on);
                if (!on) continue;
                units[i].sprite = side[index];
                units[i].material = pose.Down ? fallen : null;
                units[i].color = pose.Down ? new Color(.68f, .68f, .68f) : Color.white;
                RectTransform rect = units[i].rectTransform;
                float k = pose.Size / UnitBody;
                Place(rect, pose.X, pose.Y);
                rect.localScale = new Vector3(pose.FaceRight ? -k : k, k, 1f);
                rect.localEulerAngles = new Vector3(0f, 0f, pose.FaceRight ? pose.Turn : -pose.Turn);
            }
        }

        private static void Place(RectTransform rect, float x, float y) => rect.anchoredPosition = new Vector2(x, -y);

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color color);
            return color;
        }

        private void OnDestroy()
        {
            if (fieldMaterial != null) Destroy(fieldMaterial);
        }
    }
}
