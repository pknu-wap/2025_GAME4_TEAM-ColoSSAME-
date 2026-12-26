using System.Collections.Generic;
using BattleK.Scripts.Data.Stat;
using UnityEngine;

public class RecruitManager : MonoBehaviour
{
    private const int FiveStarRarity = 5;
    private const int FourStarRarity = 4;
    private const int ThreeStarRarity = 3;

    // 천장: 이 횟수 안에 ★4 이상이 한 번은 나온다
    public const int PityLimit = 10;

    [Header("등급 확률 (%)")]
    [SerializeField] private float fiveStarRate = 1f;
    [SerializeField] private float fourStarRate = 10f;

    [Header("중복 보상")]
    [SerializeField] private ItemData duplicateRewardItem;
    [SerializeField] private int duplicateRewardStone = 2;

    private float ThreeStarRateValue => 100f - fiveStarRate - fourStarRate;

    public ItemData DuplicateRewardItem => duplicateRewardItem;
    public int DuplicateRewardStone => duplicateRewardStone;

    // ★4 이상 확정까지 남은 횟수 (1이면 다음 영입이 확정)
    public static int PityLeft(User user) => PityLimit - Mathf.Clamp(user != null ? user.recruitPity : 0, 0, PityLimit - 1);

    // 지금 보유한 용병을 도감에 적는다. 저장은 다음 저장 때 함께 된다.
    public static void SyncCodex(User user)
    {
        if (user == null) return;
        user.codexIds ??= new List<string>();
        if (user.myUnits == null) return;
        foreach (Unit unit in user.myUnits)
        {
            if (unit != null && !user.codexIds.Contains(unit.Id)) user.codexIds.Add(unit.Id);
        }
    }

    public float RateOf(int rarity)
    {
        if (rarity == FiveStarRarity) return fiveStarRate;
        return rarity == FourStarRarity ? fourStarRate : ThreeStarRateValue;
    }

    // 성공이 확정된 경우에만 골드를 차감한다. cost는 호출 측(RecruitUI)이 전달한다.
    public RecruitResult Recruit(int cost)
    {
        List<RecruitResult> results = RecruitMany(cost, 1, out RecruitStatus status);
        return status == RecruitStatus.Success ? results[0] : RecruitResult.Fail(status);
    }

    // count번 연속 영입. totalCost는 한 번에 차감하고, 천장은 한 번씩 센다.
    // 보유 한도를 넘은 결과는 RequiresReplacement로 돌려주며 ConfirmReplacement / CancelReplacement로 처리한다.
    public List<RecruitResult> RecruitMany(int totalCost, int count, out RecruitStatus status)
    {
        var results = new List<RecruitResult>();

        if (UserManager.Instance == null || UserManager.Instance.user == null || count < 1)
        {
            Debug.LogWarning("[RecruitManager] UserManager가 준비되지 않았습니다.");
            status = RecruitStatus.Misconfigured;
            return results;
        }

        if (duplicateRewardItem == null)
        {
            Debug.LogWarning("[RecruitManager] duplicateRewardItem(ItemData)이 연결되어 있지 않습니다.");
            status = RecruitStatus.Misconfigured;
            return results;
        }

        List<CharacterData> recruitableCharacters = GetRecruitableCharacters();

        if (recruitableCharacters.Count == 0)
        {
            Debug.LogWarning("[RecruitManager] 뽑기 대상이 없습니다.");
            status = RecruitStatus.NoCandidates;
            return results;
        }

        if (!UserManager.Instance.SpendGold(totalCost))
        {
            status = RecruitStatus.NotEnoughGold;
            return results;
        }

        for (int i = 0; i < count; i++)
        {
            results.Add(RollOnce(recruitableCharacters));
        }

        // 교체 대기 결과는 저장을 거치지 않으므로 천장 횟수까지 여기서 저장한다.
        UserManager.Instance.SaveUser();

        status = RecruitStatus.Success;
        return results;
    }

    private RecruitResult RollOnce(List<CharacterData> candidates)
    {
        int rarity = DetermineRarityWithPity(UserManager.Instance.user);
        CharacterData selectedCharacter = SelectRandomCharacter(candidates);
        bool isDuplicate = IsCharacterOwned(selectedCharacter);

        if (!isDuplicate && IsOwnedUnitsFull())
        {
            return RecruitResult.PendingReplacement(selectedCharacter, rarity, duplicateRewardItem, duplicateRewardStone);
        }

        RecruitResult result = BuildResult(selectedCharacter, rarity, isDuplicate);
        ApplyResultToUser(result);
        return result;
    }

    private int DetermineRarityWithPity(User user)
    {
        int rarity = DetermineRarity();

        // 확정 차례에 ★3이 나오면 원래 확률 비율대로 ★5 / ★4 중에서 다시 정한다.
        if (rarity < FourStarRarity && PityLeft(user) <= 1)
        {
            float roll = Random.Range(0f, fiveStarRate + fourStarRate);
            rarity = roll < fiveStarRate ? FiveStarRarity : FourStarRarity;
        }

        user.recruitPity = rarity >= FourStarRarity ? 0 : user.recruitPity + 1;
        return rarity;
    }

    public bool ConfirmReplacement(RecruitResult pending, string replacedUnitId)
    {
        if (!IsValidPending(pending) || string.IsNullOrEmpty(replacedUnitId))
        {
            Debug.LogWarning("[RecruitManager] 교체 요청이 올바르지 않습니다.");
            return false;
        }

        if (IsCharacterOwned(pending.Character))
        {
            Debug.LogWarning($"[RecruitManager] 이미 보유한 유닛이라 교체할 수 없습니다: {pending.Character.Unit_ID}");
            return false;
        }

        // 내보낸 용병도 도감에는 남긴다 (ReplaceUnit이 저장까지 한다)
        SyncCodex(UserManager.Instance.user);
        UserManager.Instance.ReplaceUnit(replacedUnitId, CreateUnit(pending));
        return true;
    }

    public void CancelReplacement(RecruitResult pending)
    {
        if (!IsValidPending(pending))
        {
            Debug.LogWarning("[RecruitManager] 취소할 교체 요청이 올바르지 않습니다.");
            return;
        }

        if (pending.RewardItem == null)
        {
            Debug.LogWarning("[RecruitManager] 교체 취소 보상(ItemData)이 없습니다.");
            return;
        }

        UserManager.Instance.AddItem(pending.RewardItem.id.ToString(), pending.RewardStoneAmount);
    }

    private bool IsValidPending(RecruitResult pending)
    {
        return pending != null
            && pending.RequiresReplacement
            && pending.Character != null
            && UserManager.Instance != null
            && UserManager.Instance.user != null;
    }

    private bool IsOwnedUnitsFull()
    {
        List<Unit> myUnits = UserManager.Instance.user.myUnits;
        return myUnits != null && myUnits.Count >= UserManager.MaxOwnedUnits;
    }
    
    private int DetermineRarity()
    {
        float roll = Random.Range(0f, 100f);

        if (roll < fiveStarRate)
        {
            return FiveStarRarity;
        }

        if (roll < fiveStarRate + fourStarRate)
        {
            return FourStarRarity;
        }

        return ThreeStarRarity;
    }
    private List<CharacterData> GetRecruitableCharacters()
    {
        string currentFamilyId = FamilyUtility.GetCurrentFamilyId();

        if (string.IsNullOrEmpty(currentFamilyId))
        {
            return new List<CharacterData>();
        }

        List<CharacterData> familyUnits = UnitDataManager.Instance.GetFamilyUnits(currentFamilyId);

        if (familyUnits == null)
        {
            return new List<CharacterData>();
        }

        return familyUnits;
    }
    private CharacterData SelectRandomCharacter(List<CharacterData> candidates)
    {
        int index = Random.Range(0, candidates.Count);
        return candidates[index];
    }

    private bool IsCharacterOwned(CharacterData character)
    {
        return UserManager.Instance.GetMyUnitById(character.Unit_ID) != null;
    }

    private RecruitResult BuildResult(CharacterData character, int rarity, bool isDuplicate)
    {
        ItemData rewardItem = isDuplicate ? duplicateRewardItem : null;
        int stoneAmount = isDuplicate ? duplicateRewardStone : 0;
        return new RecruitResult(character, rarity, isDuplicate, rewardItem, stoneAmount);
    }

    private void ApplyResultToUser(RecruitResult result)
    {
        if (result.IsDuplicate)
        {
            UserManager.Instance.AddItem(result.RewardItem.id.ToString(),result.RewardStoneAmount);
        }
        else
        {
            UserManager.Instance.AddUnit(CreateUnit(result));
        }
    }

    private static Unit CreateUnit(RecruitResult result)
    {
        return new Unit(
            result.Character.Unit_ID,
            result.AcquiredRarity,
            result.Character.Unit_Name,
            result.Character.Class);
    }
}