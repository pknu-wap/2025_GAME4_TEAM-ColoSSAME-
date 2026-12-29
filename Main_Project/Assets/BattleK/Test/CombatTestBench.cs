using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BattleK.Scripts.AI;
using BattleK.Scripts.AI.Skill.Base;
using BattleK.Scripts.Combat.Damage;
using BattleK.Scripts.Data.ClassInfo;
using BattleK.Scripts.Manager;
using Pathfinding.RVO;
using UnityEngine;

namespace BattleK.Test
{
    // 평타와 스킬을 골라 바로 시험하는 전투 테스트 벤치 (전투 코드는 그대로 쓰고 AI만 끔)
    public sealed class CombatTestBench : MonoBehaviour
    {
        [Serializable]
        public sealed class Caster
        {
            public UnitClass UnitClass;
            public StaticAICore Actor;
            public SkillSO NormalAttack;
            public List<SkillSO> Skills = new();
        }

        [Header("씬 연결 (Tools/전투 테스트/씬 다시 만들기로 자동 연결)")]
        [SerializeField] private AI_Manager _manager;
        [SerializeField] private GameObject _actorsRoot;
        [SerializeField] private List<Caster> _casters = new();
        [SerializeField] private List<StaticAICore> _enemies = new();
        [SerializeField] private StaticAICore _ally;
        [SerializeField] private List<SkillSO> _exampleSkills = new();

        [Header("캐릭터 (비어 있으면 에디터에서 Family/*/UnitRoot_Prefabs를 자동으로 읽음)")]
        [SerializeField] private List<GameObject> _characters = new();

        [Header("기본값")]
        [SerializeField] private Vector2 _casterPosition = new(-2f, 0f);
        [SerializeField] private int _testHp = 99999;
        // 캐릭터 프리팹은 공격력, 스킬 포인트가 0으로 저장돼 있음 (실전에서는 데이터로 채움). 0이면 이 값으로
        [SerializeField] private int _testAttack = 20;
        [SerializeField] private int _testSkillPoint = 10;

        private static readonly string[] SpeedLabels = { "0.1x", "0.25x", "0.5x", "1x" };
        private static readonly float[] Speeds = { 0.1f, 0.25f, 0.5f, 1f };
        private static readonly string[] CountLabels = { "1", "2", "3", "4", "5" };
        // 범위 스킬 확인용으로 첫 번째 적 주변에 배치
        private static readonly Vector2[] EnemyOffsets = { new(0f, 0f), new(0.4f, 0.6f), new(0.4f, -0.6f), new(0.8f, 1.2f), new(0.8f, -1.2f) };
        private const int MaxLog = 40;

        private int _casterIndex;
        private int _skillIndex;
        private int _enemyCount = 1;
        private float _distance = 2f;
        private float _angle; // 적 방향 (0 오른쪽, 양수 위, 음수 아래)
        private bool _fitRange = true;
        private bool _showArena = true;
        private SpriteRenderer _arena;
        private bool _ignoreRange = true; // 끄면 실전처럼 사거리 밖에서는 공격하지 않음
        private string _rangeText = "";
        private bool _resetBeforeCast = true; // 접근, 후퇴, 순간이동, 넉백으로 바뀐 자리를 쓸 때마다 되돌림
        private bool _repeat;
        private float _interval = 1.5f;
        private bool _autoHeal = true;
        private int _speedIndex = 3;
        private bool _paused;
        private float _cameraSize = BattleCamera;
        private bool _ready;
        private string _status = "";
        private Coroutine _castRoutine;
        private Vector2 _skillScroll;
        private Vector2 _logScroll;

        private readonly List<string> _log = new();
        private float _logStart;
        private long _total;
        private int _hits;
        private float _firstHit = -1f;
        private readonly Dictionary<SkillSO, SkillSO> _backups = new();

        // 캐릭터 바꾸기: 한 번 만든 유닛은 다시 고를 때 재사용
        private string[] _families = Array.Empty<string>();
        private int _familyIndex;
        private int _characterIndex;
        private bool _swapping;
        private readonly Dictionary<GameObject, StaticAICore> _spawnedCasters = new();
        private readonly Dictionary<GameObject, List<StaticAICore>> _spawnedEnemies = new();
        private List<StaticAICore> _defaultEnemies = new();

        private Caster Current => _casters.Count > 0 ? _casters[_casterIndex] : null;
        private StaticAICore CurrentActor => Current?.Actor;

        public void Setup(AI_Manager manager, GameObject actorsRoot, List<Caster> casters,
            List<StaticAICore> enemies, StaticAICore ally, List<SkillSO> exampleSkills)
        {
            _manager = manager;
            _actorsRoot = actorsRoot;
            _casters = casters;
            _enemies = enemies;
            _ally = ally;
            _exampleSkills = exampleSkills;
        }

        private IEnumerator Start()
        {
            if (!_manager) _manager = AI_Manager.Instance;
            if (!_manager || _casters.Count == 0)
            {
                _status = "연결이 비어 있음. Tools/전투 테스트/씬 다시 만들기";
                yield break;
            }

            _manager.SuppressResultFlow = true;
            _manager.IsAlreadyDone = false; // 씬에 끝난 상태로 저장돼 있으면 데미지가 전부 무시됨
            if (_actorsRoot) _actorsRoot.SetActive(true);
            yield return null; // 유닛 Start에서 AiManager가 연결될 때까지

            foreach (var c in _casters) Prepare(c.Actor, 0, false);
            foreach (var e in _enemies) Prepare(e, 1, true);
            Prepare(_ally, 0, true);

            _manager.Combat.Events.Damaged += OnDamaged;
            Backup();
            ClearLog();
            _defaultEnemies = new List<StaticAICore>(_enemies);
            LoadCharacters();
            LoadArena();
            _ready = true;
            SelectCaster(0);
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            if (_manager && _manager.Combat != null) _manager.Combat.Events.Damaged -= OnDamaged;
            foreach (var b in _backups.Values) if (b) Destroy(b);
        }

        // ---------- 준비 ----------

        private void Prepare(StaticAICore unit, int side, bool dummy)
        {
            if (!unit) return;
            StopAi(unit);
            _manager.RegisterUnit(unit, side);
            unit.runtimeStat.MaxHP = _testHp;
            unit.runtimeStat.CurrentHP = _testHp;
            if (unit.runtimeStat.AttackDamage <= 0) unit.runtimeStat.AttackDamage = _testAttack;
            if (unit.runtimeStat.SkillPoint <= 0) unit.runtimeStat.SkillPoint = _testSkillPoint;
            if (dummy)
            {
                unit.runtimeStat.Defense = 0;
                unit.runtimeStat.EvasionRate = 0;
            }
            unit.SetInitialStats();
            unit.Initialize();
            StopAi(unit);
            if (unit.player) unit.player.ChangeState(PlayerState.IDLE);
        }

        // NormalAttackShowcase와 같은 방식으로 자동 AI를 끔
        private static void StopAi(StaticAICore unit)
        {
            unit.enabled = false;
            unit.MainMachine?.StopAndClear();
            if (unit.AiPath)
            {
                unit.AiPath.isStopped = true;
                unit.AiPath.canMove = false;
                unit.AiPath.enabled = false;
            }
            var rvo = unit.GetComponent<RVOController>();
            if (rvo) rvo.enabled = false;
            if (unit.Rigidbody)
            {
                unit.Rigidbody.bodyType = RigidbodyType2D.Kinematic;
                unit.Rigidbody.velocity = Vector2.zero;
                unit.Rigidbody.angularVelocity = 0f;
            }
            unit.Target = null;
        }

        private void SelectCaster(int index)
        {
            StopCast();
            _casterIndex = Mathf.Clamp(index, 0, _casters.Count - 1);
            _skillIndex = 0;
            for (var i = 0; i < _casters.Count; i++)
                if (_casters[i].Actor) _casters[i].Actor.gameObject.SetActive(i == _casterIndex);
            if (_fitRange) _distance = FitDistance();
            Layout();
        }

        private float Range => CurrentActor ? CurrentActor.runtimeStat.AttackRange : 0f;

        // 실전처럼 사거리 끝에서 공격 (StaticChaseState는 사거리 안에 들어오면 멈춤)
        private float FitDistance() => Mathf.Max(0.5f, Range * 0.95f);

        private void Layout()
        {
            var caster = CurrentActor;
            if (!caster) return;
            var origin = (Vector3)_casterPosition;

            Place(caster, origin);
            caster.LookAt(origin + Vector3.right);

            for (var i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (!e) continue;
                var on = i < _enemyCount;
                e.gameObject.SetActive(on);
                if (!on) continue;
                var o = EnemyOffsets[Mathf.Min(i, EnemyOffsets.Length - 1)];
                Place(e, origin + Quaternion.Euler(0f, 0f, _angle) * new Vector3(_distance + o.x, o.y));
                e.LookAt(origin);
            }

            if (_ally)
            {
                Place(_ally, origin + new Vector3(-0.8f, -0.7f));
                _ally.LookAt(origin + Vector3.right);
            }
            Physics2D.SyncTransforms(); // 옮긴 자리로 바로 사거리를 검사하게
            FitCamera();
        }

        private static void Place(StaticAICore unit, Vector3 position)
        {
            unit.transform.position = position;
            if (!unit.Rigidbody) return;
            unit.Rigidbody.position = position;
            unit.Rigidbody.velocity = Vector2.zero; // 넉백으로 밀리던 것 멈춤
        }

        private void FitCamera()
        {
            var cam = Camera.main;
            if (!cam) return;
            cam.orthographicSize = _cameraSize;
            var p = cam.transform.position;
            var mid = (Vector3)_casterPosition + Quaternion.Euler(0f, 0f, _angle) * new Vector3(_distance * 0.5f, 0f);
            // 가까이 볼 때는 유닛 중심, 멀어질수록 배경 밖이 안 보이게 배경 중심으로
            var center = mid.y + ArenaUp;
            var room = Mathf.Max(0f, BattleCamera - _cameraSize);
            cam.transform.position = new Vector3(mid.x, Mathf.Clamp(mid.y + 0.3f, center - room, center + room), p.z);
            if (_arena) _arena.transform.position = new Vector3(mid.x, center, 0f);
        }

        // ---------- 배경 ----------

        private const float BattleCamera = 5f; // 실제 전투 카메라 크기 (Main Camera 프리팹)
        private const string ArenaPath = "Assets/Ui/Gemini_Generated_Image_gy8vz8gy8vz8gy8v-2.png"; // BattleScene 배경
        private static readonly Vector2 ArenaSize = new(BattleCamera * 2f * 1440f / 1080f, BattleCamera * 2f); // 실제 전투에서 보이는 크기 (월드)
        private const float ArenaUp = 1.4f; // 유닛이 경기장 바닥에 서게 그림을 올림

        // 실제 전투 배경을 유닛과 이펙트 뒤에 깔기 (씬 파일은 그대로 두고 플레이할 때만)
        private void LoadArena()
        {
#if UNITY_EDITOR
            var sprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(ArenaPath);
            if (!sprite) { Debug.LogWarning($"[전투 테스트] 배경 없음: {ArenaPath}"); return; }
            _arena = new GameObject("경기장 배경").AddComponent<SpriteRenderer>();
            _arena.sprite = sprite;
            _arena.sortingOrder = -1000;
            var size = sprite.bounds.size;
            _arena.transform.localScale = new Vector3(ArenaSize.x / size.x, ArenaSize.y / size.y, 1f);
            // 배경이 4:3이라 16:9 화면 양옆이 비어서 거울처럼 뒤집어 이어 붙임
            foreach (var side in new[] { -1, 1 })
            {
                var edge = new GameObject("경기장 배경 옆").AddComponent<SpriteRenderer>();
                edge.sprite = sprite;
                edge.flipX = true;
                edge.color = new Color(0.45f, 0.45f, 0.5f); // 진짜 경기장과 구분되게 어둡게
                edge.sortingOrder = _arena.sortingOrder - 1;
                edge.transform.SetParent(_arena.transform, false);
                edge.transform.localPosition = new Vector3(side * size.x * 0.999f, 0f, 0f);
            }
            _arena.gameObject.SetActive(_showArena);
            if (Camera.main) Camera.main.backgroundColor = new Color(0.12f, 0.13f, 0.16f);
#endif
        }

        // ---------- 캐릭터 바꾸기 ----------

        private void LoadCharacters()
        {
#if UNITY_EDITOR
            if (_characters.Count == 0)
                _characters = UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/BattleK/Family" })
                    .Select(UnityEditor.AssetDatabase.GUIDToAssetPath)
                    .Where(p => p.Contains("/UnitRoot_Prefabs/"))
                    .OrderBy(p => p)
                    .Select(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>)
                    .Where(g => g && g.GetComponent<StaticAICore>())
                    .ToList();
#endif
            _characters.RemoveAll(c => !c);
            _families = _characters.Select(Family).Distinct().ToArray();
        }

        private static string Family(GameObject prefab) => prefab.name.Split('_')[0];

        private List<GameObject> FamilyCharacters() =>
            _families.Length == 0 ? new List<GameObject>()
                : _characters.Where(c => Family(c) == _families[_familyIndex]).ToList();

        private static string CharacterLabel(GameObject prefab)
        {
            var family = Family(prefab);
            var name = prefab.name.StartsWith(family + "_") ? prefab.name.Substring(family.Length + 1) : prefab.name;
            var core = prefab.GetComponent<StaticAICore>();
            if (!core || core.runtimeStat == null) return name;
            var job = ClassLabel(core.runtimeStat.UnitClass);
            return name.StartsWith("Recruit_") ? $"훈련병 {job}" : $"{name} ({job})";
        }

        private StaticAICore Spawn(GameObject prefab, string unitName)
        {
            var parent = _actorsRoot ? _actorsRoot.transform : null;
            var go = Instantiate(prefab, (Vector3)_casterPosition + Vector3.down * 10f, Quaternion.identity, parent);
            go.name = unitName;
            var unit = go.GetComponent<StaticAICore>();
            if (unit) return unit;
            Destroy(go);
            return null;
        }

        // 같은 직업 칸의 시전자를 바꿈 (없는 직업이면 칸을 새로 만듦)
        private IEnumerator SwapCaster(GameObject prefab)
        {
            _swapping = true;
            StopCast();
            if (!_spawnedCasters.TryGetValue(prefab, out var unit) || !unit)
            {
                unit = Spawn(prefab, prefab.name);
                if (!unit) { _status = $"{prefab.name}: StaticAICore 없음"; _swapping = false; yield break; }
                yield return null; // 유닛 Start에서 AiManager가 연결될 때까지
                Prepare(unit, 0, false);
                _spawnedCasters[prefab] = unit;
            }

            var unitClass = unit.runtimeStat.UnitClass;
            var index = _casters.FindIndex(c => c.UnitClass == unitClass);
            if (index < 0)
            {
                _casters.Add(new Caster { UnitClass = unitClass, Actor = unit, NormalAttack = unit.NormalAttack });
                index = _casters.Count - 1;
            }
            else
            {
                var slot = _casters[index];
                if (slot.Actor && slot.Actor != unit) slot.Actor.gameObject.SetActive(false);
                slot.Actor = unit;
                if (unit.NormalAttack) slot.NormalAttack = unit.NormalAttack;
            }
            BackupOne(_casters[index].NormalAttack);

            _swapping = false;
            _status = $"시전자: {prefab.name}";
            SelectCaster(index);
        }

        // 적 허수아비 전체를 이 캐릭터로 바꿈
        private IEnumerator SwapEnemies(GameObject prefab)
        {
            _swapping = true;
            StopCast();
            if (!_spawnedEnemies.TryGetValue(prefab, out var set))
            {
                set = new List<StaticAICore>();
                for (var i = 0; i < Mathf.Max(1, _defaultEnemies.Count); i++)
                {
                    var unit = Spawn(prefab, $"적 {i + 1} ({prefab.name})");
                    if (!unit) { _status = $"{prefab.name}: StaticAICore 없음"; _swapping = false; yield break; }
                    set.Add(unit);
                }
                yield return null;
                foreach (var unit in set) Prepare(unit, 1, true);
                _spawnedEnemies[prefab] = set;
            }
            UseEnemies(set);
            _swapping = false;
            _status = $"적: {prefab.name}";
        }

        private void UseEnemies(List<StaticAICore> set)
        {
            foreach (var old in _enemies)
                if (old && !set.Contains(old)) old.gameObject.SetActive(false);
            _enemies = new List<StaticAICore>(set);
            Layout();
        }

        private void DrawCharacters()
        {
            if (_characters.Count == 0) return;
            GUILayout.Label("캐릭터 바꾸기");
            var family = GUILayout.SelectionGrid(_familyIndex, _families.Select(FamilyLabel).ToArray(), 5);
            if (family != _familyIndex) { _familyIndex = family; _characterIndex = 0; }

            var list = FamilyCharacters();
            if (list.Count == 0) return;
            _characterIndex = Mathf.Clamp(_characterIndex, 0, list.Count - 1);
            _characterIndex = GUILayout.SelectionGrid(_characterIndex, list.Select(CharacterLabel).ToArray(), 2);

            GUI.enabled = !_swapping;
            GUILayout.BeginHorizontal();
            var picked = list[_characterIndex];
            if (GUILayout.Button("시전자로")) StartCoroutine(SwapCaster(picked));
            if (GUILayout.Button("적으로")) StartCoroutine(SwapEnemies(picked));
            if (GUILayout.Button("적 원래대로")) UseEnemies(_defaultEnemies);
            GUILayout.EndHorizontal();
            GUI.enabled = true;
        }

        // ---------- 스킬 ----------

        private List<SkillSO> SkillList()
        {
            var list = new List<SkillSO>();
            if (Current == null) return list;
            if (Current.NormalAttack) list.Add(Current.NormalAttack);
            list.AddRange(Current.Skills.Where(s => s));
            list.AddRange(_exampleSkills.Where(s => s));
            return list;
        }

        private SkillSO CurrentSkill
        {
            get
            {
                var list = SkillList();
                return list.Count == 0 ? null : list[Mathf.Clamp(_skillIndex, 0, list.Count - 1)];
            }
        }

        private string SkillLabel(SkillSO s)
        {
            if (!s) return "-";
            if (Current != null && s == Current.NormalAttack) return "평타";
            var label = string.IsNullOrEmpty(s.SkillName) ? s.name : $"{s.name} {s.SkillName}";
            return _exampleSkills.Contains(s) ? $"[예제] {label}" : label;
        }

        private void Cast(bool repeat)
        {
            if (!_ready) return;
            StopCast();
            _repeat = repeat;
            _castRoutine = StartCoroutine(CastRoutine());
        }

        private void StopCast()
        {
            _repeat = false;
            if (_castRoutine != null) StopCoroutine(_castRoutine);
            _castRoutine = null;
            var actor = CurrentActor;
            if (actor && actor.player && actor.gameObject.activeInHierarchy) actor.player.ChangeState(PlayerState.IDLE);
        }

        private IEnumerator CastRoutine()
        {
            do
            {
                var caster = CurrentActor;
                var skill = CurrentSkill;
                if (!caster || !skill) break;
                if (_resetBeforeCast) Layout();

                var target = ResolveTarget(caster, skill);
                if (!target && !_ignoreRange)
                {
                    if (!_repeat) { AddLog($"공격 안 함: {_status}"); break; }
                    yield return new WaitForSeconds(0.1f); // 반복 중이면 사거리에 들어올 때까지 기다림
                    continue;
                }
                if (target && target != caster.transform) caster.LookAt(target.position);
                var started = Time.time;

                // StaticSkillState와 같은 흐름: 공격 모션 재생 후 SO 루틴 실행
                if (caster.player) caster.player.ChangeState(PlayerState.ATTACK, skill.AnimationIndex);
                yield return skill.ExecuteSkillRoutine(caster, target);
                if (caster.player) caster.player.ChangeState(PlayerState.IDLE);

                if (!_repeat) break;
                var wait = _interval - (Time.time - started);
                yield return wait > 0f ? new WaitForSeconds(wait) : null;
            } while (_repeat);

            _castRoutine = null;
        }

        // 스킬 조건으로 대상을 찾음. 못 찾으면 사거리 무시일 때만 첫 번째 적(아군 스킬은 아군)에게 강제로 사용
        private Transform ResolveTarget(StaticAICore caster, SkillSO skill)
        {
            if (CheckRange(caster, skill, out var found, out var why))
            {
                _status = "";
                return found;
            }
            if (!_ignoreRange)
            {
                _status = $"{SkillLabel(skill)}: {why}";
                return null;
            }

            var fallback = skill.TargetType == SkillSO.TargetingType.Ally
                ? (_ally ? _ally.transform : caster.transform)
                : _enemies.FirstOrDefault(e => e && e.gameObject.activeInHierarchy)?.transform;
            _status = $"{SkillLabel(skill)}: {why}, {(fallback ? fallback.name : "-")}에게 강제 사용";
            return fallback;
        }

        // 실전과 같은 검사. 평타는 StaticAttackState처럼 유닛 사거리로, 스킬은 StaticSkillState처럼 SkillSO의 조건과 범위로
        private bool CheckRange(StaticAICore caster, SkillSO skill, out Transform target, out string text)
        {
            target = null;
            if (Current != null && skill == Current.NormalAttack)
            {
                var from = caster.transform.position;
                var nearest = _enemies.Where(e => e && e.gameObject.activeInHierarchy && !e.IsDead)
                    .OrderBy(e => (e.transform.position - from).sqrMagnitude).FirstOrDefault();
                if (!nearest) { text = "적 없음"; return false; }

                var distance = Vector2.Distance(nearest.transform.position, from);
                var inside = distance <= Range + 0.1f;
                text = $"사거리 {(inside ? "안" : "밖")} (거리 {distance:0.0#} / 사거리 {Range:0.0#})";
                if (inside) target = nearest.transform;
                return inside;
            }

            if (skill.TargetType == SkillSO.TargetingType.None)
            {
                target = caster.transform;
                text = "사거리 없이 쓰는 스킬";
                return true;
            }
            if (skill.ExecutionCondition == null || skill.ExecutionCondition.Count == 0 || skill.ExecutionCondition[0] == null)
            {
                text = "사용 조건이 비어 있는 스킬 (실전에서는 안 나감)";
                return false;
            }

            var ok = skill.CanExecute(caster, out target) && target;
            var area = $"범위 좌우 {skill.SkillArea.x * 0.5f:0.0#}, 위아래 {skill.SkillArea.y * 0.5f:0.0#}";
            text = ok ? $"사거리 안 ({area})" : $"사거리 밖이거나 맞는 대상 없음 ({area})";
            if (!ok) target = null;
            return ok;
        }

        // ---------- 기록 ----------

        private bool IsOurs(StaticAICore unit) =>
            unit && (unit == _ally || _enemies.Contains(unit) || _casters.Any(c => c.Actor == unit));

        private void OnDamaged(DamageResult r)
        {
            if (!IsOurs(r.Target)) return;

            var source = r.Request.Origin is UnityEngine.Object o && o ? o.name : r.Request.Profile?.Id;
            var text = r.Evaded ? "회피" : r.Blocked ? "막힘" : r.AppliedDamage.ToString();
            if (r.ShieldAbsorbed > 0) text += $" (보호막 {r.ShieldAbsorbed})";
            AddLog($"{Time.time - _logStart:0.00}초   {DamageLabel(source)}   <b>{text}</b>   {Name(r.Target)}");

            if (!r.Evaded && !r.Blocked)
            {
                _total += r.AppliedDamage;
                _hits++;
                if (_firstHit < 0f) _firstHit = Time.time;
            }

            // 허수아비 적은 체력 자동 회복 (아군은 회복 스킬 확인용으로 그대로)
            if (_autoHeal && _enemies.Contains(r.Target)) r.Target.Health.SetCurrent(r.Target.Health.Max);
        }

        private static string Name(StaticAICore unit) => unit ? unit.name : "-";

        private void AddLog(string line)
        {
            _log.Add(line);
            if (_log.Count > MaxLog) _log.RemoveAt(0);
            _logScroll.y = float.MaxValue;
        }

        private void ClearLog()
        {
            _log.Clear();
            _logStart = Time.time;
            _total = 0;
            _hits = 0;
            _firstHit = -1f;
        }

        // ---------- SO 값 되돌리기 ----------

        private void Backup()
        {
            foreach (var c in _casters)
            {
                BackupOne(c.NormalAttack);
                foreach (var s in c.Skills) BackupOne(s);
            }
            foreach (var s in _exampleSkills) BackupOne(s);
        }

        private void BackupOne(SkillSO skill)
        {
            if (!skill || _backups.ContainsKey(skill)) return;
            var copy = Instantiate(skill);
            copy.hideFlags = HideFlags.HideAndDontSave;
            _backups[skill] = copy;
        }

        private void Restore()
        {
#if UNITY_EDITOR
            foreach (var pair in _backups)
            {
                var original = pair.Key.name;
                UnityEditor.EditorUtility.CopySerialized(pair.Value, pair.Key);
                pair.Key.name = original;
            }
            _status = "SO 값을 플레이 시작 때로 되돌림";
#endif
        }

        // ---------- 시간 ----------

        private void ApplyTime() => Time.timeScale = _paused ? 0f : Speeds[_speedIndex];

        private IEnumerator StepFrame()
        {
            Time.timeScale = Speeds[_speedIndex];
            yield return null;
            if (_paused) Time.timeScale = 0f;
        }

        // ---------- 화면 ----------

        private const float PanelHeight = 720f; // 화면 높이를 이 값으로 보고 그림 (작을수록 글씨가 커짐)
        private bool _hidePanels;
        private bool _nextHide;
        private Vector2 _controlScroll;
        private GUISkin _skin;
        private GUIStyle _title, _small, _panel, _accent, _check;

        private void OnGUI()
        {
            BuildSkin();
            var oldSkin = GUI.skin;
            GUI.skin = _skin;
            var scale = Mathf.Max(0.8f, Screen.height / PanelHeight);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            var height = Screen.height / scale;
            var width = Screen.width / scale;

            HandleKeys();
            // 그리는 도중에 구성이 바뀌면 IMGUI 오류가 나서 배치 단계에서만 바꿈
            if (Event.current.type == EventType.Layout) _hidePanels = _nextHide;

            if (_hidePanels)
            {
                if (GUI.Button(new Rect(8, 8, 110, 30), "패널 열기 (H)")) _nextHide = false;
            }
            else
            {
                var left = Mathf.Min(385f, width * 0.34f);
                var right = Mathf.Min(270f, width * 0.24f);
                GUILayout.BeginArea(new Rect(8, 8, left, height - 16), _panel);
                _controlScroll = GUILayout.BeginScrollView(_controlScroll);
                DrawControls();
                GUILayout.EndScrollView();
                GUILayout.EndArea();

                GUILayout.BeginArea(new Rect(width - right - 8, 8, right, Mathf.Min(height - 16, 400)), _panel);
                DrawLog();
                GUILayout.EndArea();
            }
            GUI.skin = oldSkin;
        }

        private void HandleKeys()
        {
            var e = Event.current;
            if (e.type != EventType.KeyDown) return;
            switch (e.keyCode)
            {
                case KeyCode.Space: Cast(false); e.Use(); break;
                case KeyCode.R: if (_castRoutine != null && _repeat) StopCast(); else Cast(true); e.Use(); break;
                case KeyCode.P: _paused = !_paused; ApplyTime(); e.Use(); break;
                case KeyCode.Period: if (_paused) StartCoroutine(StepFrame()); e.Use(); break;
                case KeyCode.B: Layout(); e.Use(); break;
                case KeyCode.H: _nextHide = !_nextHide; e.Use(); break;
            }
        }

        private void DrawControls()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("전투 테스트", _title);
            if (GUILayout.Button("숨기기 (H)", GUILayout.Width(90))) _nextHide = true;
            GUILayout.EndHorizontal();
            GUILayout.Label("Space 사용 / R 반복 / P 정지 / . 한 프레임 / B 자리 되돌리기", _small);
            if (!_ready)
            {
                GUILayout.Label(string.IsNullOrEmpty(_status) ? "준비 중..." : _status);
                return;
            }

            GUILayout.Label("시전자");
            var names = _casters.Select(c => ClassLabel(c.UnitClass)).ToArray();
            var picked = GUILayout.SelectionGrid(_casterIndex, names, 3);
            if (picked != _casterIndex) SelectCaster(picked);
            if (CurrentActor) GUILayout.Label($"지금 시전자: <color=#ffc861>{CurrentActor.name}</color>");

            GUILayout.Space(4);
            DrawCharacters();

            GUILayout.Label("스킬");
            var skills = SkillList();
            _skillScroll = GUILayout.BeginScrollView(_skillScroll, GUILayout.Height(192));
            var labels = skills.Select(ListLabel).ToArray();
            var newSkill = GUILayout.SelectionGrid(Mathf.Clamp(_skillIndex, 0, Mathf.Max(0, labels.Length - 1)), labels, 1);
            if (newSkill != _skillIndex) { StopCast(); _skillIndex = newSkill; }
            GUILayout.EndScrollView();

            var skill = CurrentSkill;
            if (skill)
                GUILayout.Label($"선딜 {skill.WindupTime:0.##}  지속 {skill.ActiveTime:0.##}  후딜 {skill.RecoveryTime:0.##}  쿨 {skill.Cooldown:0.##}\n모션 {skill.AnimationIndex}  대상 {skill.TargetType}  생성 {skill.SpawnAt}  최대타수 {skill.MaxHitTargets}", _small);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("사용", _accent)) Cast(false);
            var repeating = _castRoutine != null && _repeat;
            if (GUILayout.Button(repeating ? "반복 정지" : "반복")) { if (repeating) StopCast(); else Cast(true); }
            if (GUILayout.Button("정지")) StopCast();
            if (GUILayout.Button("자리 되돌리기")) Layout();
            GUILayout.EndHorizontal();
            _ignoreRange = Check(_ignoreRange, "사거리 무시하고 공격 (끄면 밖에서는 안 때림)");
            // 배치 단계와 그리는 단계의 글이 같아야 해서 배치할 때만 검사
            if (Event.current.type == EventType.Layout)
            {
                _rangeText = "";
                if (CurrentActor && CurrentSkill)
                    _rangeText = CheckRange(CurrentActor, CurrentSkill, out _, out var range)
                        ? $"<color=#7be07b>{range}</color>"
                        : $"<color=#ffa04d>{range}{(_ignoreRange ? "" : ": 공격 안 함")}</color>";
            }
            GUILayout.Label(_rangeText);
            _resetBeforeCast = Check(_resetBeforeCast, "쓸 때마다 자리 되돌리기 (접근, 순간이동 스킬)");
            GUILayout.Label($"반복 간격 {_interval:0.0}초");
            _interval = GUILayout.HorizontalSlider(_interval, 0.3f, 5f);

            GUILayout.Space(6);
            GUILayout.Label("적 수");
            var count = GUILayout.Toolbar(_enemyCount - 1, CountLabels.Take(Mathf.Max(1, _enemies.Count)).ToArray()) + 1;
            var fit = Check(_fitRange, $"사거리에 맞춤 (사거리 {Range:0.##})");
            GUILayout.Label($"거리 {_distance:0.00}");
            var distance = GUILayout.HorizontalSlider(_distance, 0.5f, 8f);
            if (!Mathf.Approximately(distance, _distance)) fit = false; // 직접 움직이면 자동 맞춤 끔
            if (fit && !_fitRange) distance = FitDistance();
            GUILayout.BeginHorizontal();
            GUILayout.Label($"적 방향 {_angle:0}°", GUILayout.Width(105));
            var angle = Mathf.Round(GUILayout.HorizontalSlider(_angle, -90f, 90f) / 5f) * 5f;
            if (GUILayout.Button("-45", GUILayout.Width(40))) angle = -45f;
            if (GUILayout.Button("0", GUILayout.Width(30))) angle = 0f;
            if (GUILayout.Button("45", GUILayout.Width(40))) angle = 45f;
            GUILayout.EndHorizontal();
            if (count != _enemyCount || fit != _fitRange || !Mathf.Approximately(distance, _distance) || !Mathf.Approximately(angle, _angle))
            {
                _enemyCount = count;
                _fitRange = fit;
                _distance = distance;
                _angle = angle;
                Layout();
            }
            _showArena = Check(_showArena, "경기장 배경");
            if (_arena && _arena.gameObject.activeSelf != _showArena) _arena.gameObject.SetActive(_showArena);
            _autoHeal = Check(_autoHeal, "적 체력 자동 회복");

            GUILayout.Space(6);
            GUILayout.Label("시간");
            var speed = GUILayout.Toolbar(_speedIndex, SpeedLabels);
            if (speed != _speedIndex) { _speedIndex = speed; ApplyTime(); }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(_paused ? "재개" : "일시정지")) { _paused = !_paused; ApplyTime(); }
            GUI.enabled = _paused;
            if (GUILayout.Button("한 프레임")) StartCoroutine(StepFrame());
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            GUILayout.Label($"카메라 {_cameraSize:0.0} (실제 경기 {BattleCamera:0.0#})");
            var cam = GUILayout.HorizontalSlider(_cameraSize, 1f, BattleCamera);
            if (!Mathf.Approximately(cam, _cameraSize)) { _cameraSize = cam; FitCamera(); }

            GUILayout.Space(6);
            DrawUnit("적 1", _enemies.FirstOrDefault());
            DrawUnit("아군", _ally);
            if (_ally && GUILayout.Button("아군 체력 절반으로 (회복 스킬 확인)")) _ally.Health.SetCurrent(_ally.Health.Max / 2);

            GUILayout.Space(6);
            if (GUILayout.Button("SO 값 되돌리기 (플레이 시작 때로)")) Restore();
            if (!string.IsNullOrEmpty(_status)) GUILayout.Label(_status, _small);
        }

        private void DrawUnit(string label, StaticAICore unit)
        {
            if (!unit) return;
            var state = unit.OverrideMachine?.CurrentState?.GetType().Name ?? "-";
            state = state.Replace("Static", "").Replace("State", "");
            GUILayout.Label($"{label}  {unit.name}");
            GUILayout.Label($"HP {unit.Health.Current}/{unit.Health.Max}\n공격력 {unit.runtimeStat.AttackDamage}   스킬 포인트 {unit.runtimeStat.SkillPoint}   상태 {state}", _small);
        }

        private void DrawLog()
        {
            var elapsed = _firstHit < 0f ? 0f : Time.time - _firstHit;
            var dps = elapsed > 0.01f ? _total / elapsed : 0f;
            var avg = _hits > 0 ? (float)_total / _hits : 0f;
            GUILayout.BeginHorizontal();
            GUILayout.Label("피해 기록", _title);
            if (GUILayout.Button("지우기", GUILayout.Width(60))) ClearLog();
            GUILayout.EndHorizontal();
            GUILayout.Label($"합계 <color=#ffc861>{_total:N0}</color>   타수 {_hits}\n평균 {avg:0.#}   초당 {dps:0.#}");

            _logScroll = GUILayout.BeginScrollView(_logScroll);
            foreach (var line in _log) GUILayout.Label(line, _small);
            GUILayout.EndScrollView();
        }

        private bool Check(bool on, string text) => GUILayout.Toggle(on, (on ? "<color=#ffc861>■</color>  " : "□  ") + text, _check);

        // 버튼용 짧은 이름: 평타, 스킬 1~4, 궁극기 (규칙에 안 맞으면 원래 이름)
        private string ShortLabel(SkillSO s)
        {
            if (!s || _exampleSkills.Contains(s) || (Current != null && s == Current.NormalAttack)) return SkillLabel(s);
            var id = $"{s.name} {s.SkillName}";
            if (id.Contains("T2_1")) return "스킬 1";
            if (id.Contains("T2_2")) return "스킬 2";
            if (id.Contains("T3_1")) return "스킬 3";
            if (id.Contains("T3_2")) return "스킬 4";
            return id.Contains("_U_") || id.Contains("Ultimate") ? "궁극기" : SkillLabel(s);
        }

        // 목록용: 짧은 이름과 에셋 이름을 같이
        private string ListLabel(SkillSO s)
        {
            var label = ShortLabel(s);
            return s && label != SkillLabel(s) ? $"{label}   {s.name}" : label;
        }

        private static string ClassLabel(UnitClass c) => c.ToString() switch
        {
            "Gladiator" => "검투사",
            "Legionary" => "방패병",
            "Skirmisher" => "궁수",
            "Magician" => "마법사",
            "Priest" => "사제",
            "Assasin" => "암살자",
            var other => other,
        };

        private static string FamilyLabel(string key) => key switch
        {
            "Astra" => "아스트라",
            "Caelus" => "카이루스",
            "Flora" => "플로라",
            "Fulger" => "풀게르",
            "Ignis" => "이그니스",
            "Lumen" => "루멘",
            "Mare" => "마레",
            "Mors" => "모르스",
            "Nox" => "녹스",
            "Terra" => "테라",
            _ => key,
        };

        private static string DamageLabel(string source) =>
            source == null ? "-"
            : source.Contains("Dot") ? "<color=#b9a4ff>지속</color>"
            : source.Contains("Skill") ? "<color=#ffc861>직격</color>"
            : source;

        // 불투명한 어두운 패널, 큰 글씨, 고른 버튼은 노란색
        private void BuildSkin()
        {
            if (_skin && _skin.button.normal.background) return;
            _skin = Instantiate(GUI.skin);
            _skin.hideFlags = HideFlags.HideAndDontSave;
            _skin.font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Arial" }, 15);

            Texture2D panel = Flat(0x14, 0x17, 0x20), idle = Flat(0x30, 0x37, 0x48), hover = Flat(0x43, 0x4D, 0x66), press = Flat(0x22, 0x27, 0x34), gold = Flat(0xF0, 0xB2, 0x3C), gold2 = Flat(0xFF, 0xC8, 0x61);
            Color text = new(0.93f, 0.94f, 0.97f), dark = new(0.1f, 0.09f, 0.06f);

            foreach (var s in new[] { _skin.button, _skin.label, _skin.toggle })
            {
                s.fontSize = 15;
                s.richText = true;
                s.normal.textColor = s.hover.textColor = s.active.textColor = s.focused.textColor = text;
            }
            _skin.label.wordWrap = true;

            var b = _skin.button;
            b.border = new RectOffset(0, 0, 0, 0);
            b.margin = new RectOffset(2, 2, 2, 2);
            b.padding = new RectOffset(4, 4, 4, 4);
            b.alignment = TextAnchor.MiddleCenter;
            Paint(b.normal, idle, text); Paint(b.focused, idle, text); Paint(b.hover, hover, text); Paint(b.active, press, text);
            Paint(b.onNormal, gold, dark); Paint(b.onFocused, gold, dark); Paint(b.onHover, gold2, dark); Paint(b.onActive, gold, dark);

            _accent = new GUIStyle(b) { fontStyle = FontStyle.Bold };
            Paint(_accent.normal, gold, dark); Paint(_accent.focused, gold, dark); Paint(_accent.hover, gold2, dark); Paint(_accent.active, gold, dark);
            _title = new GUIStyle(_skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, wordWrap = false };
            _small = new GUIStyle(_skin.label) { fontSize = 13 };
            _small.normal.textColor = _small.hover.textColor = new Color(0.78f, 0.81f, 0.88f);
            _check = new GUIStyle(_skin.label) { wordWrap = false, padding = new RectOffset(2, 2, 4, 4) };
            _check.onNormal.textColor = _check.onHover.textColor = _check.onActive.textColor = text;
            _panel = new GUIStyle { padding = new RectOffset(10, 10, 8, 8) };
            _panel.normal.background = panel;
        }

        private static void Paint(GUIStyleState state, Texture2D background, Color text)
        {
            state.background = background;
            state.scaledBackgrounds = Array.Empty<Texture2D>();
            state.textColor = text;
        }

        private static Texture2D Flat(byte r, byte g, byte b)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, new Color32(r, g, b, 0xF5));
            t.Apply();
            return t;
        }
    }
}
