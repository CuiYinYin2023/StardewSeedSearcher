using StardewSeedSearcher.Core;

namespace StardewSeedSearcher.Features;

public sealed record BooksellerCondition(int Year, int Season, int FirstDay, int? SecondDay);

internal sealed class BooksellerPredictor(BooksellerCondition[] conditions) : ISearchFeature
{
    private static readonly int[][] CandidateDays =
    [
        [11, 12, 21, 22, 25],
        [9, 12, 18, 25, 27],
        [4, 7, 8, 9, 12, 19, 22, 25],
        [5, 11, 12, 19, 22, 24]
    ];

    public string Name => "书商预测";
    public bool IsEnabled { get; set; } = true;

    public bool Check(int gameID, bool useLegacyRandom)
    {
        foreach (var condition in conditions)
        {
            var pair = PredictDays(gameID, useLegacyRandom, condition.Year, condition.Season);
            if (!Matches(pair, condition.FirstDay, condition.SecondDay))
                return false;
        }

        return true;
    }

    public int EstimateCost(bool useLegacyRandom) => conditions.Length;

    public object[] GetDetails(int gameID, bool useLegacyRandom) =>
        conditions.Select(condition =>
        {
            var (earlier, later) = PredictDays(gameID, useLegacyRandom, condition.Year, condition.Season);
            return new { year = condition.Year, season = condition.Season, days = new[] { earlier, later } };
        }).ToArray();

    public static bool TryCreate(IEnumerable<BooksellerCondition?> requestedConditions, out BooksellerPredictor? predictor)
    {
        predictor = null;
        var validConditions = new List<BooksellerCondition>();
        foreach (var condition in requestedConditions)
        {
            if (condition is null || !IsValidCondition(condition.Year, condition.Season, condition.FirstDay, condition.SecondDay))
                return false;

            validConditions.Add(condition);
        }

        // 同年同季的条件合并为一次日程预测。
        var mergedConditions = new List<BooksellerCondition>();
        foreach (var group in validConditions.GroupBy(condition => (condition.Year, condition.Season)))
        {
            var days = new HashSet<int>();
            foreach (var condition in group)
            {
                days.Add(condition.FirstDay);
                if (condition.SecondDay is int secondDay)
                    days.Add(secondDay);
            }

            if (days.Count > 2)
                return false;

            var (year, season) = group.Key;
            int first = days.Min();
            int? second = days.Count == 2 ? days.Max() : null;
            if (!IsValidCondition(year, season, first, second))
                return false;

            mergedConditions.Add(new BooksellerCondition(year, season, first, second));
        }

        if (mergedConditions.Count > 0)
        {
            predictor = new BooksellerPredictor(
                mergedConditions.OrderBy(condition => condition.Year).ThenBy(condition => condition.Season).ToArray());
        }

        return true;
    }

    private static bool IsValidCondition(int year, int season, int firstDay, int? secondDay) =>
        year > 0 && season >= 0 && season < CandidateDays.Length
        && GetPairs(season).Any(pair => Matches(pair, firstDay, secondDay));

    public static IEnumerable<int[][]> GetSeasonPairs()
    {
        for (int season = 0; season < CandidateDays.Length; season++)
            yield return GetPairs(season).Select(pair => new[] { pair.Earlier, pair.Later }).ToArray();
    }

    private static (int Earlier, int Later) PredictDays(int gameID, bool useLegacyRandom, int year, int season)
    {
        // Utility.getDaysOfBooksellerThisSeason 抽取一次，另一天按候选列表的偏移量得到
        int randomSeed = HashHelper.GetRandomSeed(unchecked(year * 11), gameID, season, 0, 0, useLegacyRandom);
        var candidates = CandidateDays[season];
        int index = new Random(randomSeed).Next(candidates.Length);
        return GetPair(candidates, index);
    }

    private static IEnumerable<(int Earlier, int Later)> GetPairs(int season)
    {
        var candidates = CandidateDays[season];
        return Enumerable.Range(0, candidates.Length).Select(index => GetPair(candidates, index)).Distinct();
    }

    private static (int Earlier, int Later) GetPair(int[] candidates, int index)
    {
        int first = candidates[index];
        int second = candidates[(index + candidates.Length / 2) % candidates.Length];
        return (Math.Min(first, second), Math.Max(first, second));
    }

    private static bool Matches((int Earlier, int Later) pair, int firstDay, int? secondDay) =>
        secondDay is int day
            ? pair == (Math.Min(firstDay, day), Math.Max(firstDay, day))
            : firstDay == pair.Earlier || firstDay == pair.Later;
}
