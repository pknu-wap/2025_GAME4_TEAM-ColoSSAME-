using System.Collections.Generic;
using System.Linq;
using BattleK.Scripts.AI;
using BattleK.Scripts.Combat.Damage;
using UnityEngine;

// 방패병 스킬별 장면 (PixelFxLegionStage). 시점과 자리는 확정된 시안 그대로
public partial class PixelFxLegionStage
{
    private const int Swing = 0, Leap = 1, Crouch = 5; // 유닛 ATTACK 목록 순서

    private Figure[] _legion = { };
    private float _lastBlow = -9f;

    private void Prepare()
    {
        switch (_kind)
        {
            case PixelFxLegion.Kind.Strike: PrepareStrike(); break;
            case PixelFxLegion.Kind.Charge: PrepareCharge(); break;
            case PixelFxLegion.Kind.Taunt: PrepareTaunt(); break;
            case PixelFxLegion.Kind.Wall: PrepareWall(); break;
            default: PrepareShield(); break;
        }
    }

    private static void Shake(float strength) => PixelFxCameraShake.Play(strength, 0.22f);

    // ---------- 1. 군단 협공: 환영이 뛰어올라 내려치고, 시전자가 방패로 올려침 ----------

    private const float Slam = 0.74f;

    private void PrepareStrike()
    {
        _legion = new[] { NewFigure(3) };
        _end = _impact + 0.9f;
        Cue(0.08f, () => Play("call", At(-15f, -6f)));
        Cue(Slam - 0.1f, () => Play("slam", FoeAt(0f, 0f)));
        Cue(Slam, () => { Hit(0.06f, 0f); Play("spark", FoeAt(-6f, 10f)); Shake(0.037f); });
        Cue(_impact - 0.09f, () => { _aimed = true; Play("upper", FoeAt(0f, 0f)); });
        Cue(_impact, () => { Hit(0.12f, 0f); Play("star", FoeAt(-4f, 14f)); Shake(0.074f); });
        Cue(_impact + 0.034f, () => Freeze(0.12f));
        Cue(_impact + 0.56f, () => { if (_foe && !_foe.IsDead) Play("daze", _foe.transform.position + Vector3.up * PixelFxPhantom.Feet, Top, _foe.transform); });
    }

    private void Strike()
    {
        var t = _t;
        var d = t - Slam;
        Vector3 Path(float s)
        {
            var u = C((s - 0.46f) / (Slam - 0.46f));
            return At(Mathf.Lerp(-15f, _to.x - 3f, u), Mathf.Lerp(-6f, _to.y, u));
        }
        var leap = t > 0.46f;
        var frame = d > 0f ? Mathf.Min(10f, 8f + d * 20f) : 1f + 7f * C((t - 0.46f) / (Slam - 0.46f));
        var order = t < 0.6f ? Behind : Front;
        Spirit(_legion[0], leap ? Attack(Leap) : Idle, leap ? frame : 0f, Path(t), order, (t - 0.08f) / 0.34f, 1f - C((d - 0.12f) / 0.32f));
        Trails(_legion[0], t > 0.52f && t < Slam + 0.05f, j => Path(t - j * 0.03f), order, 0.36f, 0.09f);

        var e = t - _impact;
        if (e > 0f && e < 0.5f && _foe) Shift(VisualOf(_foe), Vector3.zero, 84f * (e / 0.5f) * (1f - e / 0.5f)); // 공중으로 뜸

        // 시전자는 대상 앞까지만 그림이 나갔다 돌아옴
        var reach = Mathf.Clamp(_to.x - 25f, 0f, 60f);
        var hop = 3f * Arc(e / 0.2f);
        if (t < 0.62f) Me(Idle, Loop(15));
        else if (e < -0.1f) Me(Attack(Crouch), Mathf.Min(7f, (t - 0.62f) * 30f), Mathf.Min(3f, reach) * C((t - 0.62f) / 0.2f));
        else if (e < 0.42f)
        {
            var u = C((e + 0.1f) / 0.1f);
            Me(Attack(Swing), Mathf.Min(5f, 2f + u * 3f), Mathf.Lerp(Mathf.Min(3f, reach), reach, u), _to.y * u, hop);
        }
        else if (e < 0.72f) { var u = 1f - C((e - 0.42f) / 0.3f); Me(Walk, Loop(10), reach * u, _to.y * u); }
    }

    // ---------- 2. 군단 돌진: 시전자와 환영 둘이 쐐기꼴로 들이받음 ----------

    private static readonly Vector2[] Lane = { new(0f, 0f), new(-17f, -21f), new(-17f, 19f) };
    private float Go => _impact - 0.16f;
    private float Stop => Mathf.Clamp(_to.x - 19f, 0f, 90f);
    private GameObject _prow;

    private void PrepareCharge()
    {
        _legion = new[] { NewFigure(3), NewFigure(3), NewFigure(3) }; // 0은 시전자의 잔상
        _end = _impact + 0.95f;
        for (var i = 1; i < 3; i++)
        {
            var p = Lane[i];
            Cue(0.12f * i, () => Play("call", At(p.x, p.y)));
        }
        var order = new[] { 1, 0, 2 };
        for (var i = 0; i < 3; i++)
        {
            var p = Lane[order[i]];
            Cue(0.56f + i * 0.07f, () => Play("glint", At(p.x + 9f, p.y - 7f)));
        }
        Cue(Go, () => { _prow = Play("rush", At(0f, 0f)); if (_prow) _mine.Add(_prow); });
        Cue(_impact, () =>
        {
            _aimed = true;
            if (_prow) Destroy(_prow);
            Play("ram", FoeAt(0f, 0f));
            Play("star", FoeAt(-7f, 20f));
            Hit(0.12f, 0.12f);
            Shake(0.074f);
        });
        Cue(_impact + 0.034f, () => Freeze(0.12f));
    }

    private Vector2 Run(float t)
    {
        if (t < Go) return new Vector2(-2f * (1f - Mathf.Cos(Mathf.PI * C((t - 0.35f) / 0.35f))), 0f);
        var u = C((t - Go) / (_impact - Go));
        return new Vector2(-4f + (Stop + 4f) * u * u, _to.y * u * u);
    }

    private void Charge()
    {
        var t = _t;
        var d = t - _impact;
        Vector3 Path(int i, float s)
        {
            var run = Run(s);
            var after = s > _impact ? 84f * Out((s - _impact) / 0.46f) : 0f; // 환영은 뚫고 지나가며 흩어짐
            return At(Lane[i].x + run.x + after, Lane[i].y + run.y);
        }
        (AnimationClip clip, float frame) Pose() =>
            t < 0.3f ? (Idle, Loop(15)) : t < Go ? (Attack(Crouch), Mathf.Min(7f, (t - 0.3f) * 30f)) : (Attack(Swing), Mathf.Min(5f, 3f + (t - Go) * 30f));

        var (clip, frame) = Pose();
        for (var i = 1; i < 3; i++)
        {
            var n = i;
            var order = i == 1 ? Behind : Front;
            var keep = 1f - C((d - 0.14f) / 0.34f);
            Spirit(_legion[i], clip, t < 0.3f ? 0f : d > 0f ? 5f : frame, Path(i, t), order, Out((t - 0.12f * i) / 0.36f), keep);
            Trails(_legion[i], t > Go && d < 0.2f && keep > 0f, j => Path(n, Mathf.Max(Go, t - j * 0.028f)), order, 0.34f * keep, 0.08f * keep);
        }

        var run = Run(t);
        if (_prow) _prow.transform.position = At(run.x, run.y);
        if (t > Go && d < 0.05f) _legion[0].Shot.Draw(_puppet.Parts, _puppet.FeetPosition, _partMat);
        Trails(_legion[0], t > Go && d < 0.05f, j => { var r = Run(Mathf.Max(Go, t - j * 0.028f)); return At(r.x, r.y); }, Behind, 0.4f, 0.09f);
        if (d < 0.45f) Me(clip, frame, run.x, run.y);
        else if (d < 0.75f) { var u = 1f - C((d - 0.45f) / 0.3f); Me(Walk, Loop(10), run.x * u, run.y * u); }
    }

    // ---------- 3. 군단의 함성: 환영 셋과 같이 방패를 두 번 두드리고, 적 머리 위에 군단의 방패 표시 ----------

    private static readonly Vector2[] Rank = { new(-19f, -21f), new(-37f, -1f), new(-19f, 19f) };
    private Figure _crest;

    private void PrepareTaunt()
    {
        _legion = new[] { NewFigure(), NewFigure(), NewFigure() };
        _end = _impact + 1.75f;
        var first = _impact - 0.48f;
        Cue(0f, () => { var fx = Play("taunt", At(0f, 0f), Top, _me.transform); if (fx) _mine.Add(fx); });
        Cue(first, () => Shake(0.037f));
        Cue(_impact, () => Shake(0.074f));
        Cue(_impact + 0.034f, () => Freeze(0.06f));
        Cue(_impact + 0.2f, () => Play("spark", FoeAt(-6f, 8f)));

        // 표시는 시전자가 실제로 든 방패
        var shield = _puppet.Parts.Where(r => r.sprite && r.enabled && UnderShield(r.transform)).ToArray();
        if (shield.Length == 0) return;
        _crest = NewFigure();
        _puppet.Pose(Idle, 0f, _dir);
        var b = shield[0].bounds;
        foreach (var r in shield) b.Encapsulate(r.bounds);
        _crest.Shot.Draw(shield, b.center + Vector3.down * CrestUp, _partMat);
    }

    private const float CrestUp = 0.5f; // 그림 안에서 방패 가운데의 높이

    private static bool UnderShield(Transform t)
    {
        for (; t; t = t.parent) if (t.name.Contains("Shield")) return true;
        return false;
    }

    private void Taunt()
    {
        var t = _t;
        float[] beats = { _impact - 0.48f, _impact };
        float frame = 1f, hop = 0f;
        for (var i = 0; i < 2; i++) // 무기를 들었다가 방패를 두드림
        {
            var b = beats[i];
            if (t < b - 0.05f) { frame = i == 0 && t < 0.5f ? 0f : 1f; break; }
            if (t >= b + (i == 0 ? 0.16f : 0.5f)) continue;
            frame = 3f;
            hop = t > b ? 2.5f * Mathf.Exp(-(t - b) * 14f) : 0f;
            break;
        }
        var act = t > 0.4f && t < _impact + 0.5f;
        var clip = act ? Attack(Swing) : Idle;
        for (var i = 0; i < 3; i++)
            Spirit(_legion[i], clip, act ? frame : 0f, At(Rank[i].x + hop, Rank[i].y), i == 2 ? Front : Behind,
                (t - 0.08f - 0.09f * i) / 0.34f, 1f - C((t - _impact - 0.42f - 0.05f * i) / 0.36f));
        if (t < _impact + 0.5f) Me(clip, act ? frame : Loop(15), hop);

        var j = Mathf.Max(2f * Arc((t - beats[0] - 0.18f) / 0.2f), 6f * Arc((t - beats[1] - 0.18f) / 0.2f)); // 상대가 움찔
        if (_foe && j > 0f) Shift(VisualOf(_foe), Vector3.zero, j);

        if (_crest == null) return;
        var m = t - _impact - 0.24f;
        if (m <= 0f || m >= 1.45f || !_foe || _foe.IsDead) { _crest.Body.Hide(); return; }
        var z = 1f + 0.7f * Mathf.Exp(-m * 14f);
        _crest.Body.Scale = z;
        var head = _foe.transform.position + new Vector3(0f, PixelFxPhantom.Feet + (39f + j - 1.2f * Mathf.Sin(m * 5f)) * Px - CrestUp * z, 0f);
        _crest.Body.Show(_crest.Shot.Texture, head, Top + 1, C(m * 9f) * C((1.45f - m) * 4f));
    }

    // ---------- 4. 군단 방패벽: 환영 셋이 앞에 서서 방어력이 오른 동안 시전자를 따라다님 ----------

    private static readonly Vector2[] Line = { new(21f, -19f), new(35f, 0f), new(21f, 19f) };
    private float _side, _speed, _wallEnd;
    private Vector3 _last;

    private void PrepareWall()
    {
        _legion = new[] { NewFigure(), NewFigure(), NewFigure() };
        _wallEnd = _impact + _hold - 0.1f;
        _end = _wallEnd + 0.6f;
        _side = _dir;
        _last = _me.transform.position;
        Cue(0f, () => { var fx = Play("wall", At(0f, 0f), Top, _me.transform); if (fx) _mine.Add(fx); });
        Cue(_impact, () => Shake(0.037f));
        for (var i = 0; i < 3; i++)
        {
            var p = Line[i];
            Cue(_wallEnd - 0.05f + i * 0.05f, () => Play("leave", At(p.x, p.y)));
        }
    }

    private void Wall()
    {
        var t = _t;
        if (_me.IsDead) _wallEnd = Mathf.Min(_wallEnd, t);
        _dir = _me.transform.localScale.x < 0f ? 1f : -1f;
        _side = Mathf.MoveTowards(_side, _dir, Time.deltaTime * 8f); // 돌아서면 반대쪽으로 옮겨 감
        if (Time.deltaTime > 0f) _speed = Mathf.Lerp(_speed, (_me.transform.position - _last).magnitude / Time.deltaTime, 0.2f);
        _last = _me.transform.position;

        var hot = Mathf.Exp(-(t - _lastBlow) * 5f);
        var jolt = 2.5f * Mathf.Exp(-(t - _lastBlow) * 12f);
        var alpha = Mathf.Lerp(1f, 0.55f, C((t - _impact - 0.3f) / 0.3f) * (1f - hot)); // 서 있는 동안은 옅게, 막으면 밝게
        var act = t > 0.4f;
        var walking = t > _impact + 0.5f && _speed > 0.25f;
        for (var i = 0; i < 3; i++)
        {
            var u = Out((t - 0.42f - 0.05f * i) / 0.2f);
            var x = Line[i].x - 10f + 10f * u - jolt;
            var pos = MyFeet + new Vector3(x * _side * Px, -Line[i].y * Px, 0f);
            var clip = walking ? Walk : act ? Attack(Swing) : Idle;
            Spirit(_legion[i], clip, walking ? Loop(10) : act ? t < _impact - 0.06f ? 1f : 3f : 0f, pos, i == 0 ? Behind : Front,
                (t - 0.1f - 0.07f * i) / 0.32f, 1f - C((t - _wallEnd - 0.05f * i) / 0.36f), alpha);
        }
        if (t < 0.4f) Me(Idle, Loop(15));
        else if (t < _impact + 0.4f) Me(Attack(Swing), t < _impact - 0.06f ? 1f : 3f);
    }

    // ---------- 궁극기. 수호의 방패: 거대한 방패를 들고 뛰어올라 내리꽂으면 아군마다 작은 방패가 돌며 지킴 ----------

    private const float Quick = 1.3f, Rise = 0.98f / Quick; // 방패가 차오르는 앞부분만 조금 빠르게
    private const float PlantX = 39f, PlantY = 2f;
    // 시점(시안 기준), 방패 끝 x, 끝 높이, 뒤로 젖힌 각도
    private static readonly Vector4[] Hold = { new(0.12f, 31f, 9f, -2f), new(0.98f, 32f, 13f, 0f), new(1.08f, 31f, 5f, 5f), new(1.30f, 33f, 46f, 15f), new(1.45f, 32f, 51f, 20f), new(1.54f, PlantX, 0f, 0f) };
    private static readonly Vector4[] Lift = { new(0.98f, 0f), new(1.08f, -1f), new(1.30f, 30f), new(1.45f, 34f), new(1.54f, 0f) };

    private class Ward
    {
        public StaticAICore Unit;
        public Transform Visual;
        public SpriteRenderer[] Parts;
        public Figure Rim;
        public SpriteRenderer[] Orbs;
        public float From, Hit = -9f, Phase;
    }

    private readonly List<Ward> _wards = new();
    private readonly List<Transform> _foes = new();
    private GameObject _great;
    private SpriteRenderer _greatArt, _dim, _glare;
    private SpriteRenderer[] _echo;
    private static Sprite _soft;

    private float Land => _impact;
    private float Last => _impact + _hold;
    private float Script(float t) => t < Rise ? t * Quick : t - Rise + 0.98f; // 게임 시간 -> 시안 시간

    private static Vector4 Along(Vector4[] keys, float s)
    {
        if (s <= keys[0].x) return keys[0];
        for (var i = 1; i < keys.Length; i++)
        {
            var (a, b) = (keys[i - 1], keys[i]);
            if (s > b.x) continue;
            var u = (s - a.x) / (b.x - a.x);
            u = i == keys.Length - 1 ? u * u : Mathf.Approximately(b.x, 1.30f) ? 1f - Mathf.Pow(1f - u, 2.4f) : u * u * (3f - 2f * u);
            return Vector4.Lerp(a, b, u);
        }
        return keys[^1];
    }

    private void PrepareShield()
    {
        _end = Last + 0.8f;
        _dim = Soft("pixelfx-dim", new Vector3(10f, 7.5f, 1f), 2);
        _glare = Soft("pixelfx-glare", new Vector3(8.5f, 6.5f, 1f), Top + 10);
        _echo = Enumerable.Range(0, 3).Select(_ =>
        {
            var sr = new GameObject("pixelfx-echo").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(transform, false);
            (sr.sharedMaterial, sr.sortingOrder, sr.enabled) = (_rampMat, Front, false);
            return sr;
        }).ToArray();
        Cue(0.12f / Quick, () =>
        {
            Play("grow", At(0f, 0f));
            _great = Play("great", At(31f, -7f), Front, null, 0f, true, _rampMat, 0.56f, 99f);
            if (!_great) return;
            _great.GetComponent<PixelFxAutoDestroy>().enabled = false; // 부서질 때 직접 치움
            _greatArt = _great.GetComponent<SpriteRenderer>();
            _mine.Add(_great);
        });
        Cue(Land - 0.21f, () => { var p = Along(Hold, 1.40f); var a = p.w * Mathf.Deg2Rad; Play("gleam", At(p.y - Mathf.Sin(a) * 60f, PlantY - p.z - Mathf.Cos(a) * 60f)); });
        Cue(Land, OnLand);
        Cue(Land + 0.08f, () => Freeze(0.12f));
        Cue(Last, () =>
        {
            if (!_great) return;
            var pos = _great.transform.position;
            Destroy(_great);
            Play("greatbreak", pos, Front, null, 0f, true, _rampMat, 0.56f);
        });
    }

    private Vector3 _plant;

    private void OnLand()
    {
        _aimed = true;
        _plant = At(PlantX, PlantY);
        if (_great) _great.transform.SetPositionAndRotation(_plant + Vector3.down * (8f * Px), Quaternion.identity); // 끝은 땅에 박힘
        Play("floor-stone", _plant, Ground - 1, null, 0f, true);
        Play("floor", _plant, Ground - 1);
        Play("pillar", _plant, Ground);
        Play("slabb-stone", _plant, Ground, null, 0f, true);
        Play("slabb", _plant, Ground);
        Play("slabf", _plant, Front + 1);
        Play("slabf-stone", _plant, Front + 1, null, 0f, true);
        Play("burst", _plant);
        PixelFxCameraShake.Play(0.13f, 0.4f);

        foreach (var u in FindObjectsOfType<StaticAICore>())
        {
            if (u.IsDead || u == _me) continue;
            if (u.gameObject.layer != _me.gameObject.layer)
            {
                if ((u.transform.position - _me.transform.position).sqrMagnitude < 9f) _foes.Add(VisualOf(u));
                continue;
            }
            var v = (u.transform.position + Vector3.up * PixelFxPhantom.Feet - _plant) / Px;
            var w = new Ward { Unit = u, Visual = VisualOf(u), From = Land + 0.04f + new Vector2(v.x, v.y * 2.2f).magnitude / 370f, Phase = _wards.Count * 0.9f + 0.6f, Rim = NewFigure(0, true) };
            if (!w.Visual) continue;
            w.Parts = w.Visual.GetComponentsInChildren<SpriteRenderer>(true).Where(r => !PixelFxPhantom.Puppet.IsShadow(r.transform)).OrderBy(r => r.sortingOrder).ToArray();
            w.Orbs = Enumerable.Range(0, 2).Select(_ =>
            {
                var sr = new GameObject("pixelfx-orb").AddComponent<SpriteRenderer>();
                sr.transform.SetParent(transform, false);
                sr.transform.localScale = new Vector3(0.56f * _dir, 0.56f, 1f);
                (sr.sharedMaterial, sr.enabled) = (_rampMat, false);
                return sr;
            }).ToArray();
            _wards.Add(w);
            Cue(w.From, () =>
            {
                if (!w.Unit || w.Unit.IsDead) return;
                var feet = w.Unit.transform.position + Vector3.up * PixelFxPhantom.Feet;
                Play("bless", feet, Top, w.Unit.transform);
                Play("keep", feet, Top, w.Unit.transform);
                PixelFxHitReact.Play(w.Unit.transform, Vector2.zero, 0f, 0.1f, 0f, 0f, _flashMat);
            });
        }
    }

    private void Shield()
    {
        var (t, s, d) = (_t, Script(_t), _t - Land);

        // 주변이 살짝 어두워지고, 꽂히는 순간 번쩍
        _dim.transform.position = At(24f, -20f);
        _dim.color = new Color(0.05f, 0.02f, 0.07f, C((s - 0.1f) / 0.6f) * (1f - C((t - Last) / 0.45f)) * (0.55f + (d < 0f ? 0.15f * C((s - 0.9f) / 0.4f) : 0f)));
        _glare.transform.position = At(PlantX, -30f);
        var lit = _ramp[6];
        _glare.color = new Color(lit.x, lit.y, lit.z, d >= 0f && d < 0.3f ? 0.6f * Mathf.Pow(1f - d / 0.3f, 1.5f) : 0f);

        if (d < 0f)
        {
            var k = Along(Hold, s);
            if (_great) _great.transform.SetPositionAndRotation(At(k.y, PlantY - k.z), Quaternion.Euler(0f, 0f, k.w * _dir));
        }
        for (var i = 0; i < 3; i++) // 내리꽂는 잔상
        {
            _echo[i].enabled = _greatArt && d < 0f && s > 1.45f;
            if (!_echo[i].enabled) continue;
            var k = Along(Hold, s - 0.02f * (i + 1));
            _echo[i].sprite = _greatArt.sprite;
            _echo[i].transform.SetPositionAndRotation(At(k.y, PlantY - k.z), Quaternion.Euler(0f, 0f, k.w * _dir));
            _echo[i].transform.localScale = new Vector3(0.56f * _dir, 0.56f, 1f);
            _echo[i].color = new Color(1f, 1f, 1f, 0.35f - 0.11f * i);
        }

        var lift = Along(Lift, s).y;
        if (s < 0.08f) Me(Idle, Loop(15));
        else if (s < 0.98f) Me(Attack(Swing), Mathf.Min(5f, 2f + (s - 0.08f) * 16f));
        else if (d < -0.09f) Me(Attack(Leap), Mathf.Min(5f, 1f + (s - 0.98f) * 18f), 0f, 0f, lift);
        else if (d < 0f) Me(Attack(Leap), Mathf.Min(10f, 5f + (d + 0.09f) * 30f), 0f, 0f, lift);
        else if (d < 0.5f) Me(Attack(Leap), Mathf.Min(10f, 8f + d * 8f));
        else if (t < Last + 0.15f) Me(Attack(Swing), 3f); // 방패를 받치고 섬

        if (d > 0f && d < 0.3f) foreach (var f in _foes) Shift(f, Vector3.zero, 6f * Arc(d / 0.3f)); // 둘레의 적이 들썩
        foreach (var w in _wards) Guard(w);
    }

    // 아군 하나: 둘레의 빛 테두리, 몸을 도는 작은 방패 둘 (1.7초에 한 바퀴)
    private void Guard(Ward w)
    {
        var d = _t - w.From;
        var e = C((_t - Last) / 0.35f);
        if (d < 0f || e >= 1f || !w.Unit || w.Unit.IsDead || !w.Unit.gameObject.activeInHierarchy)
        {
            w.Rim.Body.Hide();
            foreach (var o in w.Orbs) o.enabled = false;
            return;
        }
        var feet = w.Unit.transform.position + Vector3.up * PixelFxPhantom.Feet;
        var hit = Mathf.Exp(-(_t - w.Hit) * 9f);
        w.Rim.Shot.Draw(w.Parts, feet, _partMat);
        w.Rim.Body.Show(w.Rim.Shot.Texture, feet, Behind, C((1f - e) * (0.4f + 0.9f * Mathf.Exp(-d * 5f) + 0.7f * hit)));

        var open = Out(d / 0.3f);
        var r = (19f + 3f * Mathf.Exp(-d * 6f) * Mathf.Sin(d * 18f)) * open + 10f * e;
        for (var i = 0; i < 2; i++)
        {
            var a = d * 2f * Mathf.PI / 1.7f + i * Mathf.PI + w.Phase;
            var z = Mathf.Sin(a);
            var wide = Mathf.Clamp(Mathf.RoundToInt(8f * Mathf.Pow(Mathf.Abs(z), 0.7f)), 1, 8) - 1;
            var bright = d < 0.12f || hit > 0.5f ? 16 : 0;
            var o = w.Orbs[i];
            var sprite = bright + (z > 0f ? 0 : 8) + wide;
            o.enabled = sprite < _orbs.Length;
            if (!o.enabled) continue;
            o.sprite = _orbs[sprite];
            o.sortingOrder = z > 0f ? Front : Behind;
            o.color = new Color(1f, 1f, 1f, (1f - e) * C(d * 10f));
            o.transform.position = feet + new Vector3(r * Mathf.Cos(a), 12f - 5.5f * z * open + 1.2f * Mathf.Sin(_t * 3f + w.Phase) + 14f * e, 0f) * Px;
        }
    }

    // 막은 자리에 빛이 튐 (방패벽: 시전자가 맞을 때, 궁극기: 무적인 아군이 맞을 때)
    private void OnDamaged(DamageResult r)
    {
        if (!r.Target || r.Evaded) return;
        if (_kind == PixelFxLegion.Kind.Wall && r.Target == _me && _t > _impact + 0.2f && _t < _wallEnd && _t - _lastBlow > 0.3f)
        {
            _lastBlow = _t;
            Play("blow", At(0f, 0f), Top, _me.transform);
        }
        if (_kind != PixelFxLegion.Kind.Shield || !r.Blocked || _t >= Last) return;
        var w = _wards.Find(x => x.Unit == r.Target);
        if (w == null || _t < w.From || _t - w.Hit < 0.25f) return;
        w.Hit = _t;
        var side = r.Attacker && r.Attacker.transform.position.x < w.Unit.transform.position.x ? -1f : 1f;
        Play("ward", w.Unit.transform.position + new Vector3(16f * side * Px, PixelFxPhantom.Feet + 9f * Px, 0f), Top, w.Unit.transform, side);
    }

    // 가운데가 짙고 가장자리로 스러지는 큰 원
    private SpriteRenderer Soft(string name, Vector3 size, int order)
    {
        if (!_soft)
        {
            const int n = 96;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                {
                    var r = new Vector2(x + 0.5f - n / 2f, y + 0.5f - n / 2f).magnitude / (n / 2f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, C(1.15f - r * 1.15f))));
                }
            tex.Apply();
            _soft = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            _soft.hideFlags = HideFlags.HideAndDontSave;
        }
        var sr = new GameObject(name).AddComponent<SpriteRenderer>();
        sr.transform.SetParent(transform, false);
        sr.transform.localScale = size;
        (sr.sprite, sr.sortingOrder, sr.color) = (_soft, order, Color.clear);
        return sr;
    }
}
