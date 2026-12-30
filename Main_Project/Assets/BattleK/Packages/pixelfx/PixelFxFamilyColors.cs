using System.Collections.Generic;
using BattleK.Scripts.Data;
using UnityEngine;

// 가문별 이펙트 색. 파란 기준색으로 뽑은 시트를 시전자 가문 색으로 바꿔 칠함 (Resources/PixelFxFamilyColors)
[CreateAssetMenu(menuName = "pixelfx/Family Colors", fileName = "PixelFxFamilyColors")]
public class PixelFxFamilyColors : ScriptableObject
{
    [System.Serializable]
    public class Family
    {
        public string key;       // FamilyID.FamilyKey
        public Color[] ramp;     // 어두운 쪽부터 8단계 (기준색 순서대로 바뀜)
        public Color[] big;      // 넓은 그림(검투사 궁극기)용 8단계. 비어 있으면 ramp
        public Color[] bow;      // 궁수 스킬용 8단계. 비어 있으면 ramp

        public Family Big(params string[] hex)
        {
            big = Ramp(hex);
            return this;
        }

        public Family Bow(params string[] hex)
        {
            bow = Ramp(hex);
            return this;
        }
    }

    public Shader shader;
    public Color[] from = Ramp("#0f1638", "#212f6b", "#2c58aa", "#3a8bd8", "#62c8f4", "#b8c9e8", "#e8f1ff", "#ffffff");
    public Family[] families =
    {
        F("Astra", "#0a0a2a", "#1a1a52", "#2e2e8a", "#4a4ac8", "#7a7af0", "#e8c870", "#fff2c0", "#ffffff").Big("#0a0a2a", "#1a1a52", "#2e2e8a", "#4a4ac8", "#7a7af0", "#c4beff", "#fff2c0", "#ffffff").Bow("#2a1c08", "#5c4214", "#86621e", "#c0922e", "#e8c870", "#ffe49a", "#fff2c0", "#ffffff"), // 별: 남색, 밝은 곳은 금빛 별빛 (궁극기: 금빛은 가장 밝은 곳만, 궁수: 남색 없이 흰빛과 금빛)
        F("Caelus", "#0f1638", "#212f6b", "#2c58aa", "#3a8bd8", "#62c8f4", "#b8c9e8", "#e8f1ff", "#ffffff"), // 하늘: 하늘색
        F("Flora", "#081a08", "#12340e", "#1f5e18", "#3a9228", "#6cc83a", "#b8ec7a", "#eaffd0", "#ffffff"), // 숲: 잎사귀 초록
        F("Fulger", "#120a24", "#2a1a50", "#4a3a8a", "#8a6ae8", "#f8f040", "#fffaa0", "#fffde0", "#ffffff").Big("#1a1408", "#3a2a10", "#a88a10", "#d8c020", "#f8f040", "#fffaa0", "#fffde0", "#ffffff"), // 천둥: 노란 번개, 가장자리 보라 (궁극기: 보라 없이 노랑)
        F("Ignis", "#200503", "#3a0a05", "#7a1a0a", "#c93a12", "#f26a2a", "#ffa64d", "#ffe0a0", "#ffffff"), // 불: 주황 빨강
        F("Lumen", "#14161c", "#2a2e38", "#5a6070", "#c8a860", "#f0dc90", "#fff8d8", "#fffbe8", "#ffffff"), // 빛과 철: 연한 백금, 어두운 곳은 강철 회색
        F("Mare", "#031a20", "#05303a", "#0a5a6b", "#128a9a", "#2ac0c4", "#7ae8e0", "#d0fff8", "#ffffff"), // 바다: 청록
        F("Mors", "#0a0306", "#26060f", "#4e0b1a", "#86102a", "#c01a34", "#da2c38", "#ffbcac", "#ffffff"), // 저주와 죽음: 핏빛 (어두운 곳은 검붉게)
        F("Nox", "#050308", "#0a0510", "#1e1030", "#3a2058", "#5a3a88", "#8a70b8", "#c8bde0", "#ffffff"), // 어둠과 달: 어두운 보라
        F("Terra", "#170e05", "#2a1a0a", "#5a3a14", "#8a5a22", "#b8863a", "#e0b870", "#f5e2c0", "#ffffff"), // 대지: 황토
    };

    private static PixelFxFamilyColors _data;
    private static readonly Dictionary<string, Material> Cache = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
    {
        _data = null;
        Cache.Clear();
    }

    // 시전자 가문 색으로 이펙트 그림을 칠함 (가문이 없거나 표에 없으면 그대로). big이면 넓은 그림용 색
    public static void Apply(GameObject fx, Component owner, bool big = false, bool bow = false)
    {
        if (!fx) return;
        Paint(fx, MaterialOf(owner, big, bow));
    }

    // 시전자 가문 색 재질 (없으면 null). 이펙트가 나올 때 시전자가 사라졌을 수 있으면 미리 받아 둠
    public static Material MaterialOf(Component owner, bool big = false, bool bow = false)
    {
        var key = KeyOf(owner);
        return key == null ? null : MaterialFor(key, big, bow);
    }

    // 시전자 가문의 밝은 색 (궁수 잔상). 표에 없으면 흰색
    public static Color LightOf(Component owner)
    {
        var family = Find(KeyOf(owner));
        var ramp = family == null ? null : family.bow != null && family.bow.Length == 8 ? family.bow : family.ramp;
        return ramp != null && ramp.Length == 8 ? ramp[5] : Color.white;
    }

    // 방패병용 밝은 색: 궁수 색이 있으면 그것, 없으면 넓은 그림용, 그것도 없으면 기본 (남색, 보라 없는 쪽)
    public static Material BrightOf(Component owner)
    {
        var f = Find(KeyOf(owner));
        return f == null ? null : MaterialFor(f.key, !Full(f.bow) && Full(f.big), Full(f.bow));
    }

    // 위와 같은 색 8단계 (감마 값, 셰이더 _Ramp). 가문이 없으면 파란 기준색
    public static Vector4[] BrightRamp(Component owner)
    {
        var f = Find(KeyOf(owner));
        var ramp = f == null ? null : Full(f.bow) ? f.bow : Full(f.big) ? f.big : f.ramp;
        return System.Array.ConvertAll(Full(ramp) ? ramp : _data && Full(_data.from) ? _data.from : Ramp("#0f1638", "#212f6b", "#2c58aa", "#3a8bd8", "#62c8f4", "#b8c9e8", "#e8f1ff", "#ffffff"), c => (Vector4)c);
    }

    private static bool Full(Color[] c) => c != null && c.Length == 8;

    private static Family Find(string key)
    {
        if (!_data) _data = Resources.Load<PixelFxFamilyColors>("PixelFxFamilyColors");
        return _data && key != null ? System.Array.Find(_data.families, f => string.Equals(f.key, key, System.StringComparison.OrdinalIgnoreCase)) : null;
    }

    public static void Paint(GameObject fx, Material mat)
    {
        if (!fx || !mat) return;
        foreach (var sr in fx.GetComponentsInChildren<SpriteRenderer>()) sr.sharedMaterial = mat;
    }

    // 시전자 가문 키 (없으면 null)
    public static string KeyOf(Component owner)
    {
        if (!owner) return null;
        var id = owner.GetComponentInParent<FamilyID>();
        if (!id) id = owner.GetComponentInChildren<FamilyID>();
        return id && !string.IsNullOrWhiteSpace(id.FamilyKey) ? id.FamilyKey.Trim() : null;
    }

    public const string Recruit = "Recruit"; // 훈련병 마법사 공용 이펙트의 키 (가문이 아님)

    // 이펙트를 고르는 키. 훈련병 마법사는 어느 가문이든 공용 이펙트, 나머지는 가문 키 (색은 언제나 KeyOf 가문)
    public static string FxKeyOf(Component owner)
    {
        if (!owner) return null;
        var id = owner.GetComponentInParent<CharacterID>();
        if (!id) id = owner.GetComponentInChildren<CharacterID>();
        return id && id.characterKey != null && id.characterKey.EndsWith("_Recruit_Sorcerer", System.StringComparison.OrdinalIgnoreCase) ? Recruit : KeyOf(owner);
    }

    // 가문 키 목록에 있는지 (대소문자 무시)
    public static bool Has(string[] keys, string key) =>
        key != null && keys != null && System.Array.Exists(keys, k => string.Equals(k, key, System.StringComparison.OrdinalIgnoreCase));

    private static Material MaterialFor(string key, bool big, bool bow)
    {
        var cacheKey = big ? key + "#big" : bow ? key + "#bow" : key;
        if (Cache.TryGetValue(cacheKey, out var cached)) return cached;

        Material mat = null;
        var family = Find(key);
        var own = family == null ? null : big ? family.big : bow ? family.bow : null;
        var ramp = own != null && own.Length == 8 ? own : family?.ramp;
        if (ramp != null && _data.shader && ramp.Length == 8 && _data.from.Length == 8)
        {
            mat = new Material(_data.shader) { name = $"PixelFxFamily_{cacheKey}" };
            mat.SetVectorArray("_From", System.Array.ConvertAll(_data.from, c => (Vector4)c));
            mat.SetVectorArray("_To", System.Array.ConvertAll(ramp, c => (Vector4)c));
        }
        Cache[cacheKey] = mat;
        return mat;
    }

    private static Family F(string key, params string[] hex) => new() { key = key, ramp = Ramp(hex), big = new Color[0], bow = new Color[0] };

    private static Color[] Ramp(params string[] hex) =>
        System.Array.ConvertAll(hex, h => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.magenta);
}
