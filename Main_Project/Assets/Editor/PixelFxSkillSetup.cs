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
    private const int BehindOrder = 3; // 유닛(SortingGroup 5) 바로 뒤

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
        public float Once; // 0보다 크면 여러 발 중 첫 발에만 (PixelFxStrike.once)
        public bool BigRamp; // 가문 색을 넓은 그림용으로 (PixelFxFamilyColors.big)
        public float Grow, GrowCenter; // 이만큼 걸려 점에서 커짐, 중심 높이 (PixelFxStrike.Grow)
        public Vector2 Span; public float SpanHeight; // 기준점에서 Span(시트 px) 떨어진 끝점이 상대 SpanHeight 높이에 닿게 늘임
        public float Arc; // Fly와 같이 쓰면 이만큼 위로 포물선을 그려 상대 SpanHeight 높이에 떨어짐
        public float Aim; // Fly로 나는 쪽을 바라봄: 그림이 이미 아래로 기울어진 각도 (PixelFxStrike.aim)
        public bool Behind; // 캐릭터 뒤에 그림
        public int Order; // 0보다 크면 이 순서에 그림 (뒤에 여러 겹 깔 때: 유닛은 5)
        public float FollowFor; // 0보다 크면 이만큼만 따라다니고 그 자리에 남음
        public float Shrink; // Lifetime이 끝나기 전 이만큼 동안 한 점으로 빨려듦
    }

    // 시전자 가문이 Key면 기본 그림 대신 이 그림 (선딜, 이펙트, 지속 피해)
    private class FamilyFx
    {
        public string Key;
        public Fx Windup;
        public Fx[] Effects = { };
        public Fx Status;
        public Vector3[] Hits = { }; // 이 가문일 때만 맞는 반응 (시점, 멈춤, 밀림)
        public Vector3[] Shakes = { }; // 있으면 기본 화면 흔들림 대신 (시점, 세기, 길이)
        public float StatusDelay = -1f; // 0 이상이면 이 가문의 지속 피해 그림만 이만큼 늦게
        public float DamageAt; // 0보다 크면 데미지도 이만큼 늦게, 그림이 닿는 순간에 (PixelFxHitDelay)
        public bool Tint; // 파란 기준색 시트를 시전자 가문 색으로 (훈련병 공용)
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
        public bool BowTint;     // 궁수: 화살, 선딜, 타격 그림까지 시전자 가문의 궁수 색으로 (PixelFxFamilyTint)
        public bool KeepWindup;  // 선딜 그림이 끝에 흐려지지 않게 (쏘는 순간까지 또렷한 활)
        public bool LastShot;    // 여러 발 중 마지막 발 (SO LastSpawnPrefab, Shared에서 복사)
        public string[] HeavenSheets = { }; // 척후병 궁극기: 쏜 뒤의 장면과 데미지는 PixelFxHeaven이 진행 (프리팹이 없으면 만들고 SO에 연결)
        public float Dim;        // 0보다 크면 선딜 동안 배경을 이만큼 어둡게
        public bool Instant;     // 투사체 없이 대상에게 바로 맞는 프리팹 (없으면 만들고 SO에 연결)
        public float DamageAt;   // 0보다 크면 데미지를 이만큼 늦게 (모든 가문, PixelFxHitDelay)
        public float HitLength;  // 0보다 크면 투사체 판정의 앞뒤 길이 (월드)
        public float StepTime;   // 0보다 크면 쏘고 물러나는 시간 (BackStepProcessor)
        public Vector2 Kick;     // ArtHit의 맞는 반응 (멈춤, 밀림)
        public float HitWait;    // 0보다 크면 화살이 박히고 이만큼 뒤에 터지며 데미지, 맞는 반응, HitShake (세기, 길이)
        public Vector2 HitShake;
        public Fx[] ArtAgain = { }; // 있으면 ArtHit이 몸에 박혀 남고, 두 번째로 박히는 화살은 이 그림
        public bool Release;     // 박혀 있던 화살도 HitWait 뒤에 같이 터져 사라짐
        public Fx ArtShade;      // 투사체 그림 밑에 까는 그늘
        public Fx Trail;         // 투사체가 지나간 자리에 남는 빛 조각 (PixelFxArrowTrail)
        public Fx Aura, AuraBack; // 버프를 받은 아군을 감고 도는 반복 그림 (PixelFxAura): Delay부터 Lifetime까지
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

        // 방패병: 장면은 PixelFxLegion이 진행하고, 효과는 DamageAt에 들어감. LegionHold는 그 효과가 이어지는 시간
        public PixelFxLegion.Kind? Legion;
        public string[] LegionSheets = { };
        public float LegionHold;
        public float Recovery = -1f; // 0 이상이면 SO RecoveryTime (장면이 끝날 때까지 시전자가 기다림)

        public string Shared; // 다른 스킬과 같이 쓰는 프리팹이면 Prefab 경로로 복사해서 씀

        // 선딜 그림 더 (WindupFx와 같이 겹침), 오른쪽을 보는 선딜 그림을 시전자가 보는 쪽으로 돌림
        public Fx[] WindupMore = { };
        public bool FaceWindup;

        public bool Afterimage; // 시전자 모습을 복사한 잔상 (PixelFxAfterimage)
        public int GhostCount = 4;
        public float GhostInterval = 0.05f, GhostFade = 0.3f;
        public bool GhostFamily; // 잔상도 시전자 가문 색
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
        public float[] RepeatFroms; public float RepeatOnce; // 여러 발 중 첫 발에서 한 번에 (PixelFxMotionRepeat.once)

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
    private static Fx FulSigil(float s) => new() { Name = "ful-sigil", Scale = PixelArt * s };
    // 상대 발밑에서 x만큼 옆에 떨어지는 작은 낙뢰
    private static Fx Bolt(float x, float scale, float delay) =>
        new() { Name = "ful-pillar", FromOwner = false, X = x, Scale = PixelArt * scale, Lifetime = 1.3f, Fade = 0.3f, Skip = 0.45f, Delay = delay };
    private static Fx AtFeet(string name, float scale = 1f, float life = 2f, float fade = 0.3f, float skip = 0f, float delay = 0f) =>
        new() { Name = name, FromOwner = false, Scale = PixelArt * scale, Lifetime = life, Fade = fade, Skip = skip, Delay = delay };

    // 아스트라 (별): 별빛 화살과 불운, 운명의 시계, 별똥별, 마법진 빛기둥, 유성우
    private static FamilyFx Astra(int skill) => skill switch
    {
        0 => new FamilyFx
        {
            Key = "Astra", Windup = AstSigil(0.9f), DamageAt = 0.8f, StatusDelay = 1.2f,
            Hits = new[] { new Vector3(0.8f, 0.05f, 0.015f), new Vector3(0.87f, 0.03f, 0.01f), new Vector3(0.97f, 0.03f, 0.01f), new Vector3(1.1f, 0.05f, 0.015f) },
            Effects = new[] { new Fx { Name = "ast-bolts", Scale = PixelArt * 0.8f, X = 0.24f, Y = -0.04f, Lifetime = 1.8f, Fade = 0.3f, MaxTilt = 90f } },
            // 원본 저주 그림은 기준점보다 12.5px 왼쪽에 그려져 있어 몸 가운데로 옮김 (상태 이펙트는 좌우로 안 뒤집힘)
            Status = new Fx { Name = "ast-curse", Scale = PixelArt, X = 12.5f * PixelArt / 32f, Delay = 0.55f },
        },
        // 운명의 시계: 바늘이 돌다가 2.43초에 깨지며 터짐
        1 => new FamilyFx
        {
            Key = "Astra", Windup = AstSigil(0.9f), DamageAt = 2.43f,
            Hits = new[] { new Vector3(1.77f, 0.04f, 0f), new Vector3(2.43f, 0.12f, 0.035f) },
            Shakes = new[] { new Vector3(2.43f, 0.08f, 0.3f) },
            Effects = new[] { AtFeet("ast-clock", life: 3.2f) },
        },
        // 별똥별: 첫 별이 0.15초에 상대에게 떨어지고 0.55초에 하나 더
        2 => new FamilyFx
        {
            Key = "Astra", Windup = AstSigil(1.1f), DamageAt = 0.15f,
            Hits = new[] { new Vector3(0.15f, 0.08f, 0.025f), new Vector3(0.55f, 0.04f, 0.01f) },
            Effects = new[] { AtFeet("ast-ult", 0.9f, 1.8f, skip: 0.3f) },
        },
        3 => new FamilyFx
        {
            Key = "Astra", Windup = AstSigil(1.1f), DamageAt = 0.63f,
            Hits = new[] { new Vector3(0.63f, 0.1f, 0.03f) },
            Shakes = new[] { new Vector3(0.63f, 0.08f, 0.3f) },
            Effects = new[] { AtFeet("ast-pillar", 0.9f, 2.2f, skip: 0.9f) },
        },
        _ => new FamilyFx
        {
            Key = "Astra", Windup = AstSigil(1.1f), DamageAt = 0.35f,
            Hits = new[] { new Vector3(0.35f, 0.13f, 0.04f), new Vector3(0.75f, 0.05f, 0.015f), new Vector3(1.1f, 0.03f, 0.01f) },
            Shakes = new[] { new Vector3(0.35f, 0.2f, 0.45f), new Vector3(0.8f, 0.05f, 0.6f) },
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
        // 그림자 촉수: 0.4초에 다 솟아 휘감음
        1 => new FamilyFx
        {
            Key = "Nox", Windup = NoxSigil(0.9f), DamageAt = 0.4f,
            Hits = new[] { new Vector3(0.4f, 0.08f, 0.02f) },
            Effects = new[] { AtFeet("nox-ring", life: 1.6f, skip: 0.2f) },
        },
        2 => new FamilyFx
        {
            Key = "Nox", Windup = NoxSigil(1.1f), DamageAt = 1f,
            Hits = new[] { new Vector3(1f, 0.1f, 0.03f) },
            Effects = new[] { new Fx { Name = "nox-orb", X = 0.35f, Scale = PixelArt * 0.8f, Fly = 1f, Lifetime = 2.2f, Fade = 0.4f } },
        },
        // 어둠 폭발 (pixelfx dark-explosion 원본 색): 모이는 앞 0.3초는 건너뛰고, 뒤에 남는 연기 전에 흐려짐
        3 => new FamilyFx
        {
            Key = "Nox", Windup = NoxSigil(1.1f), DamageAt = 0.23f,
            Hits = new[] { new Vector3(0.23f, 0.12f, 0.035f) },
            Shakes = new[] { new Vector3(0.23f, 0.09f, 0.3f) },
            Effects = new[] { AtFeet("nox-burst", 0.8f, 2f, 0.5f, 0.3f) },
        },
        // 상대 바로 위(유닛 기준 0.6)로 빛이 한 점에 빨려 들고, 그 점에서 블랙홀이 1.5초 동안 커짐 (구멍 중심은 기준점 위 56px, 1.84)
        _ => new FamilyFx
        {
            Key = "Nox", Windup = NoxSigil(1.1f), DamageAt = 2.45f,
            Hits = new[] { new Vector3(1.1f, 0.04f, 0f), new Vector3(2.45f, 0.15f, 0.045f) },
            Shakes = new[] { new Vector3(1.1f, 0.04f, 1.3f), new Vector3(2.45f, 0.2f, 0.5f) }, // 블랙홀이 다 커진 순간
            Effects = new[]
            {
                new Fx { Name = "nox-implode", FromOwner = false, Scale = PixelArt * 1.2f, Y = 0.6f, Lifetime = 1.1f, Fade = 0.05f },
                new Fx { Name = "nox-ult", FromOwner = false, Scale = PixelArt * 1.5f, Y = 0.6f - 56f * PixelArt * 1.5f / 32f, Delay = 0.95f, Lifetime = 2.7f, Fade = 0.5f, Grow = 1.5f, GrowCenter = 56f * PixelArt * 1.5f / 32f },
            },
        },
    };

    // 풀게르 (번개): 감전 일격, 방전 폭발, 구전, 낙뢰, 낙뢰 난사. 원본의 연기와 먼지, 낙뢰 전 어두워짐은 뺀 시트
    private static FamilyFx Fulger(int skill) => skill switch
    {
        0 => new FamilyFx
        {
            Key = "Fulger", Windup = FulSigil(0.9f),
            // 감전 일격: 지팡이 끝에서 번개 줄기가 상대 몸 가운데까지 늘어나 꽂히고 지직 터짐 (zap-hit을 줄기와 터짐으로 나눈 시트)
            Effects = new[]
            {
                new Fx { Name = "ful-arc", X = 0.24f, Y = -0.04f, Scale = PixelArt, Span = new Vector2(66f, 13f), SpanHeight = Mid, Lifetime = 0.34f, Fade = 0.05f },
                new Fx { Name = "ful-burst", FromOwner = false, Y = Mid, Scale = PixelArt * 1.3f, Lifetime = 0.9f, Fade = 0.3f },
            },
            Status = new Fx { Name = "ful-shock", Scale = PixelArt, Delay = 0.3f },
        },
        // 방전 폭발: 기가 모이는 점(시트 기준점 오른쪽 15, 위 21px)이 상대 몸 가운데 오게
        1 => new FamilyFx
        {
            Key = "Fulger", Windup = FulSigil(0.9f), DamageAt = 0.73f,
            Hits = new[] { new Vector3(0.73f, 0.12f, 0.035f) },
            Shakes = new[] { new Vector3(0.73f, 0.08f, 0.3f) },
            Effects = new[] { new Fx { Name = "ful-charge", FromOwner = false, Scale = PixelArt * 1.1f, X = -15f * PixelArt * 1.1f / 32f, Y = Feet + 0.32f - 21f * PixelArt * 1.1f / 32f, Lifetime = 2.4f, Fade = 0.4f } },
        },
        // 구전: 번개 구슬이 0.25초 만에 빠르게 날아가 맞고 지직
        2 => new FamilyFx
        {
            Key = "Fulger", Windup = FulSigil(1.1f), DamageAt = 0.28f,
            Effects = new[]
            {
                new Fx { Name = "ful-shot", X = 0.35f, Y = Mid, Scale = PixelArt * 1.4f, Fly = 0.25f, Lifetime = 0.25f, Fade = 0.03f },
                new Fx { Name = "ful-burst", FromOwner = false, Y = Mid, Scale = PixelArt * 1.3f, Delay = 0.22f, Lifetime = 0.9f, Fade = 0.3f },
            },
            Hits = new[] { new Vector3(0.3f, 0.08f, 0.03f) }, // 구슬이 닿아 지직하는 순간
        },
        3 => new FamilyFx
        {
            Key = "Fulger", Windup = FulSigil(1.1f), DamageAt = 0.32f,
            Hits = new[] { new Vector3(0.32f, 0.12f, 0.03f) },
            Shakes = new[] { new Vector3(0.32f, 0.09f, 0.3f) },
            Effects = new[] { AtFeet("ful-pillar", 1f, 2.2f, skip: 0.45f) },
        },
        // 낙뢰 난사: 상대 주변 네 군데에 작은 낙뢰가 0.18초 간격으로 좌우를 오가며 떨어지고, 가운데 거대 낙뢰와 큰 충격파, 양옆 작은 충격파
        _ => new FamilyFx
        {
            Key = "Fulger", Windup = FulSigil(1.1f), DamageAt = 1.27f,
            Hits = new[] { new Vector3(1.27f, 0.15f, 0.045f) },
            Shakes = new[] { new Vector3(0.32f, 0.04f, 0.6f), new Vector3(1.27f, 0.22f, 0.5f) }, // 가운데 거대 낙뢰
            Effects = new[]
            {
                Bolt(-1f, 0.6f, 0f), Bolt(0.9f, 0.6f, 0.18f), Bolt(-0.45f, 0.65f, 0.36f), Bolt(0.5f, 0.65f, 0.54f),
                AtFeet("ful-pillar", 1f, 2.2f, skip: 0.45f, delay: 0.95f), // 1.5배는 번개가 뭉툭하게 굵어져 원본 크기
                AtFeet("ful-ring", 1.7f, 1.3f, 0.4f, delay: 1f),
                new Fx { Name = "ful-ring", FromOwner = false, X = -0.9f, Scale = PixelArt * 0.8f, Lifetime = 1f, Fade = 0.3f, Delay = 1.15f },
                new Fx { Name = "ful-ring", FromOwner = false, X = 0.9f, Scale = PixelArt * 0.8f, Lifetime = 1f, Fade = 0.3f, Delay = 1.25f },
            },
        },
    };

    // 플로라 (숲): 독 열매, 뿌리 속박, 칼날 잎 폭풍, 가시밭, 덩굴 감옥. 원본 재생 속도 그대로, 데미지는 그림이 닿는 순간
    // 시안 좌표 그대로: x(시전자 반대쪽이 +), y(발밑 위)는 시트 px, k는 크기. 나올 때 상대가 있는 자리에 나옴
    private const float Px = PixelArt / 32f;
    private static Fx FloSigil(float s) => new() { Name = "flo-sigil", Scale = PixelArt * s };
    private static Fx Flo(string name, float delay, float x = 0f, float y = 0f, float k = 1f, float life = 0f, float fade = 0f, float skip = 0f, bool flip = false, bool follow = false, bool behind = false) => new()
    {
        Name = "flo-" + name, FromOwner = false, AtTarget = true, X = x * Px, Y = Feet + y * Px, Scale = PixelArt * k,
        Delay = delay, Lifetime = life, Fade = fade, Skip = skip, Flip = flip, Follow = follow, Behind = behind,
    };
    // 타격 섬광: 그림 중심이 기준점 위 26px이라 크기가 달라도 몸 가운데(13px)에 오게
    private static Fx FloHit(float delay, float k, float y = 0f) => Flo("hit", delay, 0f, y + 13f - 26f * k, k, 0.9f, 0.3f);
    // 감옥 덩굴: 상대 옆에서 천천히 솟아 젖혀졌다가 1.71초에 내리침. flip이면 반대쪽에서
    private const float StalkHit = 1.71f;
    private static Fx Stalk(float delay, float k, float gap = 0f, bool flip = false, bool behind = false) =>
        Flo("stalk", delay, -62f * k - gap, 0f, k, flip: flip, behind: behind);
    // 거대 덩굴이 바닥에 닿는 시점 (솟기 시작해서 1.07초)
    private const float TitanHit = 1.07f, VineFinish = 2.75f;

    private static FamilyFx Flora(int skill) => skill switch
    {
        // 독 열매: 지팡이에서 포물선으로 0.9초 날아가 터지고, 발밑에 독 웅덩이
        0 => new FamilyFx
        {
            Key = "Flora", Windup = FloSigil(0.9f), DamageAt = 0.9f,
            Effects = new[]
            {
                new Fx { Name = "flo-berry", X = 0.24f, Y = -0.04f, Scale = PixelArt * 0.8f, Fly = 0.9f, Arc = 52f * Px, SpanHeight = Feet + 13f * Px, Lifetime = 0.9f },
                FloHit(0.9f, 0.7f), Flo("splash", 0.9f, k: 0.85f, skip: 0.28f), Flo("tear", 0.9f, y: 14f, k: 0.6f),
            },
            Status = new Fx { Name = "flo-poison", Scale = PixelArt * 0.65f }, StatusDelay = 1.2f,
            Hits = new[] { new Vector3(0.9f, 0.08f, 0.035f) },
        },
        // 뿌리 속박: 0.62초에 조이고 1.75초에 으스러뜨림
        1 => new FamilyFx
        {
            Key = "Flora", Windup = FloSigil(0.9f), DamageAt = 1.75f,
            Effects = new[] { Flo("snare", 0f, k: 1.15f, follow: true), FloHit(0.62f, 0.75f), FloHit(1.75f, 1f), Flo("fount", 1.75f, k: 0.95f) },
            Hits = new[] { new Vector3(0.62f, 0.05f, 0.015f), new Vector3(1.75f, 0.12f, 0.035f) },
        },
        // 칼날 잎 폭풍: 회오리 안에서 양쪽으로 베고 2초에 크게
        2 => new FamilyFx
        {
            Key = "Flora", Windup = FloSigil(1.1f), DamageAt = 2f,
            Effects = new[]
            {
                new Fx { Name = "flo-storm", FromOwner = false, AtTarget = true, Follow = true, Scale = PixelArt * 1.1f, Lifetime = 2.4f, Fade = 0.4f, Grow = 0.4f },
                Flo("cuts", 0.4f, x: -26f), Flo("cuts", 1.2f, x: -26f, k: 1.1f, flip: true), FloHit(2f, 0.9f), Flo("whirl", 2.05f, y: 26f),
            },
            Hits = new[]
            {
                new Vector3(0.45f, 0.02f, 0.01f), new Vector3(0.6f, 0.02f, 0.01f), new Vector3(0.82f, 0.05f, 0.015f),
                new Vector3(1.25f, 0.02f, 0.01f), new Vector3(1.4f, 0.02f, 0.01f), new Vector3(1.62f, 0.05f, 0.015f), new Vector3(2f, 0.1f, 0.035f),
            },
        },
        // 가시밭: 시전자 쪽에서 상대 뒤까지 차례로 솟고 0.52초에 꿰뚫음. 가시는 캐릭터 뒤에 그려서 상대가 가시 사이에 있게
        3 => new FamilyFx
        {
            Key = "Flora", Windup = FloSigil(1.1f), DamageAt = 0.52f,
            Effects = new[]
            {
                new Fx { Name = "flo-ridge", FromOwner = false, AtTarget = true, X = -115f * Px, Scale = PixelArt, Behind = true },
                FloHit(0.52f, 1.05f, 4f), Flo("row", 0.05f, x: 20f, k: 0.95f),
            },
            Hits = new[] { new Vector3(0.52f, 0.12f, 0.045f) },
            Shakes = new[] { new Vector3(0.52f, 0.06f, 0.3f) },
        },
        // 덩굴 감옥: 덩굴 4개가 에워싸고 1.7초부터 연달아 내리친 뒤, 상대 뒤에서 솟은 거대 덩굴이 2.75초에 내려찍음
        _ => new FamilyFx
        {
            Key = "Flora", Windup = FloSigil(1.1f), DamageAt = VineFinish,
            Effects = new[]
            {
                Stalk(0f, 1.35f, 6f, behind: true), Stalk(0.12f, 1.35f, 6f, flip: true, behind: true), Stalk(0.26f, 1.15f), Stalk(0.4f, 1.15f, flip: true),
                FloHit(StalkHit, 0.6f, 6f), FloHit(0.12f + StalkHit, 0.7f, 6f), FloHit(0.26f + StalkHit, 0.8f, 6f), FloHit(0.4f + StalkHit, 0.9f, 6f),
                Flo("slam", VineFinish, behind: true), Flo("titan", VineFinish - TitanHit, x: -122f, flip: true), FloHit(VineFinish, 1.5f, 2f),
                Flo("tear", VineFinish, y: 16f, k: 1.1f), Flo("tear", VineFinish, y: 16f, k: 1.1f, flip: true),
                Flo("fount", VineFinish + 0.02f, y: 4f, k: 1.2f), Flo("rain", VineFinish + 0.3f, k: 1.05f, life: 3f, fade: 0.4f),
            },
            Hits = new[]
            {
                new Vector3(StalkHit, 0.04f, 0.02f), new Vector3(0.12f + StalkHit, 0.04f, 0.02f), new Vector3(0.26f + StalkHit, 0.05f, 0.025f), new Vector3(0.4f + StalkHit, 0.06f, 0.025f),
                new Vector3(VineFinish, 0.15f, 0.06f),
            },
            Shakes = new[] { new Vector3(VineFinish, 0.22f, 0.5f) },
        },
    };

    // 마레 (바다): 물 감옥, 간헐천, 파도, 심해의 촉수, 심해 소용돌이. 원본 pixelfx 속도 그대로, 데미지는 그림이 닿는 순간에
    private static Fx MarSigil(float s) => new() { Name = "mar-sigil", Scale = PixelArt * s };
    private static Fx Mar(string name, float delay, float x = 0f, float y = 0f, float k = 1f, float life = 0f, float fade = 0f, bool follow = false, bool behind = false)
    {
        var fx = Flo(name, delay, x, y, k, life, fade, follow: follow, behind: behind);
        fx.Name = "mar-" + name;
        return fx;
    }
    private static Fx MarHit(float delay, float k, float y = 0f, float x = 0f) => Mar("hit", delay, x, y + 13f - 26f * k, k, 0.9f, 0.3f);
    // 물방울: 지팡이 앞에서 커지고(0.45초) 날아가(0.55초) 상대를 가둔 뒤 1.15초 만에 터짐
    private const float OrbGrow = 0.45f, OrbFly = 0.55f, OrbPop = OrbGrow + OrbFly + 1.15f;
    // 소용돌이가 한 점으로 꺼지며 터지는 시점
    private const float SeaBurst = 2.5f;
    private static Fx Spout(string name, int order) => new()
    {
        Name = name, FromOwner = false, AtTarget = true, Follow = true, Scale = PixelArt * 0.72f, Order = order,
        Delay = 0.65f, Lifetime = SeaBurst - 0.6f, Grow = 0.7f, Shrink = 0.12f,
    };

    private static FamilyFx Mare(int skill) => skill switch
    {
        // 물 감옥: 물방울에 가두고 터뜨림, 지속 피해 동안 머리 위로 물거품
        0 => new FamilyFx
        {
            Key = "Mare", Windup = MarSigil(0.9f), DamageAt = OrbPop,
            Effects = new[]
            {
                new Fx { Name = "mar-orb", X = 0.24f, Y = 0.05f, Scale = PixelArt * 0.5f, Grow = OrbGrow, Lifetime = OrbGrow + 0.02f },
                new Fx { Name = "mar-orb", X = 0.24f, Y = 0.05f, Scale = PixelArt * 0.5f, Delay = OrbGrow, Skip = OrbGrow, Fly = OrbFly, Arc = 3f * Px, SpanHeight = Feet + 13f * Px, Lifetime = OrbFly + 0.02f },
                Mar("prison", OrbGrow + OrbFly, y: 13f, k: 0.92f, follow: true), Mar("bubbles", OrbGrow + OrbFly + 0.15f, k: 0.55f, life: 1f, fade: 0.1f, follow: true),
                Mar("splash", OrbPop), MarHit(OrbPop, 0.95f),
            },
            Status = new Fx { Name = "mar-bubbles", Scale = PixelArt * 0.7f, Y = Feet + 12f * Px }, StatusDelay = OrbPop + 0.35f,
            Hits = new[] { new Vector3(OrbGrow + OrbFly, 0.03f, 0.01f), new Vector3(OrbPop, 0.1f, 0.035f) },
        },
        // 간헐천: 발밑이 끓다가 1.15초에 솟구침
        1 => new FamilyFx
        {
            Key = "Mare", Windup = MarSigil(0.9f), DamageAt = 1.15f,
            Effects = new[] { Mar("geyser", 0f), MarHit(1.15f, 1.15f, 4f), MarHit(1.55f, 0.6f, 10f), MarHit(1.95f, 0.6f, 18f) },
            Hits = new[] { new Vector3(1.15f, 0.12f, 0.035f), new Vector3(1.55f, 0.04f, 0.01f), new Vector3(1.95f, 0.04f, 0.01f) },
            Shakes = new[] { new Vector3(1.15f, 0.06f, 0.3f) },
        },
        // 파도: pixelfx wave-crash 그대로. 물마루가 1.2초에 기준점 앞 23px에 떨어지므로 그만큼 당김
        2 => new FamilyFx
        {
            Key = "Mare", Windup = MarSigil(1.1f), DamageAt = 1.2f,
            Effects = new[] { Mar("wave", 0f, x: -23f, behind: true), MarHit(1.2f, 1f, 2f) },
            Hits = new[] { new Vector3(1.2f, 0.12f, 0.045f) },
            Shakes = new[] { new Vector3(1.2f, 0.06f, 0.3f) },
        },
        // 심해의 촉수: 상대 앞뒤로 솟아 에워쌈
        3 => new FamilyFx
        {
            Key = "Mare", Windup = MarSigil(1.1f), DamageAt = 0.66f,
            Effects = new[]
            {
                Mar("kraken-back", 0f, k: 0.8f, behind: true), Mar("kraken-front", 0f, k: 0.8f),
                MarHit(0.36f, 0.6f, 2f, -8f), MarHit(0.5f, 0.7f, 8f, 8f), MarHit(0.66f, 1.15f, 4f), Mar("splash", 2.75f, k: 0.8f),
            },
            Hits = new[] { new Vector3(0.36f, 0.03f, 0.015f), new Vector3(0.5f, 0.03f, 0.015f), new Vector3(0.66f, 0.12f, 0.04f) },
            Shakes = new[] { new Vector3(0.66f, 0.08f, 0.3f) },
        },
        // 심해 소용돌이: 커다란 물방울이 상대를 감싸고 그 안에서 소용돌이와 용오름이 휘감다가 2.5초에 한 점으로 꺼지며 터짐
        _ => new FamilyFx
        {
            Key = "Mare", Windup = MarSigil(1.1f), DamageAt = SeaBurst,
            Effects = new[]
            {
                new Fx { Name = "mar-deep", FromOwner = false, AtTarget = true, Follow = true, Scale = PixelArt, Order = 1 },
                new Fx { Name = "mar-maelstrom", FromOwner = false, AtTarget = true, Follow = true, Scale = PixelArt * 0.52f, Order = 2, Delay = 0.2f, Lifetime = SeaBurst, Grow = 0.9f, Shrink = 0.35f },
                Spout("mar-spout-back", BehindOrder), Spout("mar-spout-front", SortingOrder),
                MarHit(1f, 0.55f, 6f, -5f), MarHit(1.35f, 0.61f, 10f, 6f), MarHit(1.7f, 0.67f, 14f, -4f), MarHit(2f, 0.73f, 8f, 5f),
                Mar("burst", SeaBurst, k: 0.7f), Mar("splash", SeaBurst, k: 1.2f), MarHit(SeaBurst, 1.4f, 4f),
            },
            Hits = new[]
            {
                new Vector3(1f, 0.04f, 0.015f), new Vector3(1.35f, 0.04f, 0.015f), new Vector3(1.7f, 0.04f, 0.015f), new Vector3(2f, 0.05f, 0.02f),
                new Vector3(SeaBurst, 0.15f, 0.06f),
            },
            Shakes = new[] { new Vector3(SeaBurst, 0.22f, 0.5f) },
        },
    };

    // 테라 (대지·바위): 석화 파쇄와 돌조각 저주, 땅 강타, 바위 던지기, 지진과 바위 가시, 전·후경 분리 대지 분쇄 첨탑
    private static Fx TerSigil(float s) => new() { Name = "ter-sigil", Scale = PixelArt * s };
    private static Fx Ter(string name, float delay = 0f, float x = 0f, float y = 0f, float k = 1f, float life = 0f, float fade = 0f, bool follow = false, bool behind = false)
    {
        var fx = Flo(name, delay, x, y, k, life, fade, follow: follow, behind: behind);
        fx.Name = "ter-" + name;
        return fx;
    }
    private static Fx TerHit(float delay, float k, float y = 0f, float x = 0f) => Ter("hit", delay, x, y + 13f - 26f * k, k, 0.9f, 0.3f);

    private const float TerFly = 0.45f, PetrifyBreak = TerFly + 0.80f;
    private const float SlamHit = 0.16f, BoulderHit = 0.44f, SpikeHit = 0.34f, SpikeSplit = 1.18f;
    private const float SpireCage = 0.20f, SpireRise = 0.33f, SpireBurst = 1.5f;

    private static FamilyFx Terra(int skill) => skill switch
    {
        // 석화 파쇄: 암석 탄이 날아가 적을 돌 껍질로 굳힌 뒤 금이 가며 산산조각 나고, 지속 피해 동안 돌조각과 모래가 맴돌며 깎음
        0 => new FamilyFx
        {
            Key = "Terra", Windup = TerSigil(0.9f), DamageAt = PetrifyBreak,
            Effects = new[]
            {
                new Fx { Name = "ter-shot", X = 0.24f, Y = -0.04f, Scale = PixelArt * 0.9f, Fly = TerFly, Arc = 20f * Px, SpanHeight = Feet + 13f * Px, Lifetime = TerFly + 0.02f },
                TerHit(TerFly, 0.6f), Ter("petrify", TerFly, follow: true),
            },
            Status = new Fx { Name = "ter-curse", Scale = PixelArt }, StatusDelay = PetrifyBreak + 0.05f,
            Hits = new[] { new Vector3(TerFly, 0.04f, 0.015f), new Vector3(PetrifyBreak, 0.11f, 0.035f) },
            Shakes = new[] { new Vector3(PetrifyBreak, 0.06f, 0.25f) },
        },
        // 땅 강타: 발밑에 황금 마력이 응축됐다가 바닥을 강타해 양옆 초승달 충격파와 바위 덩어리들이 솟구침
        1 => new FamilyFx
        {
            Key = "Terra", Windup = TerSigil(0.9f), DamageAt = SlamHit,
            Effects = new[] { Ter("slam") },
            Hits = new[] { new Vector3(SlamHit, 0.12f, 0.04f) },
            Shakes = new[] { new Vector3(SlamHit, 0.10f, 0.32f) },
        },
        // 바위 던지기: 시전자 쪽에서 거대한 회전 바위가 날아와 상대 발밑에 정면 충돌해 암석 파편으로 폭발
        2 => new FamilyFx
        {
            Key = "Terra", Windup = TerSigil(1.1f), DamageAt = BoulderHit,
            Effects = new[] { Ter("boulder") },
            Hits = new[] { new Vector3(BoulderHit, 0.13f, 0.045f) },
            Shakes = new[] { new Vector3(BoulderHit, 0.12f, 0.35f) },
        },
        // 지진과 바위 가시: 시전자 쪽에서 바위들이 물결처럼 솟으며 달려와 상대 발밑에서 3연장 바위 가시가 솟구쳐 꿰뚫음
        3 => new FamilyFx
        {
            Key = "Terra", Windup = TerSigil(1.1f), DamageAt = SpikeHit,
            Effects = new[] { Ter("quake", behind: true), Ter("spike") },
            Hits = new[] { new Vector3(SpikeHit, 0.12f, 0.045f), new Vector3(SpikeSplit, 0.04f, 0.015f) },
            Shakes = new[] { new Vector3(SpikeHit, 0.09f, 0.3f) },
        },
        // 대지 분쇄 첨탑 (궁극기): 전·후경 바위 송곳니가 상대를 한가운데 가두고, 뒤에서 테라 문장 거대 첨탑이 솟아 진동하다 대폭발
        _ => new FamilyFx
        {
            Key = "Terra", Windup = TerSigil(1.1f), DamageAt = SpireBurst,
            Effects = new[] { Ter("ult-back", behind: true), Ter("ult-front") },
            Hits = new[]
            {
                new Vector3(SpireCage, 0.03f, 0.01f), new Vector3(SpireRise, 0.07f, 0.025f),
                new Vector3(SpireBurst, 0.16f, 0.06f),
            },
            Shakes = new[] { new Vector3(SpireRise, 0.10f, 0.28f), new Vector3(SpireBurst, 0.24f, 0.52f) },
        },
    };

    // 루멘 (빛과 철): 빛 화살 연사, 태양 폭발, 빛줄기 포, 빛의 핵, 성철 큐브 감옥. 데미지는 그림이 닿는 순간에
    private static Fx LumSigil(float s) => new() { Name = "lum-sigil", Scale = PixelArt * s };
    private static Fx Lum(string name, float delay = 0f, float y = 0f, float k = 1f, bool follow = true, bool behind = false, int order = 0)
    {
        var fx = Flo(name, delay, y: y, k: k, follow: follow, behind: behind);
        fx.Name = "lum-" + name;
        fx.Order = order;
        return fx;
    }
    private const float LumArrow = 0.28f; // 화살 간격이자 날아가는 시간
    // 지팡이 끝에서 상대 몸 height(발밑 위 px)로 날아가는 빛 화살
    private static Fx LumBolt(int i, float height) => new()
    {
        Name = "lum-bolt", X = 0.24f, Y = -0.04f, Scale = PixelArt, MaxTilt = 90f,
        Delay = i * LumArrow, Fly = LumArrow, Arc = 0.001f, SpanHeight = Feet + height * Px, Lifetime = LumArrow + 0.01f,
    };
    private const float LumSun = 1.17f; // 태양이 줄었다가 터지는 시점
    private const float LumBeam = 1f, LumBeamHit = 1.15f; // 구슬을 다 모아 쏘는 시점, 빛줄기가 닿는 시점
    private const float HaloBurst = 2.85f; // 조인 고리가 떨다가 깨지는 시점
    private const float LumLock = 0.36f, LumPulse1 = 0.92f, LumPulse2 = 1.34f, LumPulse3 = 1.72f, LumBurst = 2.12f;

    private static FamilyFx Lumen(int skill) => skill switch
    {
        // 빛 화살 연사: 4발이 차례로 날아가 꽂힘. 지속 피해 동안 가슴에 태양 낙인이 맥박처럼 번쩍임
        0 => new FamilyFx
        {
            Key = "Lumen", Windup = LumSigil(0.9f), DamageAt = LumArrow,
            Status = new Fx { Name = "lum-brand", Scale = PixelArt, Y = Feet + 11f * Px }, StatusDelay = LumArrow * 4f + 0.05f,
            Effects = new[]
            {
                LumBolt(0, 13f), LumBolt(1, 18f), LumBolt(2, 9f), LumBolt(3, 15f),
                Lum("hit", LumArrow, 13f, follow: false), Lum("hit", LumArrow * 2f, 18f, follow: false),
                Lum("hit", LumArrow * 3f, 9f, follow: false), Lum("hit", LumArrow * 4f, 15f, follow: false),
            },
            Hits = new[]
            {
                new Vector3(LumArrow, 0.04f, 0.015f), new Vector3(LumArrow * 2f, 0.04f, 0.015f),
                new Vector3(LumArrow * 3f, 0.04f, 0.015f), new Vector3(LumArrow * 4f, 0.08f, 0.03f),
            },
        },
        // 태양 폭발: 상대 몸에서 태양이 1초 동안 커졌다가 터짐
        1 => new FamilyFx
        {
            Key = "Lumen", Windup = LumSigil(0.9f), DamageAt = LumSun,
            Effects = new[] { Lum("sun", y: 13f) },
            Hits = new[] { new Vector3(LumSun, 0.12f, 0.04f) },
            Shakes = new[] { new Vector3(LumSun, 0.08f, 0.3f) },
        },
        // 빛줄기 포: 지팡이 끝에 빛을 1초 모았다가 굵은 빛줄기로 (시트는 120px, 상대까지 늘임)
        2 => new FamilyFx
        {
            Key = "Lumen", Windup = LumSigil(1.1f), DamageAt = LumBeamHit,
            Effects = new[]
            {
                new Fx { Name = "lum-beam", X = 0.24f + 9f * Px, Y = -0.04f, Scale = PixelArt, Delay = LumBeam, Span = new Vector2(120f, 0f), SpanHeight = Feet + 12f * Px },
                new Fx { Name = "lum-ball", X = 0.24f + 9f * Px, Y = -0.04f, Scale = PixelArt, Order = SortingOrder + 1 },
            },
            Hits = new[]
            {
                new Vector3(LumBeamHit, 0.08f, 0.02f), new Vector3(1.4f, 0.03f, 0.01f), new Vector3(1.65f, 0.03f, 0.01f),
                new Vector3(1.9f, 0.03f, 0.01f), new Vector3(2.15f, 0.06f, 0.02f),
            },
            Shakes = new[] { new Vector3(LumBeamHit, 0.05f, 1f) },
        },
        // 빛의 핵: 머리 위 구체를 돌던 고리가 하나씩 떨어져 조이고, 떨다가 깨지며 터짐
        3 => new FamilyFx
        {
            Key = "Lumen", Windup = LumSigil(1.1f), DamageAt = HaloBurst,
            Effects = new[] { Lum("halo", y: 1f, behind: true), Lum("halo-front", y: 1f) },
            Hits = new[]
            {
                new Vector3(1.15f, 0.04f, 0.01f), new Vector3(1.65f, 0.04f, 0.01f), new Vector3(2.15f, 0.05f, 0.01f),
                new Vector3(HaloBurst, 0.13f, 0.045f),
            },
            Shakes = new[] { new Vector3(HaloBurst, 0.09f, 0.3f) },
        },
        // 성철 큐브 감옥 (궁극기): 큐브가 상대를 가두고 조여들다가 깨지며 빛기둥이 내리꽂힘
        // 큐브는 잘게 그린 시트라 0.6. 유니티 시트 한도(4096) 때문에 가두는 부분(cage)과 폭발(blast)을 나눔
        _ => new FamilyFx
        {
            Key = "Lumen", Windup = LumSigil(1.1f), DamageAt = LumBurst,
            Effects = new[]
            {
                Lum("circle", y: 1f, order: BehindOrder - 1),
                Lum("cage-back", k: 0.6f, behind: true), Lum("cage-front", k: 0.6f),
                Lum("blast-back", LumBurst, k: 0.6f, behind: true), Lum("blast-front", LumBurst, k: 0.6f),
            },
            Hits = new[]
            {
                new Vector3(LumLock, 0.03f, 0.01f), new Vector3(LumPulse1, 0.04f, 0.012f),
                new Vector3(LumPulse2, 0.05f, 0.015f), new Vector3(LumPulse3, 0.06f, 0.018f),
                new Vector3(LumBurst, 0.18f, 0.06f),
            },
            Shakes = new[]
            {
                new Vector3(LumLock, 0.05f, 0.18f), new Vector3(LumPulse3, 0.07f, 0.20f),
                new Vector3(LumBurst, 0.24f, 0.65f), new Vector3(LumBurst + 0.22f, 0.14f, 0.35f),
            },
        },
    };

    // 카이루스 (하늘과 바람): 1스킬 깃털 칼날·바람 상처, 2스킬 공기 압축, 3스킬 질풍 회오리, 4스킬 칼바람
    private static Fx CaeSigil(float s) => new() { Name = "cae-sigil", Scale = PixelArt * s };
    private static Fx Cae(string name, float delay = 0f, float x = 0f, float y = 0f, float k = 1f, float life = 0f, float fade = 0f, bool flip = false)
    {
        var fx = Flo(name, delay, x, y, k, life, fade, flip: flip);
        fx.Name = "cae-" + name;
        return fx;
    }

    private const float CycloneHit = 0.8f, CycloneBurst = 1.65f; // 회오리가 부딪히는, 터지는 시점
    private const float FeatherFly = 0.24f, FeatherPop = 1.62f; // 깃털이 나는 시간, 꽂힌 깃털이 터지는 시점
    private const float PressPop = 1f, LastCut = 1.5f; // 압축된 공기가 터지는, 마지막으로 크게 베는 시점
    private static readonly float[] FeatherShot = { 0.5f, 0.64f, 0.78f, 0.92f, 1.08f }; // 깃털이 떠나는 시점
    // 시전자 머리 위 (x, y)px에 떠 있던 깃털이 상대 몸 height(발밑 위 px)로 날아감
    private static Fx CaeFeather(int i, float x, float y, float height) => new()
    {
        Name = "cae-feather-fly", X = (x + 11f) * Px, Y = Feet + y * Px, Scale = PixelArt, Aim = 13.2f,
        Delay = FeatherShot[i], Fly = FeatherFly, Arc = 0.001f, SpanHeight = Feet + height * Px, Lifetime = FeatherFly + 0.01f,
    };
    private static Fx CaeAt(string name) => new() { Name = "cae-" + name, FromOwner = false, AtTarget = true, Follow = true, Scale = PixelArt };
    private static FamilyFx Caelus(int skill) => skill switch
    {
        // 1스킬 (깃털 칼날): 시전자 위로 떠오른 깃털 5개가 차례로 날아가 꽂히고 1.62초에 한꺼번에 터져 흩어짐. 지속 피해 동안 얇은 바람이 몸을 돌며 벰
        0 => new FamilyFx
        {
            Key = "Caelus", Windup = CaeSigil(0.9f), DamageAt = FeatherPop,
            Effects = new[]
            {
                new Fx { Name = "cae-feather-ready", Scale = PixelArt, Follow = true },
                CaeFeather(0, 14f, 36f, 14f), CaeFeather(1, 22f, 51f, 8f), CaeFeather(2, -4f, 46f, 21f),
                CaeFeather(3, -18f, 58f, 18f), CaeFeather(4, -28f, 38f, 22f),
                CaeAt("feather-stuck"),
            },
            Status = new Fx { Name = "cae-feather-wound", Scale = PixelArt }, StatusDelay = FeatherPop + 0.18f,
            Hits = FeatherShot.Select(t => new Vector3(t + FeatherFly, 0.03f, 0.012f)).Append(new Vector3(FeatherPop, 0.1f, 0.035f)).ToArray(),
            Shakes = new[] { new Vector3(FeatherPop, 0.06f, 0.24f) },
        },
        // 2스킬 (공기 압축): 사방의 공기가 상대에게 빨려들어 투명한 공으로 뭉쳤다가 1초에 터짐
        1 => new FamilyFx
        {
            Key = "Caelus", Windup = CaeSigil(0.9f), DamageAt = PressPop,
            Effects = new[] { CaeAt("press") },
            Hits = new[] { new Vector3(PressPop, 0.12f, 0.045f) },
            Shakes = new[] { new Vector3(PressPop, 0.09f, 0.3f) },
        },
        // 3스킬 (질풍 회오리): 시전자 앞에서 생긴 작은 회오리가 0.8초에 달려가 부딪히고, 적을 감싸며 커지다 1.65초에 터짐
        2 => new FamilyFx
        {
            Key = "Caelus", Windup = CaeSigil(1.1f), DamageAt = CycloneBurst,
            Effects = new[]
            {
                new Fx { Name = "cae-cyclone-run", X = 0.35f, Scale = PixelArt, Fly = CycloneHit },
                new Fx { Name = "cae-cyclone", FromOwner = false, AtTarget = true, Follow = true, Scale = PixelArt, Delay = CycloneHit },
            },
            Hits = new[]
            {
                new Vector3(CycloneHit, 0.06f, 0.025f), new Vector3(1.05f, 0.03f, 0.01f), new Vector3(1.3f, 0.03f, 0.01f),
                new Vector3(CycloneBurst, 0.14f, 0.05f),
            },
            Shakes = new[] { new Vector3(CycloneHit, 0.05f, 0.2f), new Vector3(CycloneBurst, 0.12f, 0.35f) },
        },
        // 4스킬 (칼바람): 가는 바람이 여러 방향에서 점점 빠르게 9번 베고, 잠깐 멎었다가 1.5초에 크게 한 번 가름
        _ => new FamilyFx
        {
            Key = "Caelus", Windup = CaeSigil(1.1f), DamageAt = LastCut,
            Effects = new[] { CaeAt("cuts") },
            Hits = new[] { 0.15f, 0.36f, 0.54f, 0.69f, 0.81f, 0.91f, 0.99f, 1.06f, 1.12f }
                .Select(t => new Vector3(t, 0.02f, 0.008f)).Append(new Vector3(LastCut, 0.14f, 0.05f)).ToArray(),
            Shakes = new[] { new Vector3(LastCut, 0.12f, 0.32f) },
        },
    };

    // 카이루스 궁극기 (폭풍의 눈): 상대 위 하늘이 소용돌이로 열리고 회오리가 조여든 뒤 빛기둥이 내리꽂히며 돌풍이 퍼짐
    // 유니티 시트 한도(4096) 때문에 모이는 부분(gather)과 터지는 부분(blast)을 나눔. 그동안 배경만 40% 어둡게 (유닛 뒤 막)
    private const float CaeStrike = 44f / 30f; // 빛기둥이 꽂히는 프레임
    private static Fx CaeUlt(string name, float delay = 0f, bool behind = false) => new()
    {
        Name = "cae-ult-" + name, FromOwner = false, AtTarget = true, Follow = true, Scale = PixelArt * 0.6f, Delay = delay, Behind = behind,
    };

    private static FamilyFx CaelusUltimate() => new()
    {
        Key = "Caelus", Windup = new Fx { Name = "cae-ult-sigil", Scale = PixelArt * 0.75f }, DamageAt = CaeStrike,
        Effects = new[]
        {
            new Fx { Name = "cae-dim", FromOwner = false, Scale = 160f, Order = 1 },
            new Fx { Name = "cae-ult-crest", Scale = PixelArt * 0.6f, Follow = true, Behind = true },
            CaeUlt("gather-back", behind: true), CaeUlt("gather-front"),
            CaeUlt("blast-back", CaeStrike, true), CaeUlt("blast-front", CaeStrike),
        },
        Hits = new[]
        {
            new Vector3(CaeStrike, 0.16f, 0.06f), new Vector3(CaeStrike + 0.35f, 0.03f, 0.01f),
            new Vector3(CaeStrike + 0.65f, 0.03f, 0.01f), new Vector3(CaeStrike + 0.95f, 0.03f, 0.01f),
        },
        Shakes = new[] { new Vector3(CaeStrike, 0.22f, 0.6f), new Vector3(CaeStrike + 0.5f, 0.05f, 0.5f) },
    };

    // 모르스 (저주와 죽음): 원혼 소용돌이, 해골 저주, 망자의 손, 사신의 낫. 그림은 적 뒤(back)와 앞(front)으로 나뉨
    private static Fx MorSigil(float s) => new() { Name = "mor-rune", Scale = PixelArt * s };
    private const float WraithDive = 1.2f, SkullSlam = 2.12f, BloodBurst = 1.98f, ReapBurst = 1.12f; // 피해가 들어가는 시점
    private static Fx MorAt(string name, bool behind = false) => new()
    {
        Name = "mor-" + name, FromOwner = false, AtTarget = true, Follow = true, Scale = PixelArt, Behind = behind,
    };
    private static Fx[] MorPair(string name) => new[] { MorAt(name + "-back", true), MorAt(name + "-front") };

    private static FamilyFx Mors(int skill) => skill switch
    {
        // 원혼 소용돌이: 땅에서 솟은 해골 여섯이 적을 돌며 조여들다 1.2초에 한꺼번에 파고들어 터짐. 지속 피해 동안 셋이 남아 맴돎
        0 => new FamilyFx
        {
            Key = "Mors", Windup = MorSigil(0.9f), DamageAt = WraithDive,
            Effects = MorPair("swarm"),
            Status = new Fx { Name = "mor-haunt", Scale = PixelArt }, StatusDelay = WraithDive + 0.25f,
            Hits = new[] { new Vector3(WraithDive, 0.12f, 0.045f) },
            Shakes = new[] { new Vector3(WraithDive, 0.09f, 0.3f) },
        },
        // 해골 저주: 적 뒤 허공에 저주 문양이 그려지고, 그 안에서 나온 해골이 2.12초에 내리꽂힘
        1 => new FamilyFx
        {
            Key = "Mors", Windup = MorSigil(0.9f), DamageAt = SkullSlam,
            Effects = MorPair("brand"),
            Hits = new[] { new Vector3(1.12f, 0.03f, 0.01f), new Vector3(SkullSlam, 0.14f, 0.05f) },
            Shakes = new[] { new Vector3(SkullSlam, 0.1f, 0.32f) },
        },
        // 망자의 손: 피 웅덩이에서 솟은 손들이 적을 붙잡아 끌어내리고 1.98초에 피가 솟구침
        2 => new FamilyFx
        {
            Key = "Mors", Windup = MorSigil(1.1f), DamageAt = BloodBurst,
            Effects = MorPair("graves"),
            Hits = new[] { new Vector3(0.62f, 0.03f, 0.01f), new Vector3(0.8f, 0.04f, 0.015f), new Vector3(BloodBurst, 0.14f, 0.05f) },
            Shakes = new[] { new Vector3(BloodBurst, 0.1f, 0.32f) },
        },
        // 사신의 낫: 큰 낫이 X자로 두 번 베고, 1.12초에 한가운데가 검은 별로 찢어지며 터짐
        _ => new FamilyFx
        {
            Key = "Mors", Windup = MorSigil(1.1f), DamageAt = ReapBurst,
            Effects = MorPair("harvest"),
            Hits = new[] { new Vector3(0.26f, 0.05f, 0.02f), new Vector3(0.72f, 0.05f, 0.02f), new Vector3(ReapBurst, 0.15f, 0.055f) },
            Shakes = new[] { new Vector3(0.26f, 0.04f, 0.15f), new Vector3(0.72f, 0.04f, 0.15f), new Vector3(ReapBurst, 0.13f, 0.35f) },
        },
    };

    // 모르스 궁극기 (종말의 계약): 경기장이 핏빛으로 어두워지고 적 뒤에 고딕 석문이 솟아 쇠사슬로 적을 묶고 영혼을 빨아들인 뒤,
    // 2.62초에 칼 십자가가 번쩍이며 사슬이 끊어지고 붉은 빛기둥이 적을 뚫고 솟음
    private const float MorGrab = 1.18f, MorStrike = 2.62f; // 사슬에 묶이는, 빛기둥이 솟는 시점
    private static Fx MorPact(string name, bool behind = false) => new()
    {
        Name = "mor-pact-" + name, FromOwner = false, AtTarget = true, Follow = true, Scale = PixelArt, Behind = behind,
    };

    private static FamilyFx MorsUltimate() => new()
    {
        Key = "Mors", Windup = MorSigil(1.1f), DamageAt = MorStrike,
        Effects = new[]
        {
            new Fx { Name = "mor-pact-dim", FromOwner = false, Scale = 160f, Order = 1 },
            MorPact("back", true), MorPact("front"),
        },
        Hits = new[]
        {
            new Vector3(MorGrab, 0.04f, 0.012f), new Vector3(MorStrike, 0.18f, 0.06f),
            new Vector3(MorStrike + 0.25f, 0.04f, 0.015f), new Vector3(MorStrike + 0.5f, 0.03f, 0.01f),
        },
        Shakes = new[] // 문이 세 번에 나눠 솟을 때, 빛기둥이 솟을 때
        {
            new Vector3(0f, 0.05f, 0.2f), new Vector3(0.24f, 0.05f, 0.2f), new Vector3(0.46f, 0.07f, 0.24f),
            new Vector3(MorStrike, 0.25f, 0.6f),
        },
    };

    // 훈련병 마법사 공용 (모든 가문이 같은 그림, 색만 가문 색): 마력 낙인, 충전탄, 마력 광선, 마력 폭발, 마력 폭주
    // 시트는 파란 기준색. 선딜 마법진은 가문 것을 그대로 씀
    private const float BrandPop = 0.5f, BrandRunes = 1.5f; // 낙인이 터지는, 문양이 몸을 돌기 시작하는 시점
    private const float RecShoot = 0.9f, RecFly = 0.32f;    // 충전탄을 쏘는 시점, 날아가는 시간
    private const float RayHit = 0.1f, BurstHit = 1.4f, SurgeHit = 1.5f;
    private static Fx RecAt(string name, float delay = 0f, bool behind = false) => new()
    {
        Name = "rec-" + name, FromOwner = false, AtTarget = true, Follow = true, Scale = PixelArt, Delay = delay, Behind = behind,
    };
    private static Fx RecHand(string name) => new() { Name = "rec-" + name, X = 0.24f + 3f * Px, Y = -0.04f, Scale = PixelArt }; // 지팡이 끝

    private static FamilyFx RecruitMage(int skill)
    {
        var fx = skill switch
        {
            // 마력 낙인: 적 몸에 모인 마력이 0.5초에 터지고, 문양 넷이 지속 피해 동안 몸을 돎
            0 => new FamilyFx
            {
                DamageAt = BrandPop, Effects = new[] { RecAt("brand") },
                Status = new Fx { Name = "rec-runes", Scale = PixelArt }, StatusDelay = BrandRunes,
                Hits = new[] { new Vector3(BrandPop, 0.09f, 0.03f) },
            },
            // 충전탄: 지팡이 끝에 0.9초 동안 모은 큰 마력탄을 던짐
            1 => new FamilyFx
            {
                DamageAt = RecShoot + RecFly, Effects = new[] { RecHand("charge"), RecHand("big"), RecAt("blast", RecShoot + RecFly) },
                Hits = new[] { new Vector3(RecShoot + RecFly, 0.12f, 0.045f) },
                Shakes = new[] { new Vector3(RecShoot + RecFly, 0.07f, 0.25f) },
            },
            // 마력 광선: 지팡이 끝에서 1초 동안 이어지는 광선 (시트는 109px, 상대까지 늘임)
            2 => new FamilyFx
            {
                DamageAt = RayHit, Effects = new[] { RecHand("ray") },
                Hits = new[] { new Vector3(RayHit, 0.05f, 0.015f), new Vector3(0.4f, 0.03f, 0.01f), new Vector3(0.7f, 0.03f, 0.01f), new Vector3(1f, 0.05f, 0.015f) },
                Shakes = new[] { new Vector3(RayHit, 0.03f, 0.9f) },
            },
            // 마력 폭발: 적 뒤에서 마력 소용돌이가 세 번 부풀다 오그라들고 1.4초에 터짐
            3 => new FamilyFx
            {
                DamageAt = BurstHit, Effects = new[] { RecAt("burst-back", behind: true), RecAt("burst") },
                Hits = new[] { new Vector3(BurstHit, 0.13f, 0.045f) },
                Shakes = new[] { new Vector3(BurstHit, 0.09f, 0.3f) },
            },
            // 마력 폭주 (궁극기): 머리 위 마법진 셋이 하나로 합쳐지고 1.5초에 빛기둥이 내리꽂힘
            _ => new FamilyFx
            {
                DamageAt = SurgeHit, Effects = new[] { RecAt("surge-back", behind: true), RecAt("surge") },
                Hits = new[]
                {
                    new Vector3(SurgeHit, 0.15f, 0.05f), new Vector3(1.72f, 0.03f, 0.01f), new Vector3(1.92f, 0.03f, 0.01f),
                    new Vector3(2.12f, 0.03f, 0.01f), new Vector3(2.32f, 0.03f, 0.01f),
                },
                Shakes = new[] { new Vector3(SurgeHit, 0.18f, 0.5f), new Vector3(SurgeHit + 0.3f, 0.04f, 0.5f) },
            },
        };
        fx.Key = PixelFxFamilyColors.Recruit;
        fx.Tint = true;
        if (skill == 1) (fx.Effects[1].Delay, fx.Effects[1].Fly, fx.Effects[1].Arc, fx.Effects[1].SpanHeight, fx.Effects[1].Lifetime, fx.Effects[1].MaxTilt) = (RecShoot, RecFly, 0.001f, Feet + 14f * Px, RecFly + 0.01f, 90f);
        if (skill == 2) (fx.Effects[0].Span, fx.Effects[0].SpanHeight) = (new Vector2(109f, 0f), Feet + 13f * Px);
        return fx;
    }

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

    // 이그니스: 그림은 기본 불 이펙트 그대로, 데미지만 화염이 닿거나 터지는 순간에
    private static FamilyFx Ignis(int skill)
    {
        var hit = new[] { 0.55f, 0.33f, 1f, 0.32f, 0.63f }[skill];
        return new FamilyFx { Key = "Ignis", Effects = MageSkills[skill].Effects, DamageAt = hit, Hits = new[] { new Vector3(hit, skill == 4 ? 0.15f : 0.09f, skill == 4 ? 0.045f : 0.025f) } };
    }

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

    // 시트가 없거나 유니티 한도(4096)를 넘는 가문은 빼고 기본 그림으로 (선딜 그림이 하나라도 없으면 전 가문 마법진이 빠지고, 큰 시트는 줄어들며 잘못 잘림)
    private static bool HasSheets(FamilyFx f)
    {
        var missing = f.Effects.Append(f.Windup).Append(f.Status).Where(e => e != null && !SheetReady(e.Name)).Select(e => e.Name).Distinct().ToArray();
        if (missing.Length > 0) Debug.LogWarning($"pixelfx: {f.Key} 시트가 없거나 너무 큼, 건너뜀 ({string.Join(", ", missing)})");
        return missing.Length == 0;
    }

    private static bool SheetReady(string name)
    {
        var png = $"{FxDir}/Sheets/{name}.png";
        if (!File.Exists(png) || !File.Exists($"{FxDir}/Sheets/{name}.json")) return false;
        using var r = new BinaryReader(File.OpenRead(png));
        var h = r.ReadBytes(24); // PNG 헤더의 가로, 세로
        return h.Length == 24 && (h[18] << 8 | h[19]) <= 4096 && (h[22] << 8 | h[23]) <= 4096;
    }

    [MenuItem("Tools/pixelfx/스킬 이펙트 교체 (마법사)")]
    public static void ApplyMage()
    {
        for (var i = 0; i < MageSkills.Length; i++)
        {
            MageSkills[i].Families = i == MageSkills.Length - 1
                ? new[] { Ignis(i), Astra(i), Nox(i), Fulger(i), Flora(i), Mare(i), Terra(i), Lumen(i), CaelusUltimate(), MorsUltimate(), RecruitMage(i) }
                : new[] { Ignis(i), Astra(i), Nox(i), Fulger(i), Flora(i), Mare(i), Terra(i), Lumen(i), Caelus(i), Mors(i), RecruitMage(i) };
            MageSkills[i].Families = MageSkills[i].Families.Where(HasSheets).ToArray();
        }
        Import(MageSkills);
        EnsureFamilyColors(); // 훈련병 공용 이펙트의 가문 색
        foreach (var s in MageSkills) Set(s);
        AssetDatabase.SaveAssets();
        Debug.Log($"pixelfx: 마법사 스킬 이펙트 적용 (훈련병 공용 {MageSkills.Count(s => s.Families.Any(f => f.Key == PixelFxFamilyColors.Recruit))}/{MageSkills.Length}개, 데미지 시점 {MageSkills.Sum(s => s.Families.Count(f => f.DamageAt > 0f))}개)");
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
    private const int OverheadSwing = 0;  // 0_Attack_Normal, 0.17초에 들고 0.25초에 내리침
    private const int HeavyChop = 5;      // AxeAttack_1, 0.3초까지 크게 들고 0.47초쯤 내려침

    // 방패병(군단병) "군단의 환영": 빛의 병사(시전자 모습 그대로, 가문 색)가 같이 싸움. 열 가문 공용, 색만 다름
    // 맞으면 시전이 끊기므로 선딜 없이 바로 나오고, 효과만 그림이 닿는 순간에 (DamageAt). 유닛 위치는 그대로, 그림만 움직임
    private static readonly SkillFx[] LegionarySkills =
    {
        // 군단 협공 (가까운 적 기절 2초): 환영이 뛰어올라 내려치고, 시전자가 방패로 올려쳐 띄움
        new()
        {
            Prefab = "Legionary/Legionary_Tier2_1", Skill = "3_Legionary/LEG_T2_1_S", AnimationIndex = HeavyChop, Windup = 0f, Recovery = 1.1f,
            Legion = PixelFxLegion.Kind.Strike, DamageAt = 1.14f, LegionHold = 2f, LegionSheets = new[] { "call", "slam", "upper", "daze", "spark", "star" },
        },
        // 군단 돌진 (가까운 적): 환영 둘과 쐐기꼴로 들이받음
        new()
        {
            Prefab = "Legionary/LEG_T2_2_P", Skill = "3_Legionary/LEG_T2_2_S", AnimationIndex = HeavyChop, Windup = 0f, Recovery = 1.4f,
            Legion = PixelFxLegion.Kind.Charge, DamageAt = 1.02f, LegionSheets = new[] { "call", "glint", "rush", "ram", "star" },
        },
        // 군단의 함성 (가까운 적 도발 5초): 환영 셋과 방패를 두 번 두드림
        new()
        {
            Prefab = "Legionary/Legionary_Tier3_1", Skill = "3_Legionary/LEG_T3_1_S", AnimationIndex = OverheadSwing, Windup = 0f,
            Legion = PixelFxLegion.Kind.Taunt, DamageAt = 1.2f, LegionHold = 5f, LegionSheets = new[] { "taunt", "spark" },
        },
        // 군단 방패벽 (자신 4초 방어력 +50%): 환영 셋이 앞에 서서 버프 동안 따라다니며 막음
        new()
        {
            Prefab = "Legionary/Legionary_Tier3_2", Skill = "3_Legionary/LEG_T3_2_S", AnimationIndex = OverheadSwing, Windup = 0f, Recovery = 0.7f,
            Legion = PixelFxLegion.Kind.Wall, DamageAt = 0.66f, LegionHold = 4f, LegionSheets = new[] { "wall", "blow", "leave" },
        },
        // 궁극기 수호의 방패 (아군 전원 2초 무적): 거대한 방패를 들고 뛰어올라 내리꽂는 순간부터 무적, 아군마다 작은 방패 둘이 돎
        new()
        {
            Prefab = "Legionary/Legionary_Ultimate", Skill = "3_Legionary/LEG_U_S", AnimationIndex = OverheadSwing, Windup = 0f, Recovery = 1.5f,
            Legion = PixelFxLegion.Kind.Shield, DamageAt = 0.98f / 1.3f + 0.56f, LegionHold = 2f,
            LegionSheets = new[] { "great", "greatbreak", "grow", "gleam", "floor", "floor-stone", "pillar", "burst", "slabb", "slabb-stone", "slabf", "slabf-stone", "bless", "keep", "ward" },
        },
    };

    // 재질 (없으면 만듦)
    private static Material LegionMaterial(string name)
    {
        var path = $"{FxDir}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat) return mat;
        mat = new Material(AssetDatabase.LoadAssetAtPath<Shader>($"{FxDir}/{name}.shader"));
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    [MenuItem("Tools/pixelfx/스킬 이펙트 교체 (방패병)")]
    public static void ApplyLegionary()
    {
        EnsureFamilyColors();
        Import(LegionarySkills);
        foreach (var n in LegionarySkills.SelectMany(s => s.LegionSheets).Append("orb").Distinct()) PixelFxImporter.ImportSheet("lgn-" + n);
        foreach (var s in LegionarySkills) Set(s);
        AssetDatabase.SaveAssets();
        Debug.Log("pixelfx: 방패병 스킬 이펙트 적용");
    }

    // 척후병 모션: 2_Attack_Bow (궁수 평타), 0.33초쯤 시위를 다 당기고 놓음
    private const int Bow = 2;
    private const float BowDrawn = 0.33f, BowLoose = 0.03f; // 시위를 다 당긴 시점, 선딜 끝보다 먼저 놓는 시간
    private const int Shade = 59; // 이펙트 바로 밑
    private const float ArrowTip = 0.2f; // 화살 그림은 촉이 기준점이라 앞으로 당겨 판정 가운데에

    // 척후병(궁수): 화살은 투사체 그림을 바꾸고, 맞힌 상대마다 타격 이펙트. 궁극기는 아직 pixelfx 원본을 바람 초록으로
    private static readonly SkillFx[] SkirmisherSkills =
    {
        // 열 가문이 같이 쓰므로 그림은 화살, 빛, 바람, 매만 쓰고 색만 가문 색으로 (BowTint, ski-* 시트)
        // 선딜 동안 시위를 당기는 빛의 활이 쏘는 순간 튕기며 사라짐. 화살 판정은 그림 길이에 맞춰 짧게 (HitLength)
        // 그늘(Shade 순서)은 밝은 바닥에서 빛이 묻히지 않게 바로 밑에 까는 어두운 그림. 활은 바람 두 가닥을 꼰 모양 (네 스킬과 궁극기가 같음)
        // 반동 사격 (가까운 적): 1초 동안 당겨 쏘고, 그 반동으로 뒤로 1.5칸 미끄러짐. 화살이 박히고 0.05초 뒤 등 뒤로 빛이 터지며 데미지
        new()
        {
            Prefab = "Skimisher/Ski_T2_1_ArrowBackStep", Skill = "4_Skimisher/SKM_T2_1_S", AnimationIndex = Bow, Family = true, BowTint = true,
            WindupFx = new Fx { Name = "ski-draw-1", Scale = PixelArt }, WindupMore = new[] { new Fx { Name = "ski-draw-1s", Scale = PixelArt, Order = Shade } },
            WindupPrefab = "Skimisher/SKM_T2_1_W", PoseAt = BowDrawn, PoseResume = BowLoose, PoseSlow = true, FaceWindup = true, KeepWindup = true,
            Art = new Fx { Name = "ski-arrow-1", Scale = PixelArt, X = ArrowTip, Y = 0f }, ArtShade = new Fx { Name = "ski-arrow-1s", Scale = PixelArt, X = ArrowTip, Y = 0f, Order = Shade },
            Trail = new Fx { Name = "ski-trail-1", Scale = PixelArt }, Speed = 13f, FrontDistance = 0.3f, HitLength = 0.6f, StepTime = 0.55f,
            ArtHit = new[]
            {
                new Fx { Name = "ski-hit-1", FromOwner = false, Scale = PixelArt },
                new Fx { Name = "ski-hit-1b", FromOwner = false, Scale = PixelArt, Behind = true },
                new Fx { Name = "ski-hit-1s", FromOwner = false, Scale = PixelArt, Order = Shade },
            },
            HitWait = 0.05f, HitShake = new Vector2(0.045f, 0.2f), Kick = new Vector2(0.08f, 0.04f),
            Effects = new[]
            {
                new Fx { Name = "ski-loose-1", Scale = PixelArt },
                new Fx { Name = "ski-bow-1", Scale = PixelArt, Follow = true },
                new Fx { Name = "ski-bow-1s", Scale = PixelArt, Follow = true, Order = Shade },
            },
            Afterimage = true, GhostCount = 3, GhostInterval = 0.05f, GhostFade = 0.2f, GhostFamily = true,
            Shakes = new[] { new Vector3(0f, 0.04f, 0.17f) },
        },
        // 공속 버프 (아군 전원 5초): 빛의 매가 날아올라 머리 위를 돌고 내려앉으면 깃털이 터지며 바람 활이 깨어남
        // 아군마다 빛이 감기고, 버프가 끝날 때까지 허리께에 옅은 바람이 돎
        new()
        {
            Prefab = "Skimisher/Skimisher_Tier2_2", Skill = "4_Skimisher/SKM_T2_2_S", Family = true, BowTint = true,
            Effects = new[]
            {
                new Fx { Name = "ski-hawk-back", Scale = PixelArt, Follow = true, Behind = true, Skip = 0.1f },
                new Fx { Name = "ski-hawk", Scale = PixelArt, Follow = true, Skip = 0.1f },
                new Fx { Name = "ski-hawk-s", Scale = PixelArt, Follow = true, Order = Shade, Delay = 1.75f },
                new Fx { Name = "ski-hawk-ally", Scale = PixelArt, Follow = true, Delay = 1.8f },
                new Fx { Name = "ski-hawk-ally", FromOwner = false, Scale = PixelArt, Allies = true, NotSelf = true, Follow = true, Delay = 1.88f },
            },
            Aura = new Fx { Name = "ski-breeze", Scale = PixelArt, Delay = 2.2f, Lifetime = 5f }, AuraBack = new Fx { Name = "ski-breeze-b", Scale = PixelArt },
        },
        // 빠방 쾅 (가까운 적에게 3발): 두 발을 0.14초 간격으로 쏘고, 0.5초 다시 당겨 강한 한 발. 데미지 25, 25, 50 (SO LastSpawn*)
        // 앞의 두 발은 몸에 박힌 채 떨다가 마지막 발과 같이 터짐. 활은 첫 발에서 한 번만 나와 세 발 내내 시전자를 따라다님
        new()
        {
            Prefab = "Skimisher/Ski_T3_2_Arrow", Skill = "4_Skimisher/SKM_T3_1_S", AnimationIndex = Bow, Family = true, BowTint = true,
            WindupFx = new Fx { Name = "ski-draw-3", Scale = PixelArt }, WindupMore = new[] { new Fx { Name = "ski-draw-3s", Scale = PixelArt, Order = Shade } },
            WindupPrefab = "Skimisher/SKM_T3_1_W", PoseAt = BowDrawn, PoseResume = BowLoose, PoseSlow = true, FaceWindup = true, KeepWindup = true,
            Art = new Fx { Name = "ski-arrow-3", Scale = PixelArt, X = ArrowTip, Y = 0f }, ArtShade = new Fx { Name = "ski-arrow-3s", Scale = PixelArt, X = ArrowTip, Y = 0f, Order = Shade },
            Trail = new Fx { Name = "ski-trail-3", Scale = PixelArt }, Speed = 17f, HitLength = 0.6f,
            ArtHit = new[]
            {
                new Fx { Name = "ski-pin-1", FromOwner = false, Scale = PixelArt, Lifetime = 0.95f, Fade = 0.15f },
                new Fx { Name = "ski-pin-1s", FromOwner = false, Scale = PixelArt, Lifetime = 0.95f, Fade = 0.15f, Order = Shade },
            },
            ArtAgain = new[]
            {
                new Fx { Name = "ski-pin-2", FromOwner = false, Scale = PixelArt, Lifetime = 0.95f, Fade = 0.15f },
                new Fx { Name = "ski-pin-2s", FromOwner = false, Scale = PixelArt, Lifetime = 0.95f, Fade = 0.15f, Order = Shade },
            },
            Kick = new Vector2(0.05f, 0.02f),
            Effects = new[]
            {
                new Fx { Name = "ski-bow-3", Scale = PixelArt, Follow = true, Once = 2f },
                new Fx { Name = "ski-bow-3s", Scale = PixelArt, Follow = true, Once = 2f, Order = Shade },
            },
            Repeat = new[] { 0.14f, 0.31f }, RepeatFroms = new[] { 0.28f, 0f }, RepeatOnce = 2f,
        },
        // 마지막 강한 한 발: 박히고 0.07초 숨을 멈췄다가 세 발이 한꺼번에 등 뒤로 터짐. 데미지도 그때
        new()
        {
            Prefab = "Skimisher/SKM_T3_1_H", Shared = "Skimisher/Ski_T3_2_Arrow", Skill = "4_Skimisher/SKM_T3_1_S", LastShot = true, Family = true, BowTint = true,
            Art = new Fx { Name = "ski-arrow-3b", Scale = PixelArt, X = ArrowTip, Y = 0f }, ArtShade = new Fx { Name = "ski-arrow-3bs", Scale = PixelArt, X = ArrowTip, Y = 0f, Order = Shade },
            Trail = new Fx { Name = "ski-trail-3b", Scale = PixelArt }, Speed = 22f, HitLength = 0.6f,
            ArtHit = new[]
            {
                new Fx { Name = "ski-burst-3", FromOwner = false, Scale = PixelArt },
                new Fx { Name = "ski-burst-3b", FromOwner = false, Scale = PixelArt, Behind = true },
                new Fx { Name = "ski-burst-3s", FromOwner = false, Scale = PixelArt, Order = Shade },
            },
            HitWait = 0.07f, HitShake = new Vector2(0.06f, 0.22f), Release = true, Kick = new Vector2(0.12f, 0.05f),
        },
        // 작은 화살비 (가까운 적): 하늘로 한 발 쏘면 0.42초 뒤부터 화살이 쏟아져 일부가 땅에 꽂힘
        // 0.92초 뒤 마지막 화살이 가운데 꽂히고, 0.07초 뒤 가운데부터 바깥으로 차례로 터짐. 데미지는 이때
        new()
        {
            Prefab = "Skimisher/SKM_T3_2_R", Instant = true, Skill = "4_Skimisher/SKM_T3_2_S", AnimationIndex = Bow, Family = true, BowTint = true, ReactAll = true,
            WindupFx = new Fx { Name = "ski-draw-4", Scale = PixelArt }, WindupMore = new[] { new Fx { Name = "ski-draw-4s", Scale = PixelArt, Order = Shade } },
            WindupPrefab = "Skimisher/SKM_T3_2_W", PoseAt = BowDrawn, PoseResume = BowLoose, PoseSlow = true, FaceWindup = true, KeepWindup = true, ActiveTime = 1.2f, DamageAt = 0.99f,
            Effects = new[]
            {
                new Fx { Name = "ski-loose-4", Scale = PixelArt, Follow = true },
                new Fx { Name = "ski-loose-4s", Scale = PixelArt, Follow = true, Order = Shade },
                // 꽂히는 화살은 첫 발이 떨어질 때까지만 적을 따라가고 그 땅에 남음
                new Fx { Name = "ski-rain-4", FromOwner = false, Scale = PixelArt, AtTarget = true, Follow = true, FollowFor = 0.27f, Delay = 0.15f },
                new Fx { Name = "ski-rain-4b", FromOwner = false, Scale = PixelArt, AtTarget = true, Follow = true, FollowFor = 0.27f, Delay = 0.15f, Behind = true },
                new Fx { Name = "ski-rain-4s", FromOwner = false, Scale = PixelArt, AtTarget = true, Follow = true, FollowFor = 0.27f, Delay = 0.15f, Order = Shade },
                new Fx { Name = "ski-rain-4t", FromOwner = false, Scale = PixelArt, AtTarget = true, Follow = true, FollowFor = 0.27f, Delay = 0.15f, Order = BehindOrder - 1 },
                // 마지막 화살과 폭발은 데미지를 받는 적에게
                new Fx { Name = "ski-strike-4", FromOwner = false, Scale = PixelArt, AtTarget = true, Follow = true, Delay = 0.15f, Order = SortingOrder + 1 },
                new Fx { Name = "ski-strike-4b", FromOwner = false, Scale = PixelArt, AtTarget = true, Follow = true, Delay = 0.15f, Behind = true },
                new Fx { Name = "ski-strike-4s", FromOwner = false, Scale = PixelArt, AtTarget = true, Follow = true, Delay = 0.15f, Order = Shade },
            },
            HitTime = 0.99f, Freeze = 0.1f, Push = 0.035f,
            Shakes = new[] { new Vector3(0.99f, 0.07f, 0.24f) },
        },
        // 궁극기 천공의 일격: 0.96초 동안 빛이 화살로 모이고 잠깐 고요해진 뒤 한 발이 일직선을 꿰뚫음 (배경이 어두워짐)
        // 0.28초 뒤 빛의 매가 솟아올라 맞은 적들을 두 번 덮침 (0.57초, 1.25초). 길이는 예전 회오리와 같고 데미지는 SO 공식을 20, 30, 50%로 나눔
        new()
        {
            Prefab = "Skimisher/SKM_U_H", Skill = "4_Skimisher/SKM_U_S", AnimationIndex = Bow, Windup = 0.96f, BowTint = true, Dim = 0.42f,
            WindupFx = new Fx { Name = "ski-u-draw", Scale = PixelArt }, WindupMore = new[] { new Fx { Name = "ski-u-draw-back", Scale = PixelArt, Behind = true } },
            WindupPrefab = "Skimisher/SKM_U_W", PoseAt = BowDrawn, PoseResume = BowLoose, PoseSlow = true, FaceWindup = true, KeepWindup = true,
            ActiveTime = 2.2f, FrontDistance = 0.3f,
            HeavenSheets = new[] { "loose", "loose-back", "pierce", "rake", "rake-back", "stoop", "stoop-back", "end" },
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
        EnsureFamilyColors();
        Import(SkirmisherSkills);
        foreach (var s in SkirmisherSkills.Where(s => s.LastShot)) LinkLastShot(s);
        foreach (var s in SkirmisherSkills.Where(s => s.Instant)) LinkInstant<BattleK.Scripts.AI.Skill.Base.Logic.ExecuteLogic.InstantTargetProcessor>(s);
        foreach (var s in SkirmisherSkills.Where(s => s.HeavenSheets.Length > 0))
        {
            foreach (var n in s.HeavenSheets.Append("hawk")) PixelFxImporter.ImportSheet("ski-u-" + n);
            LinkInstant<PixelFxHeaven>(s);
        }
        AssetDatabase.SaveAssets();
        foreach (var s in SkirmisherSkills) Set(s);
        AssetDatabase.SaveAssets();
        Debug.Log("pixelfx: 척후병 스킬 이펙트 적용");
    }

    // 쓰는 시트는 매번 다시 가져옴 (시트를 바꿔도 자르기와 프리팹이 따라오게)
    private static void Import(IEnumerable<SkillFx> list)
    {
        foreach (var n in list.SelectMany(s => s.Effects.Concat(s.Start).Concat(s.OnHit).Concat(s.ArtHit).Concat(s.WindupMore).Concat(s.VolleyEnd).Append(s.VolleyShot).Append(s.VolleyArrow).Append(s.VolleyTornado).Append(s.VolleyTouch).Append(s.Status).Append(s.WindupFx).Append(s.Art)
                         .Concat(s.ArtAgain).Append(s.ArtShade).Append(s.Trail).Append(s.Aura).Append(s.AuraBack)
                         .Concat(s.Families.SelectMany(f => f.Effects.Append(f.Windup).Append(f.Status))))
                     .Where(e => e != null).Select(e => e.Name).Distinct())
            PixelFxImporter.ImportSheet(n);
        AssetDatabase.SaveAssets();
    }

    // 시트로 선딜 프리팹 (풀에서 다시 쓰므로 스스로 삭제하지 않게 그림만 복사). 그림이 없으면 모션만 멈춰 둠
    // face: 루트가 시전자 방향으로 뒤집히므로(왼쪽 보는 그림 기준) 오른쪽 보는 그림은 미리 뒤집어 둠
    // keys: 가문별 그림이 있으면 그림마다 가문 키 (빈 칸은 기본 그림), 시전자 가문 것만 켬
    private static GameObject MakeWindup(IEnumerable<Fx> arts, string prefab, float hold, float pauseAt = 0.17f, float resumeBefore = 0.08f, bool slow = false, bool face = false, string[] keys = null, bool tint = false, float dim = 0f)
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
        if (tint) AddTint(root);
        if (dim > 0f) root.AddComponent<PixelFxDim>().strength = dim;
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
        sr.sortingOrder = e.Order > 0 ? e.Order : e.Behind ? BehindOrder : SortingOrder;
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

        // 궁수 색이 생기기 전에 만든 표면 기본값을 채움
        var defaults = ScriptableObject.CreateInstance<PixelFxFamilyColors>();
        foreach (var f in data.families.Where(f => f.bow == null || f.bow.Length != 8))
        {
            var d = defaults.families.FirstOrDefault(x => x.key == f.key);
            if (d == null || d.bow.Length != 8) continue;
            f.bow = d.bow;
            EditorUtility.SetDirty(data);
        }
        Object.DestroyImmediate(defaults);
    }

    // 마지막 발 프리팹: 앞의 발 프리팹을 복사해서 SO에 연결
    private static void LinkLastShot(SkillFx s)
    {
        var path = $"{PrefabDir}/{s.Prefab}.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) AssetDatabase.CopyAsset($"{PrefabDir}/{s.Shared}.prefab", path);
        var skill = AssetDatabase.LoadAssetAtPath<SkillSO>($"{SkillDir}/{s.Skill}.asset");
        if (skill == null) return;
        skill.LastSpawnPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        EditorUtility.SetDirty(skill);
    }

    // 투사체 대신 대상에게 바로 맞는 프리팹
    private static void LinkInstant<T>(SkillFx s) where T : BattleK.Scripts.AI.Skill.Base.Logic.LogicBase.LogicProcessor
    {
        var path = $"{PrefabDir}/{s.Prefab}.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            var root = new GameObject(Path.GetFileNameWithoutExtension(path));
            root.AddComponent<T>();
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }
        var skill = AssetDatabase.LoadAssetAtPath<SkillSO>($"{SkillDir}/{s.Skill}.asset");
        if (skill == null) return;
        skill.SkillPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        EditorUtility.SetDirty(skill);
    }

    // 시트 그림(ArtName)만 가문의 궁수 색으로
    private static void AddTint(GameObject root)
    {
        if (!root.TryGetComponent<PixelFxFamilyTint>(out var tint)) tint = root.AddComponent<PixelFxFamilyTint>();
        tint.targets = root.GetComponentsInChildren<SpriteRenderer>(true).Where(r => r.name == ArtName).ToArray();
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
                strike.hits = strike.hits.Concat(s.Families.SelectMany(f => f.Hits.Select(v => new PixelFxStrike.Hit { time = v.x, flash = 0.06f, freeze = v.y, push = v.z, onlyFor = new[] { f.Key } }))).ToArray();
                strike.flashMaterial = flash;
                strike.reactAll = s.ReactAll;
                strike.onHit = s.OnHit.Select(ToEntry).ToArray();
                foreach (var e in strike.effects.Concat(strike.onHit)) (e.family, e.familyBow) = (s.Family, s.BowTint);

                // 가문별 그림: 기본 그림은 그 가문이면 빼고, 가문 그림은 그 가문일 때만
                var keys = s.Families.Select(f => f.Key).ToArray();
                if (keys.Length > 0)
                {
                    foreach (var e in strike.effects) e.skipFor = keys;
                    strike.effects = strike.effects.Concat(s.Families.SelectMany(f => f.Effects.Select(ToEntry).Select(e =>
                    {
                        e.onlyFor = new[] { f.Key };
                        e.family = f.Tint;
                        return e;
                    }))).ToArray();
                }
            }

            if (s.Legion != null)
            {
                if (!root.TryGetComponent<PixelFxLegion>(out var legion)) legion = root.AddComponent<PixelFxLegion>();
                legion.kind = s.Legion.Value;
                legion.impact = s.DamageAt;
                legion.hold = s.LegionHold;
                legion.effects = s.LegionSheets.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>($"{FxDir}/Prefabs/lgn-{n}.prefab")).ToArray();
                legion.orbs = s.Legion == PixelFxLegion.Kind.Shield ? AssetDatabase.LoadAllAssetsAtPath($"{FxDir}/Sheets/lgn-orb.png").OfType<Sprite>().OrderBy(x => x.name).ToArray() : new Sprite[0];
                legion.phantom = LegionMaterial("PixelFxPhantom");
                legion.part = LegionMaterial("PixelFxPhantomPart");
                legion.ramp = LegionMaterial("PixelFxFamilyRamp");
                legion.flash = flash;
            }

            if (s.HeavenSheets.Length > 0 && root.TryGetComponent<PixelFxHeaven>(out var heaven))
            {
                heaven.effects = s.HeavenSheets.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>($"{FxDir}/Prefabs/ski-u-{n}.prefab")).ToArray();
                heaven.hawk = AssetDatabase.LoadAllAssetsAtPath($"{FxDir}/Sheets/ski-u-hawk.png").OfType<Sprite>().OrderBy(x => x.name).ToArray();
                heaven.flash = flash;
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
                    family = f.Key, effect = ToEntry(f.Status).effect, scale = f.Status.Scale, offset = new Vector2(f.Status.X, f.Status.Y), delay = f.StatusDelay, tint = f.Tint,
                }).ToArray();
            }

            // 가문마다 데미지를 그림이 닿는 순간으로 미룸
            var delays = s.Families.Where(f => f.DamageAt > 0f).Select(f => new PixelFxHitDelay.Delay { family = f.Key, time = f.DamageAt }).ToArray();
            if (delays.Length > 0 || s.DamageAt > 0f || s.HitWait > 0f)
            {
                if (!root.TryGetComponent<PixelFxHitDelay>(out var late)) late = root.AddComponent<PixelFxHitDelay>();
                late.delays = delays;
                late.time = s.HitWait > 0f ? s.HitWait : s.DamageAt;
                late.afterHit = s.HitWait > 0f;
            }
            else if (root.TryGetComponent<PixelFxHitDelay>(out var oldLate)) Object.DestroyImmediate(oldLate);

            if (s.Shakes.Length > 0 || s.Families.Any(f => f.Shakes.Length > 0))
            {
                if (!root.TryGetComponent<PixelFxShake>(out var shake)) shake = root.AddComponent<PixelFxShake>();
                var own = s.Families.Where(f => f.Shakes.Length > 0).Select(f => f.Key).ToArray();
                shake.shakes = s.Shakes.Select(v => new PixelFxShake.Shake { time = v.x, strength = v.y, duration = v.z, skipFor = own })
                    .Concat(s.Families.SelectMany(f => f.Shakes.Select(v => new PixelFxShake.Shake { time = v.x, strength = v.y, duration = v.z, onlyFor = new[] { f.Key } }))).ToArray();
            }

            if (s.Speed >= 0f && root.TryGetComponent<BattleK.Scripts.AI.Attack.ProjectileBase>(out var move))
            {
                var so = new SerializedObject(move);
                so.FindProperty("_speed").floatValue = s.Speed;
                if (s.Lifetime >= 0f) so.FindProperty("_lifetime").floatValue = s.Lifetime;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // 투사체 그림: 지난번에 붙인 것은 지우고 다시
            for (var oldArt = root.transform.Find(ArtName); oldArt; oldArt = root.transform.Find(ArtName)) Object.DestroyImmediate(oldArt.gameObject);
            if (s.Art != null)
            {
                // SO가 생성할 때 SkillPrefabScale을 곱하므로 그것까지 상쇄 (수리검 0.4)
                var so = AssetDatabase.LoadAssetAtPath<SkillSO>($"{SkillDir}/{s.Skill}.asset");
                var soScale = so && so.SkillPrefabScale > 0f ? so.SkillPrefabScale : 1f;
                AddArt(root.transform, s.Art, Mathf.Abs(root.transform.localScale.x) * soScale);
                if (s.ArtShade != null) AddArt(root.transform, s.ArtShade, Mathf.Abs(root.transform.localScale.x) * soScale);
                if (s.BowTint) AddTint(root);
            }
            if (s.NoRotate && root.TryGetComponent<BattleK.Scripts.AI.Attack.ProjectileBase>(out var fly))
            {
                var so = new SerializedObject(fly);
                so.FindProperty("_useRotation").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            if (s.HitLength > 0f && root.TryGetComponent<BoxCollider2D>(out var box))
                box.size = new Vector2(s.HitLength / Mathf.Abs(root.transform.localScale.x), box.size.y);
            if (s.StepTime > 0f && root.TryGetComponent<BattleK.Scripts.AI.Skill.Base.Logic.ExecuteLogic.BackStepProcessor>(out var step))
            {
                var so = new SerializedObject(step);
                so.FindProperty("BackStepDuration").floatValue = s.StepTime;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            if (s.Afterimage)
            {
                if (!root.TryGetComponent<PixelFxAfterimage>(out var ghost)) ghost = root.AddComponent<PixelFxAfterimage>();
                ghost.count = s.GhostCount;
                ghost.interval = s.GhostInterval;
                ghost.fade = s.GhostFade;
                ghost.tint = s.GhostTint;
                ghost.family = s.GhostFamily;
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
                rep.once = s.RepeatOnce;
                rep.froms = s.RepeatFroms;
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
                foreach (var e in onHit.effects.Where(_ => s.BowTint)) e.family = e.familyBow = true;
                onHit.react = s.ArtHit.SelectMany(ReadHits).FirstOrDefault() ?? new PixelFxStrike.Hit { flash = 0.06f, freeze = s.Kick.x > 0f ? s.Kick.x : 0.06f, push = s.Kick.y > 0f ? s.Kick.y : 0.02f };
                onHit.flashMaterial = flash;
                onHit.again = s.ArtAgain.Select(ToEntry).ToArray();
                foreach (var e in onHit.again.Where(_ => s.BowTint)) e.family = e.familyBow = true;
                (onHit.delay, onHit.shake, onHit.release) = (s.HitWait, s.HitShake, s.Release);
            }
            if (s.HitShake != Vector2.zero && s.Shakes.Length == 0 && root.TryGetComponent<PixelFxShake>(out var oldShake)) Object.DestroyImmediate(oldShake);
            if (s.Trail != null)
            {
                if (!root.TryGetComponent<PixelFxArrowTrail>(out var trail)) trail = root.AddComponent<PixelFxArrowTrail>();
                (trail.piece, trail.scale) = (ToEntry(s.Trail).effect, s.Trail.Scale);
                // 화살 길이는 재생 시간이 아니라 날아간 거리로 정함
                var arrows = new[] { s.Art, s.ArtShade }.Where(e => e != null).ToArray();
                var shown = root.GetComponentsInChildren<SpriteRenderer>(true).Where(r => r.name == ArtName).ToArray();
                trail.art = arrows.Zip(shown, (e, r) => new PixelFxArrowTrail.Art
                {
                    renderer = r, sprites = AssetDatabase.LoadAllAssetsAtPath($"{FxDir}/Sheets/{e.Name}.png").OfType<Sprite>().OrderBy(x => x.name).ToArray(),
                }).ToArray();
                foreach (var r in shown)
                    if (r.TryGetComponent<Animator>(out var still)) Object.DestroyImmediate(still);
            }
            if (s.Aura != null)
            {
                if (!root.TryGetComponent<PixelFxAura>(out var aura)) aura = root.AddComponent<PixelFxAura>();
                (aura.front, aura.back, aura.scale) = (ToEntry(s.Aura).effect, ToEntry(s.AuraBack).effect, s.Aura.Scale);
                (aura.start, aura.end) = (s.Aura.Delay, s.Aura.Lifetime);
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
            var w = MakeWindup(arts, s.WindupPrefab, skill.WindupTime, s.PoseAt, s.PoseResume, s.PoseSlow, s.FaceWindup, keys.ToArray(), s.BowTint, s.Dim);
            if (w)
            {
                skill.WindupPrefab = w;
                skill.WindupPrefabScale = 1f;
                SetWindupFade(skill);
                if (s.KeepWindup) skill.FadeWindupPrefab = false;
                if (s.FaceWindup) skill.FlipWindupPrefabByOwnerFacing = true;
            }
        }
        else if (s.ClearWindup) skill.WindupPrefab = null;
        if (s.DotVisual >= 0) SetDotVisual(skill, s.DotVisual);
        if (s.AnimationIndex >= 0) skill.AnimationIndex = s.AnimationIndex;
        if (s.ActiveTime >= 0f) skill.ActiveTime = s.ActiveTime;
        if (s.Recovery >= 0f) skill.RecoveryTime = s.Recovery;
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
            lifetime = e.Lifetime, fade = e.Fade, speed = e.Speed, sortingOrder = e.Order > 0 ? e.Order : e.Behind ? BehindOrder : SortingOrder, maxTilt = e.MaxTilt, skip = e.Skip, fly = e.Fly, arc = e.Arc, aim = e.Aim,
            atTarget = e.AtTarget, allies = e.Allies, follow = e.Follow, followFor = e.FollowFor, notSelf = e.NotSelf, flip = e.Flip, familyBig = e.BigRamp, span = e.Span, spanHeight = e.SpanHeight,
            once = e.Once, grow = e.Grow, growCenter = e.GrowCenter, shrink = e.Shrink,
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
