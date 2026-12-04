using System;
using System.Collections.Generic;
using System.Linq;

namespace NineTapTour.Core.Calculations;

/// <summary>
/// First place prize for tournaments with at least <see cref="MinimumEntries"/> entries.
/// </summary>
public sealed record PayoutFirstPlaceTier(int MinimumEntries, int Amount);

/// <summary>
/// The payout rules the tournament director uses. Kept in one place so the
/// numbers can change without touching the algorithm.
/// </summary>
public sealed class PayoutSettings
{
    /// <summary>
    /// First place prize by entry count. The first tier whose minimum the entry count
    /// meets is used, so tiers are checked from the highest minimum down.
    /// </summary>
    public IReadOnlyList<PayoutFirstPlaceTier> FirstPlaceTiers { get; init; } =
    [
        new(200, 1100),
        new(150, 1050),
        new(0, 1000),
    ];

    /// <summary>
    /// Last cashing place gets the squad entry fee back.
    /// </summary>
    public int LastPlaceAmount { get; init; } = 65;

    /// <summary>
    /// Dollar steps between neighboring places from 4th place down to last place,
    /// smallest first. Steps never shrink going up the standings. When the prize
    /// fund cannot pay the smallest step everywhere, steps of $1 and $0 are used.
    /// Beyond the last step the ladder keeps growing by $5.
    /// </summary>
    public IReadOnlyList<int> StepLadder { get; init; } = [2, 3, 5, 10, 15];

    public static PayoutSettings Default { get; } = new();
}

/// <summary>
/// Payout per place (index 0 is 1st place), in whole dollars.
/// </summary>
/// <param name="Amounts">Prize for each place, highest place first; empty when <see cref="Error"/> is set</param>
/// <param name="Unallocated">Prize fund dollars that could not be given out without breaking a rule</param>
/// <param name="Error">Why no payouts could be calculated, or null</param>
public sealed record PayoutResult(IReadOnlyList<int> Amounts, int Unallocated, string? Error)
{
    public bool Succeeded => Error == null;
    public int Total => Amounts.Sum();
}

/// <summary>
/// Splits a tournament's prize fund among the cashing places:
/// <list type="bullet">
/// <item>1st place is set by the number of entries (<see cref="PayoutSettings.FirstPlaceTiers"/>).</item>
/// <item>2nd place gets half of 1st, 3rd place gets about half of 2nd (see below).</item>
/// <item>Last place gets the entry fee (<see cref="PayoutSettings.LastPlaceAmount"/>).</item>
/// <item>Places from last up to 4th climb in steps from <see cref="PayoutSettings.StepLadder"/>
/// ($2, $3, $5, $10, $15). A step is never smaller than the step below it, and 4th place
/// never pays more than 3rd.</item>
/// <item>The whole prize fund is given out: the steps are sized to use as much of it as
/// they can, and the dollars left over are added to 3rd place (never above 2nd).</item>
/// </list>
/// </summary>
public static class PayoutCalculator
{
    /// <summary>
    /// Returns the first place prize for a tournament with this many entries.
    /// </summary>
    public static int GetFirstPlaceAmount(int totalEntries, PayoutSettings? settings = null)
    {
        settings ??= PayoutSettings.Default;
        foreach (PayoutFirstPlaceTier tier in settings.FirstPlaceTiers.OrderByDescending(t => t.MinimumEntries))
        {
            if (totalEntries >= tier.MinimumEntries)
            {
                return tier.Amount;
            }
        }
        return settings.FirstPlaceTiers.Min(t => t.Amount);
    }

    /// <summary>
    /// Calculates the payout for each cashing place.
    /// </summary>
    /// <param name="totalEntries">All entries in the tournament; sets the first place prize</param>
    /// <param name="cashingPlaces">How many places are paid</param>
    /// <param name="prizeFund">Total dollars to give out</param>
    public static PayoutResult Calculate(int totalEntries, int cashingPlaces, int prizeFund, PayoutSettings? settings = null)
    {
        settings ??= PayoutSettings.Default;

        if (cashingPlaces <= 0)
        {
            return new PayoutResult([], 0, "There must be at least one cashing place.");
        }
        if (prizeFund <= 0)
        {
            return new PayoutResult([], 0, "Enter a prize fund greater than $0.");
        }

        int first = GetFirstPlaceAmount(totalEntries, settings);
        int second = first / 2;
        int third = second / 2;
        int last = settings.LastPlaceAmount;

        // Fixed prizes: 1st, 2nd, 3rd and last place (as many as there are places)
        List<int> fixedTop = new List<int> { first, second, third }.Take(Math.Min(cashingPlaces, 3)).ToList();
        bool hasLastPlace = cashingPlaces >= 4;
        int middleCount = Math.Max(0, cashingPlaces - 4);

        int minimumNeeded = fixedTop.Sum() + (hasLastPlace ? last : 0) + middleCount * last;
        if (prizeFund < minimumNeeded)
        {
            return new PayoutResult([], 0,
                $"A prize fund of ${prizeFund:N0} is not enough for {cashingPlaces} places. " +
                $"Paying 1st ${first:N0}, 2nd ${second:N0}, 3rd ${third:N0} and ${last} to every other place needs at least ${minimumNeeded:N0}.");
        }

        // Money left once every middle place has been paid the last place amount
        int extra = prizeFund - minimumNeeded;

        int[] steps = CalculateMiddleSteps(middleCount, extra, third - last, settings, out int unallocated);

        // Dollars the steps could not use go to 3rd place, as the director does by hand,
        // so 3rd ends up about half of 2nd. 3rd never pays more than 2nd.
        List<int> amounts = [.. fixedTop];
        if (amounts.Count >= 3)
        {
            int toThird = Math.Min(unallocated, second - third);
            amounts[2] += toThird;
            unallocated -= toThird;
        }

        if (hasLastPlace)
        {
            // Steps run from the bottom up: steps[0] is the gap between last place and the place above it
            int[] middle = new int[middleCount];
            int running = last;
            for (int i = 0; i < middleCount; i++)
            {
                running += steps[i];
                middle[middleCount - 1 - i] = running;
            }
            amounts.AddRange(middle);
            amounts.Add(last);
        }

        return new PayoutResult(amounts, unallocated, null);
    }

    /// <summary>
    /// Chooses the step between each pair of neighboring middle places so that the
    /// steps add up to exactly <paramref name="extra"/> dollars across all places.
    /// </summary>
    /// <param name="count">Number of middle places (4th down to second-to-last)</param>
    /// <param name="extra">Dollars to give the middle places above the last place amount each</param>
    /// <param name="maxRise">How far 3rd place is above last place; 4th place and the steps below it must fit under it</param>
    /// <param name="unallocated">Dollars that could not be given out</param>
    /// <returns>Steps from the bottom up</returns>
    private static int[] CalculateMiddleSteps(int count, int extra, int maxRise, PayoutSettings settings, out int unallocated)
    {
        if (count == 0)
        {
            unallocated = extra;
            return [];
        }

        // Step sizes the levels map to: $0 and $1 for a tight prize fund, then the director's ladder
        List<int> ladder = [.. new[] { 0, 1 }.Concat(settings.StepLadder).Where(s => s >= 0).Distinct().OrderBy(s => s)];
        int StepAt(int level) => level < ladder.Count ? ladder[level] : ladder[^1] + 5 * (level - ladder.Count + 1);
        int baseLevel = ladder.IndexOf(settings.StepLadder.Count > 0 ? settings.StepLadder.Min() : 0);

        // A step low in the standings raises every place above it, so it costs once per place it lifts
        int Weight(int i) => count - i;

        // 1. Bands: every 'bandLength' places the step moves up one size ($2 -> $3 -> $5 ...).
        //    Shorter bands climb faster and use more money, so take the shortest that fits.
        //    When the prize fund cannot pay the smallest step everywhere, the bands start at $1, then $0.
        int[] levels = new int[count];
        bool bandFound = false;
        for (int startLevel = baseLevel; startLevel >= 0 && !bandFound; startLevel--)
        {
            for (int bandLength = 1; bandLength <= count && !bandFound; bandLength++)
            {
                int[] candidate = new int[count];
                for (int i = 0; i < count; i++)
                {
                    candidate[i] = startLevel + i / bandLength;
                }
                if (Cost(candidate) <= extra && Fits(Rise(candidate), StepAt(candidate[^1])))
                {
                    levels = candidate;
                    bandFound = true;
                }
            }
        }

        int remaining = extra - Cost(levels);
        int rise = Rise(levels);

        // 2. Spend what is left by moving single steps up one size. Lower steps cost more, so
        //    they are tried first, and a step may never pass the one above it.
        bool raised = true;
        while (raised)
        {
            raised = false;
            for (int i = 0; i < count; i++)
            {
                int gain = StepAt(levels[i] + 1) - StepAt(levels[i]);
                bool isTop = i == count - 1;
                bool staysBelowNext = isTop || StepAt(levels[i] + 1) <= StepAt(levels[i + 1]);
                int newTopStep = isTop ? StepAt(levels[i] + 1) : StepAt(levels[count - 1]);
                if (staysBelowNext && gain * Weight(i) <= remaining && Fits(rise + gain, newTopStep))
                {
                    levels[i]++;
                    remaining -= gain * Weight(i);
                    rise += gain;
                    raised = true;
                }
            }
        }

        int[] steps = [.. levels.Select(StepAt)];

        // 3. Whatever is left (less than another step) goes to 3rd place; see Calculate
        unallocated = remaining;
        return steps;

        // 4th place stays far enough below 3rd that the step into 3rd is no smaller than the step into 4th
        bool Fits(int totalRise, int topStep) => totalRise + topStep <= maxRise;

        int Cost(int[] lv)
        {
            int total = 0;
            for (int i = 0; i < lv.Length; i++)
            {
                total += StepAt(lv[i]) * Weight(i);
            }
            return total;
        }

        int Rise(int[] lv) => lv.Sum(StepAt);
    }

    /// <summary>
    /// Shares prizes between tied rows: every row in a run of equal places gets the
    /// average of the prizes for the places the run covers, so the total is unchanged.
    /// Cents left over from the split go to the first row of the run.
    /// </summary>
    /// <param name="amounts">Prize per row, in standings order</param>
    /// <param name="places">Place shown on each row, in the same order</param>
    public static List<decimal> SplitTies(IReadOnlyList<int> amounts, IReadOnlyList<int> places)
    {
        if (amounts.Count != places.Count)
        {
            throw new ArgumentException("Each row needs one place.", nameof(places));
        }

        List<decimal> result = [.. amounts.Select(a => (decimal)a)];
        int start = 0;
        while (start < amounts.Count)
        {
            int end = start;
            while (end + 1 < amounts.Count && places[end + 1] == places[start] && places[start] > 0)
            {
                end++;
            }

            int runLength = end - start + 1;
            if (runLength > 1)
            {
                decimal runTotal = 0;
                for (int i = start; i <= end; i++)
                {
                    runTotal += amounts[i];
                }
                decimal share = Math.Floor(runTotal / runLength * 100) / 100;
                for (int i = start; i <= end; i++)
                {
                    result[i] = share;
                }
                result[start] += runTotal - share * runLength;
            }
            start = end + 1;
        }
        return result;
    }
}
