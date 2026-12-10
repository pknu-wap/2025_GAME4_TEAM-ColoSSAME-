using System.Collections.Generic;
using System.IO;
using System.Linq;
using BattleK.Scripts.AI.Skill.Base;
using UnityEditor;
using UnityEngine;

// 스킬 그림을 pixelfx 이펙트로 교체 (판정, 데미지, 쿨타임은 그대로)
public static class PixelFxSkillSetup
{
    private const string PrefabDir = "Assets/BattleK/Prefabs/Skills";
    private const string SkillDir = "Assets/BattleK/SO/Skills";
    private const string FxDir = "Assets/BattleK/Packages/pixelfx";
    private static readonly bool FamilyColors = true; // 검투사 이펙트 가문별 색 (PixelFxFamilyColors)
    private const int SortingOrder = 60;

    // pixelfx 기준점은 캐릭터 발밑, 유닛 루트 기준 발밑은 Y -0.25
    // 크기 0.42면 pixelfx 캐릭터(38px)가 우리 캐릭터 키(약 0.5)와 비슷
    private const float Feet = -0.25f;
    private const float Size = 0.42f;
    private const float PixelArt = 0.7f; // 캐릭터 픽셀 크기에 맞춰 뽑은 시트

    // 1_Skill_Normal 0.5초 중 0.17초에서 0.27초 사이에 휘두름
    private const float SwingWindup = 0.17f;

    // 맞는 반응: pixelfx push 1당 밀리는 거리 (평타와 같음)
    private const float PushPerUnit = 0.0125f;

    private class Fx
    {
        public string Name;
        public bool FromOwner = true;
        public float Scale = Size, X, Y = Feet, Delay = 0f, Lifetime, Fade, Speed = 1f, Skip;
        public float MaxTilt = 0f; // 스킬 모션은 옆으로 휘두르므로 기울이지 않음
        public float Fly; // 0보다 크면 시전자 앞에서 상대에게 날아감 (초)
        public bool AtTarget, Allies, Follow; // 스킬 대상(아군 포함) 발밑, 아군 전원 발밑, 붙은 유닛 따라다님
        public bool NotSelf; // Allies일 때 시전자는 뺌
        public bool Flip; // 좌우를 뒤집어 반대쪽에서
        public bool BigRamp; // 가문 색을 넓은 그림용으로 (PixelFxFamilyColors.big)
        public float Grow, GrowCenter; // 이만큼 걸려 점에서 커짐, 중심 높이 (PixelFxStrike.Grow)
    }

    // 시전자 가문이 Key면 기본 그림 대신 이 그림 (선딜, 이펙트, 지속 피해)
    private class FamilyFx
    {
        public string Key;
        public Fx Windup;
        public Fx[] Effects = { };
        public Fx Status;
    }

    private class SkillFx
    {
        public string Prefab, Skill; // Prefabs/Skills, SO/Skills 아래 경로 (확장자 없이)
        public float Windup = -1f;   // 0 이상이면 SO WindupTime을 모션에 맞춤
        public Fx[] Effects = { };
        public bool ReactAll; // 범위 스킬: 실제로 맞은 상대 전원에게 맞는 반응
        public float Hold; // 0보다 크면 이만큼 기를 모으는 동안 판정을 묶어 둠 (PixelFxHold)
        public Vector3[] Shakes = { }; // 화면 흔들림 (시점, 세기, 길이) (PixelFxShake)

        // 지속 피해: 맞은 상대 몸에 붙어 도는 이펙트 (PixelFxStatus), 체력바 색 (StatusVisualType)
        public Fx Status;
        public float StatusTime;
        public int DotVisual = -1;

        // 선딜 이펙트: 이 시트로 시전 프리팹을 새로 만들어 SO WindupPrefab에 연결
        public Fx WindupFx;
        public string WindupPrefab; // Prefabs/Skills 아래 경로
        public int AnimationIndex = -1; // 0 이상이면 SO 모션도 바꿈 (유닛 ATTACK 목록 순서)
        public float ActiveTime = -1f, Speed = -1f; // 0 이상이면 SO ActiveTime, 프리팹 ProjectileBase 속도도 바꿈
        public bool Family; // 켜면 이펙트를 시전자 가문 색으로 (PixelFxFamilyColors)
        public bool ClearWindup; // 켜면 예전 선딜 그림을 뺌 (WindupFx가 없을 때)

        // 돌진 (PixelFxDash): 달리는 동안 잔상, 실제로 맞힌 순간 OnHit
        public bool Dash;
        public Fx[] Start = { }, OnHit = { };
        public float HitTime, Freeze, Push;
        public Vector3[] MoreHits = { }; // 맞는 반응 더 (시점, 멈춤, 밀림)

        // 투사체: 날아가는 그림을 자식으로 붙임 (X, Y는 월드 기준), 이 투사체가 맞힌 상대마다 ArtHit (PixelFxOnHit)
        public Fx Art;
        public Fx[] ArtHit = { };
        public bool NoRotate; // 날아가는 방향으로 기울이지 않음

        // 그림 없이 선딜 동안 시전 모션만 멈춰 둠 (WindupPrefab에 만듦). PoseAt은 멈추는 시점
        public bool PoseOnly;
        public float PoseAt = 0.17f, PoseResume = 0.08f;
        public bool PoseSlow; // 멈추지 않고 선딜 내내 천천히 PoseAt까지 (PixelFxWindupPose.slow)

        public string Shared; // 다른 스킬과 같이 쓰는 프리팹이면 Prefab 경로로 복사해서 씀

        // 선딜 그림 더 (WindupFx와 같이 겹침), 오른쪽을 보는 선딜 그림을 시전자가 보는 쪽으로 돌림
        public Fx[] WindupMore = { };
        public bool FaceWindup;

        public bool Afterimage; // 시전자 모습을 복사한 잔상 (PixelFxAfterimage)
        public int GhostCount = 4;
        public float GhostInterval = 0.05f, GhostFade = 0.3f;
        public Color GhostTint = new(0.45f, 1f, 0.62f, 0.55f); // 원래 색에 곱함 (기본 초록), a는 처음 투명도

        // 판정 프로세서가 없는 투사체 (PixelFxProjectileFx): 화살 끝에 감긴 회오리를 차례로 쏨. 충격파, 화살, 회오리, 닿은 적, 끝
        public Fx VolleyShot, VolleyArrow, VolleyTornado, VolleyTouch;
        public Fx[] VolleyEnd = { };
        public float Lifetime = -1f, FrontDistance = -1f; // 0 이상이면 프리팹 ProjectileBase 수명, SO OwnerFrontDistance도 바꿈

        // 대상이 이 거리보다 가까우면 선딜 동안 BackStepDistance만큼 물러난 뒤 시전 (SO BackStep*), 물러나는 동안 잔상
        public float BackStepIfCloser = -1f, BackStepDistance = 1.2f;
        public string BackStepPrefab; // 잔상 프리팹 (Prefabs/Skills 아래 경로)
        public Color BackStepTint = new(0.62f, 0.45f, 1f, 0.6f);

        // 나온 뒤 이 시점마다 시전자 공격 모션을 RepeatFrom초부터 다시 (PixelFxMotionRepeat)
        public float[] Repeat = { };
        public float RepeatFrom = 0.18f;

        // 순간이동 (TeleportToTargetProcessor): 대상 뒤로 이만큼, TeleportFrontAfter초 뒤 대상 앞으로 다시
        public float TeleportBehind = -1f, TeleportFrontAfter;

        public FamilyFx[] Families = { };
    }

    // 검투사: 원래 크기(0.3~0.55배로 줄여 쓰던 원본)의 1.5배로, 캐릭터와 같은 픽셀 크기로 다시 뽑은 gld-* 시트 (궁극기 환영 검, 갈라짐은 그대로)
    // 검기는 판정과 같이 2칸만 날아가게 비행 거리는 그대로
    private static readonly SkillFx[] Skills =
    {
        // 돌진: pixelfx dash-strike 구성 (잔상, 베기, 치명타 섬광). 시트는 거리가 고정이라 나눠서 붙임
        // 베기는 1.5배로 커진 만큼 X, Y를 당겨서 그림 중심이 예전 자리에 오게 (0.3, -0.26에서)
        new()
        {
            Prefab = "Gladiator/GLD_T2_1_P", Skill = "2_Gladiator/GLD_T2_1_S", Dash = true,
            OnHit = new[]
            {
                new Fx { Name = "gld-slash", Scale = PixelArt, X = 0.11f, Y = -0.5f, Lifetime = 0.45f, Fade = 0.2f },
                new Fx { Name = "gld-crit", FromOwner = false, Scale = PixelArt, Delay = 0.06f, Lifetime = 0.6f, Fade = 0.25f },
            },
            HitTime = 0.06f, Freeze = 0.17f, Push = 3.4f * PushPerUnit, // dash-strike 시트 값
        },
        // 전방 베기: 판정(2x2)과 같이 날아가는 검기 (pixelfx 도구로 새로 만든 sword-wave)
        // 원래 0.2초에 2(속도 10)는 너무 빨라 안 보여서 0.33초에 2(속도 6)로. 시트도 152px(x 0.42 = 2)를 0.33초에 날아감
        // 휘두르는 순간에 날리도록 WindupTime 0.17
        new()
        {
            Prefab = "Gladiator/GLD_T3_1_P", Skill = "2_Gladiator/GLD_T3_1_S", Windup = SwingWindup, ReactAll = true,
            ActiveTime = 0.5f, Speed = 4f,
            Effects = new[] { new Fx { Name = "gld-wave", Scale = PixelArt, Lifetime = 0.86f, Fade = 0.15f, MaxTilt = 90f } }, // 판정이 가는 방향 그대로
            OnHit = new[] { new Fx { Name = "gld-spark", FromOwner = false, Scale = PixelArt, Fade = 0.15f } }, // 검기에 맞은 상대마다
        },
        // 회전 베기: 주변 2x2를 한 바퀴 (pixelfx spin-slash 원본 파란색). 고리 반지름 약 0.8
        // 데미지는 시전 즉시, 고리가 닫히는 0.17초에 맞는 반응
        // 모션은 찌르는 것처럼 보이는 1_Skill_Normal 대신 옆으로 휘두르는 0_Attack_Normal (0.17초부터 휘두름)
        new()
        {
            Prefab = "Gladiator/GLD_T3_2_P", Skill = "2_Gladiator/GLD_T3_2_S", ReactAll = true, AnimationIndex = 0,
            Effects = new[] { new Fx { Name = "gld-spin", Scale = PixelArt, Lifetime = 0.75f, Fade = 0.25f } },
        },
        // 궁극기: 기를 모으면 등 뒤에 날이 위로 선 거대한 환영 검이 생기고, 앞으로 휘둘러 땅에 내려찍으면 땅이 갈라져 나감
        // (pixelfx 도구로 새로 만든 phantom-sword, ground-split). 0.7초 모으는 동안 판정은 PixelFxHold가 묶어 둠
        // 갈라짐은 판정(2x3.8)과 같이 0.8초에 7칸 (속도 8.75, 시트 319px x 0.7 = 7)
        new()
        {
            Prefab = "Gladiator/GLD_U_P", Skill = "2_Gladiator/GLD_U_S", Windup = 0f, ReactAll = true, AnimationIndex = 0,
            Hold = 0.7f, ActiveTime = 0.7f + 0.8f, Speed = 7f / 0.8f,
            Effects = new[]
            {
                // 캐릭터와 같은 픽셀 크기로 그린 시트라 0.7 (SPUM 유닛 스케일)
                new Fx { Name = "phantom-sword", Scale = PixelArt, Lifetime = 1.45f, Fade = 0.15f, BigRamp = true },
                new Fx { Name = "ground-split", Scale = PixelArt, Delay = 0.7f, Lifetime = 1.35f, Fade = 0.2f, MaxTilt = 90f, BigRamp = true },
            },
            OnHit = new[] { new Fx { Name = "gld-crit-u", FromOwner = false, Scale = PixelArt, Lifetime = 0.6f, Fade = 0.25f } }, // 맞은 상대마다
            // 내려찍는 순간 크게, 불꽃이 번지는 동안 잔잔하게, 끝 불기둥에서 한 번 더
            Shakes = new[] { new Vector3(0.7f, 0.18f, 0.4f), new Vector3(0.75f, 0.04f, 0.8f), new Vector3(1.5f, 0.08f, 0.25f) },
        },
        // 강한 일격: 불꽃 내려찍기. 이펙트 자체 준비 동작 0.3초는 캐릭터 모션이 하므로 건너뜀
        new()
        {
            Prefab = "Gladiator/GLD_T2_2_P", Skill = "2_Gladiator/GLD_T2_2_S", Windup = SwingWindup,
            Effects = new[] { new Fx { Name = "gld-cleave", Scale = PixelArt, X = 0.05f, Skip = 0.3f, Lifetime = 1.2f, Fade = 0.4f } },
        },
    };

    private const int MagicCast = 4; // 0_Attack_Magic (마법사 평타 모션), 0.17초에 팔을 들고 0.25초에 내뻗음

    // 가문별 마법사 그림 (pixelfx 원본을 가문 색으로 다시 뽑은 ast-*, nox-* 시트). 위치는 불 그림과 같은 기준
    // 지팡이 끝 (0.24, -0.04), 상대 발밑 Y -0.25, 상대 몸 가운데 Y 0.1
    private const float Mid = 0.1f;
    private static Fx AstSigil(float s) => new() { Name = "ast-sigil", Scale = PixelArt * s };
    private static Fx NoxSigil(float s) => new() { Name = "nox-sigil", Scale = PixelArt * s };
    private static Fx AtFeet(string name, float scale = 1f, float life = 2f, float fade = 0.3f, float skip = 0f, float delay = 0f) =>
        new() { Name = name, FromOwner = false, Scale = PixelArt * scale, Lifetime = life, Fade = fade, Skip = skip, Delay = delay };

    // 아스트라 (별): 별빛 화살과 불운, 운명의 시계, 별똥별, 마법진 빛기둥, 유성우
    private static FamilyFx Astra(int skill) => skill switch
    {
        0 => new FamilyFx
        {
            Key = "Astra", Windup = AstSigil(0.9f),
            Effects = new[] { new Fx { Name = "ast-bolts", Scale = PixelArt * 0.8f, X = 0.24f, Y = -0.04f, Lifetime = 1.8f, Fade = 0.3f, MaxTilt = 90f } },
            Status = new Fx { Name = "ast-curse", Scale = PixelArt, Delay = 0.55f },
        },
        1 => new FamilyFx { Key = "Astra", Windup = AstSigil(0.9f), Effects = new[] { AtFeet("ast-clock", life: 1.8f, fade: 0.4f) } },
        2 => new FamilyFx { Key = "Astra", Windup = AstSigil(1.1f), Effects = new[] { AtFeet("ast-ult", 0.9f, 1.8f, skip: 0.3f) } },
        3 => new FamilyFx { Key = "Astra", Windup = AstSigil(1.1f), Effects = new[] { AtFeet("ast-pillar", 0.9f, 2.2f, skip: 0.9f) } },
        _ => new FamilyFx
        {
            Key = "Astra", Windup = AstSigil(1.1f),
            Effects = new[] { AtFeet("ast-sky", 1f, 2.6f, 0.6f), AtFeet("ast-ult", 1.6f, 2.4f, 0.5f, 0.3f, 0.2f) },
        },
    };

    // 녹스 (어둠과 달): 그림자 불꽃, 그림자 촉수, 공허 구체, 어둠 폭발, 블랙홀
    private static FamilyFx Nox(int skill) => skill switch
    {
        // 그림자 불꽃: 상대 발밑에서 크게 한 번 타오르고, 지속 피해 동안 작게 계속 탐
        0 => new FamilyFx
        {
            Key = "Nox", Windup = NoxSigil(0.9f),
            Effects = new[] { AtFeet("nox-pillar", 1.2f, 1.2f, 0.4f) },
            Status = new Fx { Name = "nox-pillar", Scale = PixelArt * 0.75f, Delay = 0.5f },
        },
        1 => new FamilyFx { Key = "Nox", Windup = NoxSigil(0.9f), Effects = new[] { AtFeet("nox-ring", life: 1.6f, skip: 0.2f) } },
        2 => new FamilyFx
        {
            Key = "Nox", Windup = NoxSigil(1.1f),
            Effects = new[] { new Fx { Name = "nox-orb", X = 0.35f, Scale = PixelArt * 0.8f, Fly = 1f, Lifetime = 2.2f, Fade = 0.4f } },
        },
        // 어둠 폭발 (pixelfx dark-explosion 원본 색): 모이는 앞 0.3초는 건너뛰고, 뒤에 남는 연기 전에 흐려짐
        3 => new FamilyFx { Key = "Nox", Windup = NoxSigil(1.1f), Effects = new[] { AtFeet("nox-burst", 0.8f, 2f, 0.5f, 0.3f) } },
        // 상대 바로 위(유닛 기준 0.6)로 빛이 한 점에 빨려 들고, 그 점에서 블랙홀이 1.5초 동안 커짐 (구멍 중심은 기준점 위 56px, 1.84)
        _ => new FamilyFx
        {
            Key = "Nox", Windup = NoxSigil(1.1f),
            Effects = new[]
            {
                new Fx { Name = "nox-implode", FromOwner = false, Scale = PixelArt * 1.2f, Y = 0.6f, Lifetime = 1.1f, Fade = 0.05f },
                new Fx { Name = "nox-ult", FromOwner = false, Scale = PixelArt * 1.5f, Y = 0.6f - 56f * PixelArt * 1.5f / 32f, Delay = 0.95f, Lifetime = 2.7f, Fade = 0.5f, Grow = 1.5f, GrowCenter = 56f * PixelArt * 1.5f / 32f },
            },
        },
    };

    // 마법사: 불 속성. 시트는 캐릭터와 같은 픽셀 크기로 뽑아 0.7
    private static readonly SkillFx[] MageSkills =
    {
        // 화염 낙인: 1초 동안 발밑에 불 마법진이 그려지고, 내뻗은 지팡이 끝(X 0.24, Y -0.04)에서 화염이 뻗어 0.55초에 상대에 닿아 20초 동안 태움
        new()
        {
            Prefab = "Magician/Magicain_Tier2_Boom", Skill = "1_Magician/MAG_T2_1_S", AnimationIndex = MagicCast, Windup = 1f, // 티어 2는 1초
            WindupFx = new Fx { Name = "mage-fire-sigil-1", Scale = PixelArt }, WindupPrefab = "Magician/MAG_T2_1_W",
            Effects = new[] { new Fx { Name = "mage-flamethrower", Scale = PixelArt, X = 0.24f, Y = -0.04f, Lifetime = 1.75f, Fade = 0.25f, MaxTilt = 90f } },
            Status = new Fx { Name = "mage-burn", Scale = PixelArt, Delay = 0.55f }, StatusTime = 20f, DotVisual = 2, // Burn
        },
        // 화염 고리: 상대 발밑에서 불길이 고리로 퍼짐
        new()
        {
            Prefab = "Magician/Magician_Tier2_ImBoom", Skill = "1_Magician/MAG_T2_2_S", AnimationIndex = MagicCast, Windup = 1f, // 티어 2는 1초 (0.5에서 늘림)
            WindupFx = new Fx { Name = "mage-fire-sigil-1", Scale = PixelArt }, WindupPrefab = "Magician/MAG_T2_2_W",
            Effects = new[] { new Fx { Name = "mage-ring", FromOwner = false, Scale = PixelArt, Lifetime = 1.3f, Fade = 0.35f } },
        },
        // 화염 회오리: 시전자 앞에서 생긴 불 회오리가 1초 동안 상대에게 굴러가 휘몰아침
        new()
        {
            Prefab = "Magician/Magician_Tier3_Gas", Skill = "1_Magician/MAG_T3_1_S", AnimationIndex = MagicCast, Windup = 1.6f, // 티어 3, 궁극기는 1.6초 (1에서 늘림)
            WindupFx = new Fx { Name = "mage-fire-sigil", Scale = PixelArt }, WindupPrefab = "Magician/MAG_T3_1_W",
            Effects = new[] { new Fx { Name = "mage-tornado", X = 0.35f, Scale = PixelArt, Fly = 1f, Lifetime = 2.4f, Fade = 0.4f } },
        },
        // 화염 기둥: 상대 발밑이 갈라지고 0.3초 뒤 불기둥이 솟음 (데미지와 너무 어긋나지 않게 앞 0.25초만 건너뜀)
        new()
        {
            Prefab = "Magician/Magician_Tier3_Trinity", Skill = "1_Magician/MAG_T3_2_S", AnimationIndex = MagicCast, Windup = 1.6f, // 티어 3, 궁극기는 1.6초 (1에서 늘림)
            WindupFx = new Fx { Name = "mage-fire-sigil", Scale = PixelArt }, WindupPrefab = "Magician/MAG_T3_2_W",
            Effects = new[] { new Fx { Name = "mage-pillar", FromOwner = false, Scale = PixelArt, Skip = 0.25f, Lifetime = 2.2f, Fade = 0.4f } },
            Shakes = new[] { new Vector3(0.3f, 0.06f, 0.3f) },
        },
        // 궁극기 메테오: 불붙은 바위가 원본대로 날아와 0.62초에 충돌
        new()
        {
            Prefab = "Magician/Magician_Ultimate", Skill = "1_Magician/MAG_U_S", AnimationIndex = MagicCast, Windup = 1.6f, // 티어 3, 궁극기는 1.6초 (1에서 늘림)
            WindupFx = new Fx { Name = "mage-fire-sigil", Scale = PixelArt }, WindupPrefab = "Magician/MAG_U_W",
            Effects = new[] { new Fx { Name = "mage-meteor", FromOwner = false, Scale = PixelArt, Lifetime = 2.5f, Fade = 0.5f } },
            Shakes = new[] { new Vector3(0.62f, 0.25f, 0.55f), new Vector3(0.7f, 0.06f, 1f) },
        },
    };

    [MenuItem("Tools/pixelfx/스킬 이펙트 교체 (검투사)")]
    public static void Apply()
    {
        Import(Skills);

        // 군단병 T2_2도 검투사 T2_2 프리팹을 같이 쓰고 있어서 군단병 쪽은 복사본으로 분리 (그림 그대로)
        Detach("3_Legionary/LEG_T2_2_S", "Gladiator/GLD_T2_2_P", "Legionary/LEG_T2_2_P");

        // 검투사 시트는 파란 기준색. FamilyColors를 켜면 게임에서 시전자 가문 색으로 바꿔 칠함
        if (FamilyColors) EnsureFamilyColors();
        foreach (var s in Skills)
        {
            s.Family = FamilyColors;
            Set(s);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("pixelfx: 검투사 스킬 이펙트 적용");
    }

    [MenuItem("Tools/pixelfx/스킬 이펙트 교체 (마법사)")]
    public static void ApplyMage()
    {
        for (var i = 0; i < MageSkills.Length; i++) MageSkills[i].Families = new[] { Astra(i), Nox(i) }; // 아스트라, 녹스만 가문 그림
        Import(MageSkills);
        foreach (var s in MageSkills) Set(s);
        AssetDatabase.SaveAssets();
        Debug.Log("pixelfx: 마법사 스킬 이펙트 적용");
    }

    // 사제: pixelfx holy 이펙트 (캐릭터에 붙는 것은 대역 몸이 유닛 키에 맞게 0.65, 나머지는 크게). 평타와 같은 마법 모션
    // 데미지와 회복은 스킬이 생기는 순간 들어가므로 그림도 그때 내리꽂히게 앞부분을 건너뜀
    private const string PriestDir = "Assets/BattleK/Packages/PixelAttackFx/Prefebs";
    private static readonly SkillFx[] PriestSkills =
    {
        // 정화 (디버프 걸린 아군): 머리 위로 빛이 내려옴. 반복 이펙트라 1.5초에서 끊음
        new()
        {
            Prefab = $"{PriestDir}/Priest_Tier2_Anim1", Skill = "6_Priest/PRI_T2_1_S", AnimationIndex = MagicCast, ClearWindup = true,
            Effects = new[] { new Fx { Name = "pri-blessing", Scale = PixelArt, AtTarget = true, Follow = true, Lifetime = 1.5f, Fade = 0.4f } },
        },
        // 기절 (적): 빛 망치. 표식 0.42초는 건너뛰고 0.09초에 내리꽂힘
        new()
        {
            Prefab = $"{PriestDir}/Priest_Tier2_Anim2", Skill = "6_Priest/PRI_T2_2_S", AnimationIndex = MagicCast, ClearWindup = true,
            Effects = new[] { new Fx { Name = "pri-smite", FromOwner = false, Scale = PixelArt, AtTarget = true, Skip = 0.45f, Lifetime = 1.6f, Fade = 0.4f } },
        },
        // 단일 힐 (체력 낮은 아군): 1초 선딜 마법진 뒤 몸을 훑는 빛
        new()
        {
            Prefab = $"{PriestDir}/Priest_Tier3_Anim1", Skill = "6_Priest/PRI_T3_1_S", AnimationIndex = MagicCast, Windup = 1f,
            WindupFx = new Fx { Name = "pri-sigil-1", Scale = PixelArt }, WindupPrefab = "Priest/PRI_T3_1_W",
            Effects = new[] { new Fx { Name = "pri-heal", FromOwner = false, Scale = PixelArt, AtTarget = true, Follow = true, Fade = 0.3f } },
        },
        // 도트 (체력 높은 적): 빛 기둥이 3초 동안 대상을 따라감. 해가 열리는 0.3초는 건너뜀
        new()
        {
            Prefab = $"{PriestDir}/Priest_Tier3_Anim2", Skill = "6_Priest/PRI_T3_2_S", AnimationIndex = MagicCast, Windup = 1f,
            WindupFx = new Fx { Name = "pri-sigil-1", Scale = PixelArt }, WindupPrefab = "Priest/PRI_T3_2_W",
            Effects = new[] { new Fx { Name = "pri-pillar", FromOwner = false, Scale = PixelArt, AtTarget = true, Follow = true, Skip = 0.3f, Lifetime = 3f, Fade = 0.4f } },
        },
        // 궁극기 (아군 전원 회복): 1.6초 선딜 마법진 (마법사 궁과 같게), 시전자에게 빛 날개, 아군마다 힐
        new()
        {
            Prefab = $"{PriestDir}/PriestUltimateAnim", Skill = "6_Priest/PRI_U_S", AnimationIndex = MagicCast, Windup = 1.6f,
            WindupFx = new Fx { Name = "pri-sigil", Scale = PixelArt }, WindupPrefab = "Priest/PRI_U_W",
            Effects = new[]
            {
                new Fx { Name = "pri-resurrection", Scale = PixelArt, Follow = true, Skip = 0.3f, Lifetime = 3.6f, Fade = 0.5f },
                new Fx { Name = "pri-heal", FromOwner = false, Scale = PixelArt, Allies = true, Follow = true, Fade = 0.3f },
            },
        },
    };

    [MenuItem("Tools/pixelfx/스킬 이펙트 교체 (사제)")]
    public static void ApplyPriest()
    {
        Import(PriestSkills);
        foreach (var s in PriestSkills) Set(s);
        AssetDatabase.SaveAssets();
        Debug.Log("pixelfx: 사제 스킬 이펙트 적용");
    }

    // 방패병 모션 (유닛 ATTACK 목록 순서)
    private const int ShieldRaise = 6;    // LongSpearAttack_1, 0.27초에 왼팔(방패)을 높이 듦
    private const int JumpSlam = 1;       // 1_Skill_Normal, 뛰어올라 0.27초에 내려찍음
    private const int OverheadSwing = 0;  // 0_Attack_Normal, 0.17초에 들고 0.25초에 내리침
    private const int HeavyChop = 5;      // AxeAttack_1, 0.3초까지 크게 들고 0.47초쯤 내려침

    // 방패병(군단병): 청동색으로 통일 (도발만 빨강). 타격은 1.5배(0.9), 몸에 붙는 표시는 유닛 키에 맞게(0.65)
    private static readonly SkillFx[] LegionarySkills =
    {
        // 기절 (가까운 적): 크게 들었다 내려치면 대상에 강타 폭발, 2초 동안 머리 위에 별
        new()
        {
            Prefab = "Legionary/Legionary_Tier2_1", Skill = "3_Legionary/LEG_T2_1_S", AnimationIndex = HeavyChop, Windup = 0.45f,
            Effects = new[]
            {
                new Fx { Name = "leg-crit", FromOwner = false, Scale = PixelArt, AtTarget = true },
                new Fx { Name = "leg-stunned", FromOwner = false, Scale = PixelArt, AtTarget = true, Follow = true, Delay = 0.1f, Lifetime = 2f, Fade = 0.3f },
            },
        },
        // 강타 (가까운 적): 뛰어올라 내려찍기. 시트의 망치가 0.15초에 닿으므로 착지(0.27)보다 0.15 먼저 띄움
        new()
        {
            Prefab = "Legionary/LEG_T2_2_P", Skill = "3_Legionary/LEG_T2_2_S", AnimationIndex = JumpSlam, Windup = 0.12f,
            Effects = new[] { new Fx { Name = "leg-hammer", Scale = PixelArt, Fade = 0.3f } },
        },
        // 도발 (가까운 적 5초): 내리치는 순간 붉은 충격파, 3초 동안 분노 표시, 머리 위 느낌표
        new()
        {
            Prefab = "Legionary/Legionary_Tier3_1", Skill = "3_Legionary/LEG_T3_1_S", AnimationIndex = OverheadSwing, Windup = 0.22f,
            Effects = new[]
            {
                new Fx { Name = "leg-roar", Scale = PixelArt },
                new Fx { Name = "leg-rage", Scale = PixelArt, Follow = true, Lifetime = 3f, Fade = 0.4f },
                new Fx { Name = "leg-exclaim", FromOwner = false, Scale = PixelArt, AtTarget = true, Follow = true }, // 도발당한 상대 머리 위에
            },
        },
        // 방패 들기 (자신 4초 방어력 +50%): 방패를 드는 순간 4초 동안 금빛 구슬 보호막
        new()
        {
            Prefab = "Legionary/Legionary_Tier3_2", Skill = "3_Legionary/LEG_T3_2_S", AnimationIndex = ShieldRaise, Windup = 0.25f,
            Effects = new[] { new Fx { Name = "leg-shield", Scale = PixelArt, Follow = true, Lifetime = 4f, Fade = 0.4f } },
        },
        // 궁극기 (아군 전원 2초 무적): 내리치는 순간 시전자 자리에 창, 방패 문장, 사슬, 돔. 다른 아군마다 금빛 보호막
        new()
        {
            Prefab = "Legionary/Legionary_Ultimate", Skill = "3_Legionary/LEG_U_S", AnimationIndex = OverheadSwing, Windup = 0.22f,
            Effects = new[]
            {
                new Fx { Name = "leg-aegis", Scale = PixelArt, Follow = true },
                new Fx { Name = "leg-shield", FromOwner = false, Scale = PixelArt, Allies = true, NotSelf = true, Follow = true, Delay = 0.3f, Lifetime = 1.8f, Fade = 0.3f },
            },
        },
    };

    [MenuItem("Tools/pixelfx/스킬 이펙트 교체 (방패병)")]
    public static void ApplyLegionary()
    {
        Import(LegionarySkills);
        foreach (var s in LegionarySkills) Set(s);
        AssetDatabase.SaveAssets();
        Debug.Log("pixelfx: 방패병 스킬 이펙트 적용");
    }

    // 척후병 모션: 2_Attack_Bow (궁수 평타), 0.33초쯤 시위를 다 당기고 놓음
    private const int Bow = 2;
    private const float BowDrawn = 0.33f, BowLoose = 0.03f; // 시위를 다 당긴 시점, 선딜 끝보다 먼저 놓는 시간
    private const float ArrowTip = 0.2f; // 화살 그림은 촉이 기준점이라 앞으로 당겨 판정 가운데에

    // 척후병(궁수): pixelfx 원본을 바람 초록으로. 화살은 투사체 그림을 바꾸고, 맞힌 상대마다 타격 이펙트
    private static readonly SkillFx[] SkirmisherSkills =
    {
        // 백스텝 사격 (가까운 적): 1초 동안 천천히 시위를 당겨 쏘고 뒤로 1.5칸, 물러나는 동안 속도선과 초록 잔상 4개
        // 뛰어오른 자리에는 잎사귀가 튐 (feather-burst 절반 크기, 앞부분 흰 빛은 건너뜀). 당긴 채 모션을 멈추면 렉처럼 보여서 천천히 당김
        new()
        {
            Prefab = "Skimisher/Ski_T2_1_ArrowBackStep", Skill = "4_Skimisher/SKM_T2_1_S", AnimationIndex = Bow,
            PoseOnly = true, WindupPrefab = "Skimisher/SKM_T2_1_W", PoseAt = BowDrawn, PoseResume = BowLoose, PoseSlow = true,
            Art = new Fx { Name = "skm-arrow", Scale = PixelArt, X = ArrowTip, Y = 0f },
            ArtHit = new[] { new Fx { Name = "skm-spark", FromOwner = false, Scale = PixelArt } },
            Effects = new[]
            {
                new Fx { Name = "skm-dash", Scale = PixelArt, Follow = true, Lifetime = 0.4f, Fade = 0.15f },
                new Fx { Name = "skm-leafburst", Scale = PixelArt * 0.45f, Y = Feet + 0.175f, Skip = 0.35f, Speed = 1.6f, Lifetime = 0.8f, Fade = 0.5f },
            },
            Afterimage = true,
        },
        // 공속 버프 (아군 전원 5초): 아군마다 바람 띠와 잎사귀가 한 번 감고 올라감
        new()
        {
            Prefab = "Skimisher/Skimisher_Tier2_2", Skill = "4_Skimisher/SKM_T2_2_S",
            Effects = new[] { new Fx { Name = "skm-gust", FromOwner = false, Scale = PixelArt, Allies = true, Follow = true, Lifetime = 1.2f, Fade = 0.4f } },
        },
        // 연사 (가까운 적에게 2발): 한 발씩 맞을 때마다 타격 불꽃
        new()
        {
            Prefab = "Skimisher/Ski_T3_2_Arrow", Skill = "4_Skimisher/SKM_T3_1_S", AnimationIndex = Bow,
            PoseOnly = true, WindupPrefab = "Skimisher/SKM_T3_1_W", PoseAt = BowDrawn, PoseResume = BowLoose, PoseSlow = true,
            Art = new Fx { Name = "skm-arrow", Scale = PixelArt, X = ArrowTip, Y = 0f },
            ArtHit = new[] { new Fx { Name = "skm-spark", FromOwner = false, Scale = PixelArt } },
        },
        // 강사 (가까운 적): 1초 동안 활 끝에 바람을 모았다가 바람 창(ice-lance)을 쏘고, 맞으면 치명타 섬광. 연사와 같이 쓰던 화살 프리팹은 복사
        new()
        {
            Prefab = "Skimisher/SKM_T3_2_P", Shared = "Skimisher/Ski_T3_2_Arrow", Skill = "4_Skimisher/SKM_T3_2_S", AnimationIndex = Bow,
            WindupFx = new Fx { Name = "skm-charge", Scale = PixelArt }, WindupPrefab = "Skimisher/SKM_T3_2_W", PoseAt = BowDrawn, PoseResume = BowLoose, PoseSlow = true,
            FaceWindup = true,
            Art = new Fx { Name = "skm-lance", Scale = PixelArt, X = ArrowTip, Y = 0f },
            ArtHit = new[] { new Fx { Name = "skm-crit", FromOwner = false, Scale = PixelArt } },
        },
        // 궁극기 (판정은 TornadoHitLogic 그대로): 1초 동안 몸에 잎사귀 폭풍이 감기고 활 끝에 바람을 모음
        // 바람 화살을 0.45초 간격으로 3발, 화살 끝에 감긴 작은 회오리가 0.8초 동안 커지며 땅에 내려앉고, 2.2초 뒤 그 자리에서 바람 고리와 잎사귀로 터짐
        // 판정은 첫 회오리와 같이 가게 속도 3.5, 수명 2.2, 활 앞 0.3에서 출발 (회오리 그림은 PixelFxProjectileFx가 따로 그림)
        new()
        {
            Prefab = "Skimisher/Ski_U", Skill = "4_Skimisher/SKM_U_S", NoRotate = true, AnimationIndex = Bow, Windup = 1f,
            WindupFx = new Fx { Name = "skm-charge", Scale = PixelArt }, WindupMore = new[] { new Fx { Name = "skm-gust", Scale = PixelArt } },
            WindupPrefab = "Skimisher/SKM_U_W", PoseAt = BowDrawn, PoseResume = BowLoose, PoseSlow = true, FaceWindup = true,
            Speed = 3.5f, Lifetime = 2.2f, ActiveTime = 2.2f, FrontDistance = 0.3f,
            VolleyShot = new Fx { Name = "skm-blast", Scale = PixelArt },
            VolleyArrow = new Fx { Name = "skm-lance", Scale = PixelArt },
            VolleyTornado = new Fx { Name = "skm-tornado", Scale = PixelArt },
            VolleyTouch = new Fx { Name = "skm-spark", FromOwner = false, Scale = PixelArt },
            VolleyEnd = new[]
            {
                new Fx { Name = "skm-burst", FromOwner = false, Scale = PixelArt },
                new Fx { Name = "skm-leafburst", FromOwner = false, Scale = PixelArt, Lifetime = 1.6f, Fade = 0.5f },
            },
            Shakes = new[] { new Vector3(0f, 0.06f, 0.2f), new Vector3(0.45f, 0.04f, 0.15f), new Vector3(0.9f, 0.04f, 0.15f) },
        },
    };

    // 암살자: pixelfx 원본을 밝은 그림자 보라로 (출혈만 진홍). 처음 것이 약해 보여서 크기를 1.2~1.35배로 키우고 타격 이펙트를 더함
    private const int ShortSword = 7; // ShotSwordAttack_1 (암살자 평타), 0.17초에 팔을 당기고 0.25초에 찌름
    private static readonly SkillFx[] AssassinSkills =
    {
        // 출혈 (가까운 적 3초 도트): 진홍 손톱 자국 3줄과 타격 불꽃, 3초 동안 몸에서 피가 맺혀 떨어짐
        new()
        {
            // 내려치기 모션(0)은 0.25초에 팔이 내려옴. 손톱 자국이 0.1초에 가장 크므로 0.15초에 나오게
            Prefab = "Assasin/Assasin_Tier2_Bleeding", Skill = "5_Assasin/ASN_T2_1_S", Windup = 0.15f,
            Effects = new[]
            {
                new Fx { Name = "asn-claw", Scale = PixelArt * 1.35f, X = -0.13f },
                new Fx { Name = "asn-bspark", FromOwner = false, Scale = PixelArt * 1.2f, AtTarget = true, Delay = 0.12f },
            },
            Status = new Fx { Name = "asn-bleed", Scale = PixelArt * 1.2f, Delay = 0.2f }, StatusTime = 3f,
            HitTime = 0.12f, Freeze = 0.06f, Push = 0.02f,
        },
        // 수리검: 보라 칼날 원반(energy-disc)이 돌며 날아가고, 맞힌 상대에게 보라 타격 불꽃. 예전 선딜 그림은 뺌
        // 대상이 1.5 안이면 선딜 동안 1.2 뒤로 물러나며 보라 잔상, 그 뒤 던짐
        new()
        {
            // 단검 모션으로 선딜 내내 천천히 팔을 당겼다가, 선딜이 끝나는 순간 뿌리며 던짐
            Prefab = "Assasin/Assasin_Tier2_Suri", Skill = "5_Assasin/ASN_T2_2_S", AnimationIndex = ShortSword,
            PoseOnly = true, WindupPrefab = "Assasin/ASN_T2_2_W", PoseAt = 0.17f, PoseResume = 0.08f, PoseSlow = true,
            Art = new Fx { Name = "asn-shuriken", Scale = PixelArt * 1.05f, Y = 0f },
            ArtHit = new[] { new Fx { Name = "asn-spark", FromOwner = false, Scale = PixelArt * 1.1f } },
            BackStepIfCloser = 1.5f, BackStepDistance = 1.2f, BackStepPrefab = "Assasin/ASN_T2_2_B",
        },
        // 이속 버프 (2초): 발밑에서 보라 고리가 터지며 출발, 달리는 동안 0.1초마다 보라 잔상과 속도선
        new()
        {
            Prefab = "Assasin/Assasin_Tier2_Speed", Skill = "5_Assasin/ASN_T3_1_S",
            Effects = new[]
            {
                new Fx { Name = "asn-blink-in", Scale = PixelArt, Skip = 0.45f },
                new Fx { Name = "asn-haste", Scale = PixelArt * 1.2f, Follow = true, Lifetime = 2f, Fade = 0.3f },
            },
            Afterimage = true, GhostCount = 20, GhostInterval = 0.1f, GhostFade = 0.35f, GhostTint = new Color(0.62f, 0.45f, 1f, 0.7f),
        },
        // 찌르기 (가까운 적): 단검 길이의 작은 찌르기 3번을 0.11초 간격으로 (높이를 조금씩 바꿔), 찌를 때마다 작은 불꽃과 움찔
        // 0.36초에 조금 큰 마무리 찌르기, 상대 뒤로 진홍 피와 작은 치명타 섬광. 데미지는 그대로 한 번
        new()
        {
            // 단검 모션의 찌르는 구간(0.18~0.25초)을 찌를 때마다 다시 재생해서 팔도 같이 찌름
            Prefab = "Assasin/Assasin_Tier3_Sting", Skill = "5_Assasin/ASN_T3_2_S", AnimationIndex = ShortSword,
            Repeat = new[] { 0f, 0.11f, 0.22f, 0.36f },
            Effects = new[]
            {
                new Fx { Name = "asn-stab", Scale = PixelArt * 0.75f, X = 0.35f, Y = Feet + 0.066f },
                new Fx { Name = "asn-stab", Scale = PixelArt * 0.75f, X = 0.35f, Y = Feet - 0.066f, Delay = 0.11f },
                new Fx { Name = "asn-stab", Scale = PixelArt * 0.75f, X = 0.35f, Y = Feet + 0.022f, Delay = 0.22f },
                new Fx { Name = "asn-stab", Scale = PixelArt * 0.95f, X = 0.35f, Delay = 0.36f },
                new Fx { Name = "asn-spark", FromOwner = false, Scale = PixelArt, AtTarget = true, Y = Feet + 0.066f, Delay = 0.05f },
                new Fx { Name = "asn-spark", FromOwner = false, Scale = PixelArt, AtTarget = true, Y = Feet - 0.066f, Delay = 0.16f },
                new Fx { Name = "asn-spark", FromOwner = false, Scale = PixelArt, AtTarget = true, Y = Feet + 0.022f, Delay = 0.27f },
                new Fx { Name = "asn-crit", FromOwner = false, Scale = PixelArt * 0.7f, AtTarget = true, Delay = 0.42f },
                new Fx { Name = "asn-bspark", FromOwner = false, Scale = PixelArt * 1.2f, AtTarget = true, X = 0.13f, Delay = 0.42f },
            },
            HitTime = 0.42f, Freeze = 0.1f, Push = 0.03f,
            MoreHits = new[] { new Vector3(0.05f, 0.03f, 0.01f), new Vector3(0.16f, 0.03f, 0.01f), new Vector3(0.27f, 0.03f, 0.01f) },
        },
        // 궁극기 (후열에게 순간이동): 0.5초 동안 제자리에서 보라 빛으로 흩어지고, 대상 뒤 0.55에 나타나 대상을 보고 난도질
        // 0.5초에 다시 흩어져 0.6초에 대상 앞(온 쪽)에 나타나 한 번 더 난도질, 1.3초에 치명타. 앞뒤에서 두 번씩, 치명타에 한 번 휘두름
        // 앞쪽 이펙트는 시전자 위치가 바뀌므로 대상 기준 (Flip으로 앞에서 대상 쪽을 보게, X는 뒤집힌 쪽 기준)
        new()
        {
            Prefab = "Assasin/UltimateAssasinSkill", Skill = "5_Assasin/ASN_U_S", Windup = 0.5f, ActiveTime = 1.6f,
            TeleportBehind = 0.55f, TeleportFrontAfter = 0.6f,
            Repeat = new[] { 0.05f, 0.3f, 0.65f, 0.9f, 1.22f }, RepeatFrom = 0.17f, // 내려치기 모션(0)을 벨 때마다 다시 (0.08초 뒤 내려침)
            WindupFx = new Fx { Name = "asn-blink-out", Scale = PixelArt * 1.25f }, WindupPrefab = "Assasin/ASN_U_W", PoseSlow = true,
            Effects = new[]
            {
                new Fx { Name = "asn-blink-in", Scale = PixelArt * 1.25f, Skip = 0.4f },
                new Fx { Name = "asn-flurry", Scale = PixelArt * 1.35f, Delay = 0.1f },
                new Fx { Name = "asn-blink-out", Scale = PixelArt, Delay = 0.5f },
                new Fx { Name = "asn-blink-in", FromOwner = false, AtTarget = true, Flip = true, X = -0.55f, Scale = PixelArt * 1.1f, Skip = 0.4f, Delay = 0.6f },
                new Fx { Name = "asn-flurry", FromOwner = false, AtTarget = true, Flip = true, X = -0.55f, Scale = PixelArt * 1.35f, Delay = 0.7f },
                new Fx { Name = "asn-crit", FromOwner = false, Scale = PixelArt * 1.25f, AtTarget = true, Delay = 1.3f },
            },
            HitTime = 1.3f, Freeze = 0.12f, Push = 0.05f,
            MoreHits = new[] { new Vector3(0.2f, 0.05f, 0.02f), new Vector3(0.8f, 0.05f, 0.02f) },
            Shakes = new[] { new Vector3(0.8f, 0.04f, 0.15f), new Vector3(1.3f, 0.1f, 0.3f) },
        },
    };

    [MenuItem("Tools/pixelfx/스킬 이펙트 교체 (암살자)")]
    public static void ApplyAssassin()
    {
        Import(AssassinSkills);
        foreach (var s in AssassinSkills) Set(s);
        AssetDatabase.SaveAssets();
        Debug.Log("pixelfx: 암살자 스킬 이펙트 적용");
    }

    [MenuItem("Tools/pixelfx/스킬 이펙트 교체 (척후병)")]
    public static void ApplySkirmisher()
    {
        Import(SkirmisherSkills);
        foreach (var s in SkirmisherSkills.Where(s => s.Shared != null)) Detach(s.Skill, s.Shared, s.Prefab);
        AssetDatabase.SaveAssets();
        foreach (var s in SkirmisherSkills) Set(s);
        AssetDatabase.SaveAssets();
        Debug.Log("pixelfx: 척후병 스킬 이펙트 적용");
    }

    // 쓰는 시트는 매번 다시 가져옴 (시트를 바꿔도 자르기와 프리팹이 따라오게)
    private static void Import(IEnumerable<SkillFx> list)
    {
        foreach (var n in list.SelectMany(s => s.Effects.Concat(s.Start).Concat(s.OnHit).Concat(s.ArtHit).Concat(s.WindupMore).Concat(s.VolleyEnd).Append(s.VolleyShot).Append(s.VolleyArrow).Append(s.VolleyTornado).Append(s.VolleyTouch).Append(s.Status).Append(s.WindupFx).Append(s.Art)
                         .Concat(s.Families.SelectMany(f => f.Effects.Append(f.Windup).Append(f.Status))))
                     .Where(e => e != null).Select(e => e.Name).Distinct())
            PixelFxImporter.ImportSheet(n);
        AssetDatabase.SaveAssets();
    }

    // 시트로 선딜 프리팹 (풀에서 다시 쓰므로 스스로 삭제하지 않게 그림만 복사). 그림이 없으면 모션만 멈춰 둠
    // face: 루트가 시전자 방향으로 뒤집히므로(왼쪽 보는 그림 기준) 오른쪽 보는 그림은 미리 뒤집어 둠
    // keys: 가문별 그림이 있으면 그림마다 가문 키 (빈 칸은 기본 그림), 시전자 가문 것만 켬
    private static GameObject MakeWindup(IEnumerable<Fx> arts, string prefab, float hold, float pauseAt = 0.17f, float resumeBefore = 0.08f, bool slow = false, bool face = false, string[] keys = null)
    {
        var path = $"{PrefabDir}/{prefab}.prefab";
        var root = new GameObject(Path.GetFileNameWithoutExtension(path));
        if (keys != null && keys.Any(k => !string.IsNullOrEmpty(k))) root.AddComponent<PixelFxFamilyPick>().keys = keys;
        foreach (var e in arts)
        {
            if (!AddArt(root.transform, e, 1f)) { Object.DestroyImmediate(root); return null; }
            if (!face) continue;
            var art = root.transform.GetChild(root.transform.childCount - 1);
            art.localScale = Vector3.Scale(art.localScale, new Vector3(-1f, 1f, 1f));
            art.localPosition = Vector3.Scale(art.localPosition, new Vector3(-1f, 1f, 1f));
        }
        var pose = root.AddComponent<PixelFxWindupPose>(); // 시전 모션을 선딜 끝에 맞춤
        pose.hold = hold;
        pose.pauseAt = pauseAt;
        pose.resumeBefore = resumeBefore;
        pose.slow = slow;
        var saved = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return saved;
    }

    // 물러나는 동안 시전자에게 붙어 잔상만 찍는 프리팹 (SO BackStepPrefab)
    private static GameObject MakeBackStep(string prefab, Color tint)
    {
        var path = $"{PrefabDir}/{prefab}.prefab";
        var root = new GameObject(Path.GetFileNameWithoutExtension(path));
        var ghost = root.AddComponent<PixelFxAfterimage>();
        ghost.count = 5;
        ghost.delay = 0f;
        ghost.interval = 0.04f;
        ghost.fade = 0.3f;
        ghost.tint = tint;
        var saved = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return saved;
    }

    private const string ArtName = "pixelfx-art";

    // 시트 그림을 자식으로 (부모 크기는 상쇄해서 e.Scale, e.X, e.Y가 월드 기준)
    private static bool AddArt(Transform parent, Fx e, float parentScale)
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{FxDir}/Prefabs/{e.Name}.prefab");
        if (src == null) { Debug.LogWarning($"pixelfx: {e.Name} 프리팹 없음"); return false; }
        var art = new GameObject(ArtName);
        art.transform.SetParent(parent, false);
        art.transform.localPosition = new Vector3(e.X, e.Y, 0f) / parentScale;
        art.transform.localScale = new Vector3(e.Scale / parentScale, e.Scale / parentScale, 1f);
        var sr = art.AddComponent<SpriteRenderer>();
        sr.sprite = src.GetComponent<SpriteRenderer>().sprite;
        sr.sortingOrder = SortingOrder;
        art.AddComponent<Animator>().runtimeAnimatorController = src.GetComponent<Animator>().runtimeAnimatorController;
        return true;
    }

    // 가문 색 표 (런타임에 Resources에서 읽음). 없으면 기본값으로 만들고, 색은 에셋에서 고치면 됨
    private static void EnsureFamilyColors()
    {
        var dir = $"{FxDir}/Resources";
        var path = $"{dir}/PixelFxFamilyColors.asset";
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(FxDir, "Resources");
        var data = AssetDatabase.LoadAssetAtPath<PixelFxFamilyColors>(path);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<PixelFxFamilyColors>();
            AssetDatabase.CreateAsset(data, path);
        }
        if (data.shader == null)
        {
            data.shader = AssetDatabase.LoadAssetAtPath<Shader>($"{FxDir}/PixelFxFamilyRecolor.shader");
            EditorUtility.SetDirty(data);
        }
    }

    private static void Detach(string skillPath, string shared, string copy)
    {
        var skill = AssetDatabase.LoadAssetAtPath<SkillSO>($"{SkillDir}/{skillPath}.asset");
        var sharedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{shared}.prefab");
        if (skill == null || sharedPrefab == null || skill.SkillPrefab != sharedPrefab) return;

        var copyPath = $"{PrefabDir}/{copy}.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(copyPath) == null)
            AssetDatabase.CopyAsset($"{PrefabDir}/{shared}.prefab", copyPath);
        skill.SkillPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(copyPath);
        EditorUtility.SetDirty(skill);
    }

    private static void Set(SkillFx s)
    {
        var prefabPath = s.Prefab.StartsWith("Assets/") ? $"{s.Prefab}.prefab" : $"{PrefabDir}/{s.Prefab}.prefab"; // 사제는 PixelAttackFx 쪽 프리팹
        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
        {
            Debug.LogWarning($"pixelfx: {prefabPath} 없음");
            return;
        }

        var root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            // 기존 그림만 끔 (판정 컴포넌트는 그대로)
            foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(true)) sr.enabled = false;
            foreach (var anim in root.GetComponentsInChildren<Animator>(true)) anim.enabled = false;

            var flash = AssetDatabase.LoadAssetAtPath<Material>($"{FxDir}/PixelFxFlash.mat");
            if (s.Dash)
            {
                if (!root.TryGetComponent<PixelFxDash>(out var dash)) dash = root.AddComponent<PixelFxDash>();
                dash.start = s.Start.Select(ToEntry).ToArray();
                dash.onHit = s.OnHit.Select(ToEntry).ToArray();
                foreach (var e in dash.start.Concat(dash.onHit)) e.family = s.Family;
                dash.hit = new PixelFxStrike.Hit { time = s.HitTime, flash = 0.06f, freeze = s.Freeze, push = s.Push };
                dash.flashMaterial = flash;
            }
            else
            {
                if (!root.TryGetComponent<PixelFxStrike>(out var strike)) strike = root.AddComponent<PixelFxStrike>();
                strike.effects = s.Effects.Select(ToEntry).ToArray();
                strike.hits = s.Effects.SelectMany(ReadHits).ToArray();
                if (s.Freeze > 0f) // 시트에 타격 시점이 없으면 직접 (HitTime, Freeze, Push)
                    strike.hits = strike.hits.Append(new PixelFxStrike.Hit { time = s.HitTime, flash = 0.06f, freeze = s.Freeze, push = s.Push }).ToArray();
                strike.hits = strike.hits.Concat(s.MoreHits.Select(v => new PixelFxStrike.Hit { time = v.x, flash = 0.06f, freeze = v.y, push = v.z })).ToArray();
                strike.flashMaterial = flash;
                strike.reactAll = s.ReactAll;
                strike.onHit = s.OnHit.Select(ToEntry).ToArray();
                foreach (var e in strike.effects.Concat(strike.onHit)) e.family = s.Family;

                // 가문별 그림: 기본 그림은 그 가문이면 빼고, 가문 그림은 그 가문일 때만
                var keys = s.Families.Select(f => f.Key).ToArray();
                if (keys.Length > 0)
                {
                    foreach (var e in strike.effects) e.skipFor = keys;
                    strike.effects = strike.effects.Concat(s.Families.SelectMany(f => f.Effects.Select(ToEntry).Select(e =>
                    {
                        e.onlyFor = new[] { f.Key };
                        return e;
                    }))).ToArray();
                }
            }

            if (s.Hold > 0f)
            {
                if (!root.TryGetComponent<PixelFxHold>(out var hold)) hold = root.AddComponent<PixelFxHold>();
                hold.hold = s.Hold;
                hold.resumeBefore = 0.1f; // 환영 검이 천천히 떨어지니 모션도 조금 일찍 휘두름
            }

            if (s.Status != null)
            {
                if (!root.TryGetComponent<PixelFxStatus>(out var status)) status = root.AddComponent<PixelFxStatus>();
                var e = ToEntry(s.Status);
                status.effect = e.effect;
                status.delay = s.Status.Delay;
                status.duration = s.StatusTime;
                status.scale = s.Status.Scale;
                status.offset = new Vector2(s.Status.X, s.Status.Y);
                status.variants = s.Families.Where(f => f.Status != null).Select(f => new PixelFxStatus.Variant
                {
                    family = f.Key, effect = ToEntry(f.Status).effect, scale = f.Status.Scale, offset = new Vector2(f.Status.X, f.Status.Y),
                }).ToArray();
            }

            if (s.Shakes.Length > 0)
            {
                if (!root.TryGetComponent<PixelFxShake>(out var shake)) shake = root.AddComponent<PixelFxShake>();
                shake.shakes = s.Shakes.Select(v => new PixelFxShake.Shake { time = v.x, strength = v.y, duration = v.z }).ToArray();
            }

            if (s.Speed >= 0f && root.TryGetComponent<BattleK.Scripts.AI.Attack.ProjectileBase>(out var move))
            {
                var so = new SerializedObject(move);
                so.FindProperty("_speed").floatValue = s.Speed;
                if (s.Lifetime >= 0f) so.FindProperty("_lifetime").floatValue = s.Lifetime;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // 투사체 그림: 지난번에 붙인 것은 지우고 다시
            var oldArt = root.transform.Find(ArtName);
            if (oldArt) Object.DestroyImmediate(oldArt.gameObject);
            if (s.Art != null)
            {
                // SO가 생성할 때 SkillPrefabScale을 곱하므로 그것까지 상쇄 (수리검 0.4)
                var so = AssetDatabase.LoadAssetAtPath<SkillSO>($"{SkillDir}/{s.Skill}.asset");
                var soScale = so && so.SkillPrefabScale > 0f ? so.SkillPrefabScale : 1f;
                AddArt(root.transform, s.Art, Mathf.Abs(root.transform.localScale.x) * soScale);
            }
            if (s.NoRotate && root.TryGetComponent<BattleK.Scripts.AI.Attack.ProjectileBase>(out var fly))
            {
                var so = new SerializedObject(fly);
                so.FindProperty("_useRotation").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            if (s.Afterimage)
            {
                if (!root.TryGetComponent<PixelFxAfterimage>(out var ghost)) ghost = root.AddComponent<PixelFxAfterimage>();
                ghost.count = s.GhostCount;
                ghost.interval = s.GhostInterval;
                ghost.fade = s.GhostFade;
                ghost.tint = s.GhostTint;
            }
            else if (root.TryGetComponent<PixelFxAfterimage>(out var oldGhost)) Object.DestroyImmediate(oldGhost);
            if (s.TeleportBehind >= 0f && root.TryGetComponent<BattleK.Scripts.AI.Skill.Base.Logic.ExecuteLogic.TeleportToTargetProcessor>(out var tp))
            {
                var so = new SerializedObject(tp);
                so.FindProperty("_behindDistance").floatValue = s.TeleportBehind;
                so.FindProperty("_toFrontAfter").floatValue = s.TeleportFrontAfter;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            if (s.Repeat.Length > 0)
            {
                if (!root.TryGetComponent<PixelFxMotionRepeat>(out var rep)) rep = root.AddComponent<PixelFxMotionRepeat>();
                rep.at = s.Repeat;
                rep.from = s.RepeatFrom;
            }
            else if (root.TryGetComponent<PixelFxMotionRepeat>(out var oldRep)) Object.DestroyImmediate(oldRep);

            if (s.VolleyTornado != null)
            {
                if (!root.TryGetComponent<PixelFxProjectileFx>(out var vol)) vol = root.AddComponent<PixelFxProjectileFx>();
                Fx[] one(Fx e) => e == null ? new Fx[0] : new[] { e };
                vol.shot = s.VolleyShot != null ? ToEntry(s.VolleyShot) : null;
                vol.arrow = s.VolleyArrow != null ? ToEntry(s.VolleyArrow) : null;
                vol.tornado = ToEntry(s.VolleyTornado);
                vol.touch = s.VolleyTouch != null ? ToEntry(s.VolleyTouch) : null;
                vol.end = s.VolleyEnd.Select(ToEntry).ToArray();
                vol.react = one(s.VolleyTouch).SelectMany(ReadHits).FirstOrDefault() ?? new PixelFxStrike.Hit { flash = 0.06f, freeze = 0.06f, push = 0.02f };
                vol.flashMaterial = flash;
                if (s.Speed >= 0f) vol.speed = s.Speed;
            }
            else if (root.TryGetComponent<PixelFxProjectileFx>(out var oldVol)) Object.DestroyImmediate(oldVol);
            if (s.ArtHit.Length > 0)
            {
                if (!root.TryGetComponent<PixelFxOnHit>(out var onHit)) onHit = root.AddComponent<PixelFxOnHit>();
                onHit.effects = s.ArtHit.Select(ToEntry).ToArray();
                onHit.react = s.ArtHit.SelectMany(ReadHits).FirstOrDefault() ?? new PixelFxStrike.Hit { flash = 0.06f, freeze = 0.06f, push = 0.02f };
                onHit.flashMaterial = flash;
            }

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        if (s.Windup < 0f && s.AnimationIndex < 0 && s.ActiveTime < 0f && s.FrontDistance < 0f && s.WindupFx == null && !s.PoseOnly && s.DotVisual < 0 && !s.ClearWindup && s.BackStepIfCloser < 0f) return;
        var skill = AssetDatabase.LoadAssetAtPath<SkillSO>($"{SkillDir}/{s.Skill}.asset");
        if (skill == null) return;
        if (s.Windup >= 0f) skill.WindupTime = s.Windup;
        if (s.WindupFx != null || s.PoseOnly)
        {
            var arts = s.WindupMore.Prepend(s.WindupFx).Where(e => e != null).ToList();
            var keys = arts.Select(_ => "").ToList();
            foreach (var f in s.Families.Where(f => f.Windup != null))
            {
                arts.Add(f.Windup);
                keys.Add(f.Key);
            }
            var w = MakeWindup(arts, s.WindupPrefab, skill.WindupTime, s.PoseAt, s.PoseResume, s.PoseSlow, s.FaceWindup, keys.ToArray());
            if (w)
            {
                skill.WindupPrefab = w;
                skill.WindupPrefabScale = 1f;
                SetWindupFade(skill);
                if (s.FaceWindup) skill.FlipWindupPrefabByOwnerFacing = true;
            }
        }
        else if (s.ClearWindup) skill.WindupPrefab = null;
        if (s.DotVisual >= 0) SetDotVisual(skill, s.DotVisual);
        if (s.AnimationIndex >= 0) skill.AnimationIndex = s.AnimationIndex;
        if (s.ActiveTime >= 0f) skill.ActiveTime = s.ActiveTime;
        if (s.FrontDistance >= 0f) skill.OwnerFrontDistance = s.FrontDistance;
        if (s.BackStepIfCloser >= 0f)
        {
            skill.BackStepIfCloserThan = s.BackStepIfCloser;
            skill.BackStepDistance = s.BackStepDistance;
            skill.BackStepPrefab = s.BackStepPrefab != null ? MakeBackStep(s.BackStepPrefab, s.BackStepTint) : null;
        }
        EditorUtility.SetDirty(skill);
    }

    // 마법진은 시트가 알아서 나타나지만 반복 그림이라 끝에 확 사라지므로, 선딜 끝 0.3초 동안 흐려지게
    private static void SetWindupFade(SkillSO skill)
    {
        skill.FadeWindupPrefab = true;
        skill.WindupFadeInTime = 0f;
        skill.WindupFadeOutTime = Mathf.Min(0.3f, skill.WindupTime * 0.3f);
    }

    // 이미 만든 선딜 그림 전부에 적용 (스킬 메뉴를 다시 돌리지 않아도 되게)
    [MenuItem("Tools/pixelfx/마법진 서서히 사라지게 (전 직업)")]
    public static void FadeAllWindups()
    {
        var count = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:SkillSO", new[] { SkillDir }))
        {
            var skill = AssetDatabase.LoadAssetAtPath<SkillSO>(AssetDatabase.GUIDToAssetPath(guid));
            var w = skill ? skill.WindupPrefab : null;
            if (!w || !w.GetComponent<PixelFxWindupPose>() || !w.GetComponentInChildren<SpriteRenderer>(true)) continue;
            SetWindupFade(skill);
            EditorUtility.SetDirty(skill);
            count++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"pixelfx: 선딜 그림 {count}개 서서히 사라지게");
    }

    // DealDotDamageLogic의 체력바 색 (SerializeReference 안이라 SerializedObject로)
    private static void SetDotVisual(SkillSO skill, int visual)
    {
        var so = new SerializedObject(skill);
        var it = so.GetIterator();
        while (it.Next(true))
            if (it.name == "_visualType" && it.propertyType == SerializedPropertyType.Enum) it.enumValueIndex = visual;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static PixelFxStrike.Entry ToEntry(Fx e)
    {
        var fx = AssetDatabase.LoadAssetAtPath<GameObject>($"{FxDir}/Prefabs/{e.Name}.prefab");
        if (fx == null) Debug.LogWarning($"pixelfx: {e.Name} 프리팹 없음");
        return new PixelFxStrike.Entry
        {
            effect = fx, fromOwner = e.FromOwner, offset = new Vector2(e.X, e.Y), scale = e.Scale, delay = e.Delay,
            lifetime = e.Lifetime, fade = e.Fade, speed = e.Speed, sortingOrder = SortingOrder, maxTilt = e.MaxTilt, skip = e.Skip, fly = e.Fly,
            atTarget = e.AtTarget, allies = e.Allies, follow = e.Follow, notSelf = e.NotSelf, flip = e.Flip, familyBig = e.BigRamp,
            grow = e.Grow, growCenter = e.GrowCenter,
        };
    }

    // 시트 JSON meta.pixelfx.act.hits (건너뛴 만큼, 재생 속도만큼 당김)
#pragma warning disable CS0649 // JsonUtility가 채움
    [System.Serializable] private class SheetJson { public SheetMeta meta; }
    [System.Serializable] private class SheetMeta { public SheetFx pixelfx; }
    [System.Serializable] private class SheetFx { public SheetAct act; }
    [System.Serializable] private class SheetAct { public SheetHit[] hits; }
    [System.Serializable] private class SheetHit { public float t, freeze, push; }
#pragma warning restore CS0649

    private static IEnumerable<PixelFxStrike.Hit> ReadHits(Fx e)
    {
        var path = $"{FxDir}/Sheets/{e.Name}.json";
        if (!File.Exists(path)) yield break;
        var hits = JsonUtility.FromJson<SheetJson>(File.ReadAllText(path))?.meta?.pixelfx?.act?.hits;
        if (hits == null) yield break;
        foreach (var h in hits)
            yield return new PixelFxStrike.Hit
            {
                time = e.Delay + Mathf.Max(0f, h.t - e.Skip) / e.Speed, flash = 0.06f, freeze = h.freeze, push = Mathf.Abs(h.push) * PushPerUnit,
            };
    }
}
