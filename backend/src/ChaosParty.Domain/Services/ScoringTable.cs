namespace ChaosParty.Domain.Services;

public static class ScoringTable
{
    private static readonly decimal[] RankPoints = [100m, 75m, 55m, 40m, 30m];
    private const decimal DefaultLowerRankPoints = 20m;

    public static decimal GetPointsForRank(int rank)
    {
        if (rank <= 0)
            throw new ArgumentOutOfRangeException(nameof(rank), "Rank must be >= 1.");

        return rank <= RankPoints.Length
            ? RankPoints[rank - 1]
            : DefaultLowerRankPoints;
    }

    /// <summary>
    /// Converts raw mini-game scores (higher is better) into standard CP using average tie-splitting.
    /// Players with null raw score (NO_RESPONSE / non-participation) receive 0 CP.
    /// </summary>
    public static Dictionary<Guid, decimal> CalculateRoundCp(
        IReadOnlyDictionary<Guid, decimal?> rawScores)
    {
        var result = new Dictionary<Guid, decimal>();

        foreach (var (playerId, score) in rawScores.Where(kv => kv.Value is null))
        {
            result[playerId] = 0m;
        }

        var groups = rawScores
            .Where(kv => kv.Value.HasValue)
            .GroupBy(kv => kv.Value!.Value)
            .OrderByDescending(g => g.Key)
            .ToList();

        var currentRank = 1;

        foreach (var group in groups)
        {
            var count = group.Count();
            decimal sum = 0m;

            for (var i = 0; i < count; i++)
            {
                sum += GetPointsForRank(currentRank + i);
            }

            var average = sum / count;

            foreach (var item in group)
            {
                result[item.Key] = average;
            }

            currentRank += count;
        }

        return result;
    }
}