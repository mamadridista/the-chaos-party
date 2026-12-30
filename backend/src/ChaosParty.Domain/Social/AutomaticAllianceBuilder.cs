using ChaosParty.Domain.Exceptions;

namespace ChaosParty.Domain.Social;

public static class AutomaticAllianceBuilder
{
    /// <summary>
    /// بازیکنان را بر اساس امتیاز کل (CP) به‌صورت متوازن به اتحادهای ۲ نفره
    /// (و در تعداد فرد، یک اتحاد ۳ نفره) تقسیم می‌کند.
    /// </summary>
    public static IReadOnlyList<RoundAlliance> BuildBalancedAlliances(
        int roundNumber,
        IReadOnlyDictionary<Guid, decimal> playerCpMap)
    {
        if (playerCpMap.Count < 4 || playerCpMap.Count > 10)
            throw new DomainException("Automatic alliances require between 4 and 10 active players.");

        // مرتب‌سازی نزولی بر اساس CP و جفت‌سازی قوی‌ترین با ضعیف‌ترین برای توازن قدرت
        var ordered = playerCpMap
            .OrderByDescending(kv => kv.Value)
            .ThenBy(kv => kv.Key)
            .Select(kv => kv.Key)
            .ToList();

        var alliances = new List<RoundAlliance>();
        var left = 0;
        var right = ordered.Count - 1;
        var index = 1;

        while (left < right)
        {
            // اگر دقیقاً ۳ بازیکن باقی مانده باشد، هر سه در یک اتحاد قرار می‌گیرند
            if (right - left == 2)
            {
                alliances.Add(new RoundAlliance(
                    roundNumber,
                    $"Alliance {index++}",
                    [ordered[left], ordered[left + 1], ordered[right]]));
                break;
            }

            alliances.Add(new RoundAlliance(
                roundNumber,
                $"Alliance {index++}",
                [ordered[left], ordered[right]]));

            left++;
            right--;
        }

        return alliances;
    }
}