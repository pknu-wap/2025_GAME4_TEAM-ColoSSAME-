using System.Collections.Generic;
using BattleK.Scripts.AI;
using BattleK.Scripts.Combat.Damage;
using BattleK.Scripts.Manager;
using Shop.Item.Runner.Battle.Stat;
using TeamManage;
using UnityEngine;

namespace Shop.Item.Runner.Battle
{
    [DisallowMultipleComponent]
    public class BattleItemEffectRunner : MonoBehaviour
    {
        private static BattleItemEffectRunner instance;

        [Header("Manager")]
        [SerializeField] private AI_Manager aiManager;
        [SerializeField] private CalculateManager calculateManager;

        [Header("Auto Start")]
        [SerializeField] private bool waitForCalculatedStats = true;
        [SerializeField, Min(0)] private int calculatedStatsFallbackFrameDelay = 5;

        [Header("전투 후 소모")]
        [Tooltip("넣으면 전투가 끝난 뒤 출전한 용병의 1회용 아이템을 1개 쓴다")]
        [SerializeField] private ItemDatabase itemDatabase;

        // 이번 전투에 출전한 아군 용병 ID (죽으면 playerUnits에서 빠지므로 따로 모은다)
        private readonly HashSet<string> foughtUnitIds = new HashSet<string>();

        private BattleItemEffectContext context;
        private BattleItemEffectDispatcher dispatcher;
        private CombatEvents combatEvents;
        private CalculateManager subscribedCalculateManager;
        private bool battleStartApplied;
        private bool calculatedStatsReady;
        private int autoStartReadyFrame = -1;

        private void Awake()
        {
            if (instance && instance != this)
            {
                enabled = false;
                Destroy(this);
                return;
            }

            instance = this;
            context = new BattleItemEffectContext(
                new BattleItemEffectRegistry(), new BattleItemTargetResolver(), new BattleItemStatApplier());
            dispatcher = new BattleItemEffectDispatcher(context);
        }

        private void OnEnable()
        {
            TrySubscribeToStatsReady();
        }

        private void OnDisable()
        {
            if (subscribedCalculateManager)
                subscribedCalculateManager.OnStatsReady -= HandleStatsReady;

            subscribedCalculateManager = null;

            if (context != null)
                ClearBattleState();

            calculatedStatsReady = false;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private void Update()
        {
            if (!battleStartApplied)
                TryAutoStartBattle();

            if (!battleStartApplied) return;

            if (!aiManager || aiManager.IsAlreadyDone)
            {
                ApplyBattleEndEffects();
                return;
            }

            RegisterCurrentUnits();
            dispatcher.UpdateTickEffects(Time.deltaTime);
            dispatcher.UpdateLowHpEffects();
        }

        private void StartBattle()
        {
            context.SetAiManager(aiManager);
            RegisterCurrentUnits();
            battleStartApplied = true;

            combatEvents = aiManager.Combat.Events;
            combatEvents.Killed += HandleCombatKill;
            dispatcher.Dispatch(ItemEffectTrigger.BattleStart);
        }

        private void RegisterCurrentUnits()
        {
            RegisterUnits(aiManager.playerUnits);
            CollectFoughtUnits(aiManager.playerUnits);
            RegisterUnits(aiManager.enemyUnits);
        }

        private void RegisterUnits(List<StaticAICore> units)
        {
            if (units == null) return;

            for (int i = 0; i < units.Count; i++)
            {
                StaticAICore unit = units[i];
                if (!unit || !unit.IsInitialized) continue;
                if (context.Registry.RegisterUnit(unit))
                    dispatcher.RegisterReviveProviders(unit);
            }
        }

        private void CollectFoughtUnits(List<StaticAICore> units)
        {
            if (units == null) return;

            foreach (StaticAICore unit in units)
                if (unit && unit.TryGetComponent(out CharacterID id) && !string.IsNullOrWhiteSpace(id.characterKey))
                    foughtUnitIds.Add(id.characterKey.Trim());
        }

        // 효과가 적용된 전투가 승패까지 났을 때만 쓴다. 도중에 나가면 쓰지 않는다.
        private void ConsumeUsedItems()
        {
            if (!aiManager || !aiManager.IsAlreadyDone || UserManager.Instance == null) return;

            if (EquipmentService.ConsumeBattleItems(UserManager.Instance.user, foughtUnitIds, itemDatabase))
                UserManager.Instance.SaveUser();
        }

        private void ApplyBattleEndEffects()
        {
            dispatcher.Dispatch(ItemEffectTrigger.BattleEnd);
            ConsumeUsedItems();
            ClearBattleState();
            calculatedStatsReady = false;
        }

        private void HandleCombatKill(DamageResult result)
        {
            // AI_Manager processes the death first. Only confirmed combat deaths trigger items.
            if (!battleStartApplied || !result.Target || !result.Target.IsDead) return;

            dispatcher.NotifyUnitDeath(result.Target, result.Attacker);
        }

        private void TryAutoStartBattle()
        {
            if (!aiManager) aiManager = AI_Manager.Instance;
            if (!aiManager || aiManager.Combat == null || aiManager.IsAlreadyDone) return;

            if (!HasInitializedUnits(aiManager.playerUnits) ||
                !HasInitializedUnits(aiManager.enemyUnits))
            {
                autoStartReadyFrame = -1;
                return;
            }

            if (CanApplyItemStatsAfterBaseStats())
                StartBattle();
        }

        private bool CanApplyItemStatsAfterBaseStats()
        {
            if (!waitForCalculatedStats || calculatedStatsReady) return true;

            TrySubscribeToStatsReady();
            if (!subscribedCalculateManager) return true;

            if (autoStartReadyFrame < 0)
                autoStartReadyFrame = Time.frameCount;

            return Time.frameCount - autoStartReadyFrame >= calculatedStatsFallbackFrameDelay;
        }

        private void TrySubscribeToStatsReady()
        {
            if (!waitForCalculatedStats || subscribedCalculateManager) return;

            if (!calculateManager)
                calculateManager = FindObjectOfType<CalculateManager>();

            if (!calculateManager) return;

            subscribedCalculateManager = calculateManager;
            subscribedCalculateManager.OnStatsReady += HandleStatsReady;
        }

        private void HandleStatsReady()
        {
            calculatedStatsReady = true;
        }

        private static bool HasInitializedUnits(List<StaticAICore> units)
        {
            if (units == null || units.Count == 0) return false;

            for (int i = 0; i < units.Count; i++)
            {
                StaticAICore unit = units[i];
                if (!unit || unit.runtimeStat == null || !unit.IsInitialized)
                    return false;
            }

            return true;
        }

        private void ClearBattleState()
        {
            battleStartApplied = false;

            if (combatEvents != null)
            {
                combatEvents.Killed -= HandleCombatKill;
                combatEvents = null;
            }

            dispatcher.RemoveReviveProviders();
            context.StatApplier.RemoveAllAppliedEffects();
            context.Registry.Clear();
            foughtUnitIds.Clear();
            autoStartReadyFrame = -1;
        }
    }
}
