using System;
using System.Collections.Generic;
using System.IO;
using BattleK.Scripts.AI;
using BattleK.Scripts.HP;
using BattleK.Scripts.Combat.Damage;
using BattleK.Scripts.JSON;
using UnityEngine;

namespace BattleK.Scripts.Manager
{
    public class AI_Manager : MonoBehaviour
    {
        public static AI_Manager Instance { get; private set; }
        public static event Action<AI_Manager> OnReady;

        [Header("Roots")]
        [Tooltip("0: Player 부모 Transform, 1: Enemy 부모 Transform")]
        public List<Transform> unitPool = new();

        [Header("Lists")]
        public List<StaticAICore> playerUnits = new();
        public List<StaticAICore> enemyUnits = new();

        public bool IsAlreadyDone;
        [Tooltip("true면 전투 시작 연출 동안 유닛 AI 의사결정을 보류한다.")]
        public bool HoldAI;
        [Tooltip("true면 승패 판정과 씬 전환을 하지 않는다 (스킬 테스트 씬용). 피해와 사망은 정상 처리된다.")]
        public bool SuppressResultFlow;

        [Header("Layer Settings")]
        public string playerLayerName = "Player";
        public string enemyLayerName = "Enemy";
        public bool forceLayerBySide = true;

        [Header("매니저")]
        [SerializeField] private LeagueSceneManager _leagueSceneManager;
        [SerializeField] private UnitLoadManager _unitLoadManager;
        [SerializeField] private UserSaveManager _userSaveManager;
        [SerializeField] private League _league;
        [SerializeField] private HPManager _hpManager;

        public int PlayerLayer { get; private set; } = -1;
        public int EnemyLayer { get; private set; } = -1;
        public HPManager HPManager => _hpManager;
        public CombatContext Combat { get; private set; }

        private readonly Dictionary<int, (string Name, bool IsPlayer, long DamageDealt)> _damageResults = new();

        private void Awake()
        {
            if (Instance && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            ResolveLayers();

            Combat = new CombatContext(DefaultDamageStages.Create());
            Combat.Events.Damaged += OnDamaged;
            Combat.Events.Killed += OnKilled;
        }

        private void OnDestroy()
        {
            BattleThreatRegistry.Clear();
            if (Combat == null) return;
            Combat.Events.Damaged -= OnDamaged;
            Combat.Events.Killed -= OnKilled;
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            BattleThreatRegistry.DrawGizmos();
        }
#endif

        private static void OnDamaged(DamageResult result)
        {
            if (!result.Target) return;
            if (!result.Evaded && !result.Blocked) result.Target.NotifyDamaged();
            result.Target.Reaction.Handle(result);
        }

        private static void OnKilled(DamageResult result)
        {
            if (result.Target) result.Target.HandleKilled();
        }

        private void OnEnable()
        {
            OnReady?.Invoke(this);
        }

        public void RegisterUnit(StaticAICore unit, int sideIndex)
        {
            if (!unit) return;

            if (unitPool.Count > sideIndex && unitPool[sideIndex])
            {
                unit.transform.SetParent(unitPool[sideIndex]);
            }
            unit.AiManager = this;
            var go = unit.gameObject;

            if (forceLayerBySide)
            {
                var targetLayer = sideIndex == 0
                    ? PlayerLayer
                    : EnemyLayer;

                AssignLayer(go, targetLayer);
            }

            var enemyLayerMaskIndex = sideIndex == 0
                ? EnemyLayer
                : PlayerLayer;

            unit.TargetLayer = 1 << enemyLayerMaskIndex;

            unit.InjectSaveDependencies(
                unitLoadManager: _unitLoadManager,
                userSaveManager: _userSaveManager,
                enemySaveManager: EnemySaveManager.Instance,
                league: LeagueManager.Instance.league);

            if (sideIndex == 0)
            {
                if (!playerUnits.Contains(unit))
                    playerUnits.Add(unit);
            }
            else
            {
                if (!enemyUnits.Contains(unit))
                    enemyUnits.Add(unit);
            }

            _hpManager?.setUnits();
        }

        public void UnregisterUnit(StaticAICore unit)
        {
            playerUnits.Remove(unit);
            enemyUnits.Remove(unit);
        }

        public void LogDamageResults()
        {
            Debug.Log("========== 전투 피해량 ==========");
            foreach (var r in Combat.Recorder.Records.Values)
            {
                var team = r.Layer == PlayerLayer ? "아군" : "적군";
                Debug.Log($"[{team}] {r.Name} | " +
                          $"입힌 피해 {r.DamageDealt:N0} (일반 {r.NormalDealt:N0} / 스킬 {r.SkillDealt:N0} / 아이템 {r.ItemDealt:N0} / 기타 {r.OtherDealt:N0}) | " +
                          $"받은 피해 {r.DamageTaken:N0} | 처치 {r.Kills} | " +
                          $"회복 {r.HealDone:N0} (스킬 {r.SkillHeal:N0} / 아이템 {r.ItemHeal:N0} / 기타 {r.OtherHeal:N0})");
            }
            Debug.Log("=================================");
        }

        public void SaveBattleLog(string result)
        {
            var log = new BattleLogDto
            {
                timestamp = DateTime.Now.ToString("o"),
                result = result,
                durationSeconds = (float)Math.Round(Combat.Recorder.ElapsedSeconds, 2)
            };

            foreach (var r in Combat.Recorder.Records.Values)
            {
                log.units.Add(new UnitBattleLogDto
                {
                    name = r.Name,
                    unitClass = r.UnitClass,
                    team = r.Layer == PlayerLayer ? "Ally" : "Enemy",
                    kills = r.Kills,
                    damageDealt = new DamageBreakdownDto
                    {
                        total = r.DamageDealt, normalAttack = r.NormalDealt,
                        skill = r.SkillDealt, item = r.ItemDealt, other = r.OtherDealt
                    },
                    damageTaken = new DamageBreakdownDto
                    {
                        total = r.DamageTaken, normalAttack = r.NormalTaken,
                        skill = r.SkillTaken, item = r.ItemTaken, other = r.OtherTaken
                    },
                    heal = new HealBreakdownDto
                    {
                        total = r.HealDone, skill = r.SkillHeal,
                        item = r.ItemHeal, other = r.OtherHeal
                    }
                });
            }

            var path = Path.Combine(Application.persistentDataPath, "BattleLogs",
                $"battle_{DateTime.Now:yyyyMMdd_HHmmss}.json");

            if (JsonFileHandler.TrySaveJsonFile(path, log, out var message))
                Debug.Log($"전투 기록 저장: {path}");
            else
                Debug.LogError($"전투 기록 저장 실패: {message}");
        }

        private void ResolveLayers()
        {
            PlayerLayer = LayerMask.NameToLayer(playerLayerName);
            EnemyLayer = LayerMask.NameToLayer(enemyLayerName);

            if (PlayerLayer == -1)
            {
                Debug.LogError(
                    $"Layer '{playerLayerName}' 가 없습니다! " +
                    "Project Settings 확인 필요.");
            }

            if (EnemyLayer == -1)
            {
                Debug.LogError(
                    $"Layer '{enemyLayerName}' 가 없습니다! " +
                    "Project Settings 확인 필요.");
            }
        }

        private void AssignLayer(GameObject go, int layerIndex)
        {
            if (layerIndex < 0) return;

            SetLayerRecursively(go.transform, layerIndex);
        }

        private void SetLayerRecursively(Transform t, int layerIndex)
        {
            t.gameObject.layer = layerIndex;

            foreach (Transform child in t)
            {
                SetLayerRecursively(child, layerIndex);
            }
        }

        public void IsWinner()
        {
            if (IsAlreadyDone) return;
            if (SuppressResultFlow) return;

            if (playerUnits.Count > 0 && enemyUnits.Count > 0) return;
            var hasPlayers = playerUnits.Count > 0;
            var hasEnemies = enemyUnits.Count > 0;

            IsAlreadyDone = true;
            KillAll();
            LogDamageResults();
            SaveBattleLog(hasPlayers && !hasEnemies ? "Win" : !hasPlayers && hasEnemies ? "Lose" : "Draw");
            switch (hasPlayers)
            {
                case true when !hasEnemies:
                    Debug.Log("승리");
                    _leagueSceneManager.OnClickWin();
                    break;
                case false when hasEnemies:
                    Debug.Log("패배");
                    _leagueSceneManager.OnClickLose();
                    break;
                default:
                    Debug.Log("무승부");
                    _leagueSceneManager.OnClickDraw();
                    break;
            }
        }

        public void KillAll()
        {
            KillPlayers();
            KillEnemies();
        }

        public void KillPlayers()
        {
            for (var i = playerUnits.Count - 1; i >= 0; i--)
            {
                playerUnits[i].OnDead(
                    StaticAICore.DeathReason.System);
            }
        }

        public void KillEnemies()
        {
            for (var i = enemyUnits.Count - 1; i >= 0; i--)
            {
                enemyUnits[i].OnDead(
                    StaticAICore.DeathReason.System);
            }
        }
    }
}