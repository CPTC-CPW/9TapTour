using NineTapTour.Core.Calculations;
using NineTapTour.Core.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NineTapTour.Core.Services;

/// <summary>
/// Headless implementation of the finalize-tournament calculation and decision logic.
/// All methods are pure; logic was moved verbatim from FrmFinalizeTournament (M7.1).
/// </summary>
public class FinalizeCalculationService : IFinalizeCalculationService
{
    // Scores this many pins (or more) below the league average flag potential sandbagging
    private const int SandbagThreshold = 40;

    // Size of the rolling entry window used for the 30-entry average
    internal const int ThirtyEntryWindow = 30;

    public FinalizeRowResult RecalculateRow(FinalizeRowInput input)
    {
        int hdcp = input.Handicap;
        bool handicapWasDerived = false;

        // When no stored handicap is available, derive it from the ADJ AVG entered by the
        // director. This only fills in a missing value — it never overwrites a valid stored handicap.
        if (hdcp == 0 && input.AdjustedAvg > 0)
        {
            hdcp = TournamentCalculations.CalculateHandicapPins(input.AdjustedAvg);
            handicapWasDerived = true;
        }

        int g1 = input.Game1Checked ? input.Game1 ?? 0 : 0;
        int g2 = input.Game2Checked ? input.Game2 ?? 0 : 0;
        int g3 = input.Game3Checked ? input.Game3 ?? 0 : 0;
        int g4 = input.Game4Checked ? input.Game4 ?? 0 : 0;

        int scratch      = g1 + g2 + g3 + g4;
        int checkedGames = (input.Game1Checked ? 1 : 0) + (input.Game2Checked ? 1 : 0)
                         + (input.Game3Checked ? 1 : 0) + (input.Game4Checked ? 1 : 0);

        int hdcpTotal = scratch + (checkedGames * (hdcp + input.BaseBonus));
        int entryAvg  = checkedGames > 0 ? scratch / checkedGames : 0;

        return new FinalizeRowResult(hdcp, handicapWasDerived, scratch, checkedGames, entryAvg, hdcpTotal);
    }

    public int ComputeCombinedHdcpTotal(int myScratch, int myCheckedGames, int myHandicap, int myBaseBonus,
        int partnerScratch, int partnerCheckedGames, int partnerHandicap, int partnerBaseBonus)
    {
        return myScratch + partnerScratch
            + myCheckedGames * (myHandicap + myBaseBonus)
            + partnerCheckedGames * (partnerHandicap + partnerBaseBonus);
    }

    public int? ComputeNewHdcpPreview(int adjustedAvg)
    {
        return adjustedAvg > 0 ? TournamentCalculations.CalculateHandicapPins(adjustedAvg) : null;
    }

    public double Compute30EntryAverage(int historyScratch, int historyGames, int currentScratch, int currentGames)
        => ThirtyEntryAverage(historyScratch, historyGames, currentScratch, currentGames);

    public (int Scratch, int Games) Compute30EntryHistory(IEnumerable<HistoryGameEntry> entriesNewestFirst, int currentEntryCount)
        => SumThirtyEntryHistory(entriesNewestFirst, currentEntryCount);

    /// <summary>
    /// Pins ÷ games over the 30-entry window, rounded to 1 decimal. Shared by the Finalize
    /// grid's "30 Entry AVG" column and the true average saved on each game, so both agree.
    /// </summary>
    public static double ThirtyEntryAverage(int historyScratch, int historyGames, int currentScratch, int currentGames)
    {
        int totalGames   = historyGames + currentGames;
        int totalScratch = historyScratch + currentScratch;
        return totalGames > 0 ? Math.Round((double)totalScratch / totalGames, 1) : 0;
    }

    /// <summary>
    /// Adds up counted pins and games from the most recent entries, newest first, until the
    /// 30-entry window (less this tournament's entries) is full. Unticked games are left out,
    /// and an entry with no counted games does not use up a place in the window.
    /// </summary>
    public static (int Scratch, int Games) SumThirtyEntryHistory(IEnumerable<HistoryGameEntry> entriesNewestFirst, int currentEntryCount)
    {
        int limit = Math.Max(ThirtyEntryWindow - currentEntryCount, 0);
        int totalScratch = 0, totalGames = 0, taken = 0;

        foreach (HistoryGameEntry g in entriesNewestFirst)
        {
            if (taken >= limit) break;
            int gCount = (g.UseGame1 != false && g.Game1.HasValue ? 1 : 0)
                       + (g.UseGame2 != false && g.Game2.HasValue ? 1 : 0)
                       + (g.UseGame3 != false && g.Game3.HasValue ? 1 : 0)
                       + (g.UseGame4 != false && g.Game4.HasValue ? 1 : 0);
            if (gCount == 0) continue;
            totalScratch += (g.UseGame1 != false ? (g.Game1 ?? 0) : 0)
                          + (g.UseGame2 != false ? (g.Game2 ?? 0) : 0)
                          + (g.UseGame3 != false ? (g.Game3 ?? 0) : 0)
                          + (g.UseGame4 != false ? (g.Game4 ?? 0) : 0);
            totalGames   += gCount;
            taken++;
        }

        return (totalScratch, totalGames);
    }

    public bool IsSandbaggingScore(double leagueAverage, int score)
    {
        return leagueAverage > 0 && score > 0 && (leagueAverage - score) >= SandbagThreshold;
    }

    public bool IsRowValid(bool directorChecked, int adjustedAvg)
    {
        return directorChecked && adjustedAvg != 0;
    }

    public UseGameFlags DetermineUseGameDefaults(int? game1, int? game2, int? game3, int? game4,
        bool? useGame1, bool? useGame2, bool? useGame3, bool? useGame4, bool threeOutOf4)
    {
        // A game is checked when it has a recorded score (non-null) — used as default
        // when UseGame flags have never been explicitly saved.
        bool g1Checked = game1.HasValue;
        bool g2Checked = game2.HasValue;
        bool g3Checked = game3.HasValue;
        bool g4Checked = game4.HasValue;

        // 3-of-4: uncheck the lowest-scoring game when all 4 are present
        // Only auto-apply when the flags have never been explicitly saved
        bool useGameNeverSaved = useGame1 == null && useGame2 == null
                              && useGame3 == null && useGame4 == null;
        if (threeOutOf4 && useGameNeverSaved)
        {
            var validScores = new[]
            {
                (Score: game1, Game: 1),
                (Score: game2, Game: 2),
                (Score: game3, Game: 3),
                (Score: game4, Game: 4)
            }.Where(x => x.Score.HasValue).ToList();

            if (validScores.Count == 4)
            {
                int lowestGame = validScores.MinBy(x => x.Score!.Value).Game;
                if (lowestGame == 1) g1Checked = false;
                else if (lowestGame == 2) g2Checked = false;
                else if (lowestGame == 3) g3Checked = false;
                else if (lowestGame == 4) g4Checked = false;
            }
        }

        // Restore explicitly saved use-game flags (overrides defaults and 3-of-4 auto logic)
        if (useGame1.HasValue) g1Checked = useGame1.Value;
        if (useGame2.HasValue) g2Checked = useGame2.Value;
        if (useGame3.HasValue) g3Checked = useGame3.Value;
        if (useGame4.HasValue) g4Checked = useGame4.Value;

        return new UseGameFlags(g1Checked, g2Checked, g3Checked, g4Checked);
    }

    public BonusPreviewResult ComputeBonusPreview(int baseBonus, int memberPlacing, int nonCashingStreak,
        int currentEntryCount, decimal memberMoneyWon)
    {
        // Only a bowler who was paid place money cashes. Finishing inside the
        // (entries - comps) / 5 line without being paid no longer costs pins. 2-day
        // championships store the first place of each group, which is used here the same way.
        bool isCashing = memberPlacing > 0 && memberMoneyWon > 0;
        if (isCashing)
        {
            int deducted = TournamentCalculations.DeductFromBonusPins(memberPlacing, baseBonus);
            return new BonusPreviewResult(deducted, true, 0);
        }

        int pinsEarned = PinsEarnedForNonCashingEntries(nonCashingStreak, currentEntryCount);
        int displayBonus = TournamentCalculations.ValidateBonusPins(baseBonus + pinsEarned);
        return new BonusPreviewResult(displayBonus, false, pinsEarned);
    }

    // Every this-many non-cashing entries in a row earns one bonus pin
    private const int NonCashingEntriesPerPin = 3;

    /// <summary>
    /// Pins earned when a bowler does not cash: +1 for every 3rd non-cashing entry in a
    /// row, counted from their last cash (or their first entry). The pin is earned on the
    /// 3rd entry and used from the next tournament. Several entries in one tournament
    /// each count, so a bowler two entries into a streak who bowls four more earns 2.
    /// </summary>
    /// <param name="nonCashingStreak">Non-cashing entries in a row before this tournament</param>
    /// <param name="currentEntryCount">The bowler's entries in this tournament</param>
    public static int PinsEarnedForNonCashingEntries(int nonCashingStreak, int currentEntryCount)
    {
        int before = Math.Max(nonCashingStreak, 0);
        int after = before + Math.Max(currentEntryCount, 0);
        return after / NonCashingEntriesPerPin - before / NonCashingEntriesPerPin;
    }

    /// <summary>
    /// Counts the non-cashing entries in a row, newest first, up to the most recent entry
    /// that was paid place money.
    /// </summary>
    /// <param name="moneyWonNewestFirst">Place money for each earlier entry, newest first</param>
    public static int CountNonCashingStreak(IEnumerable<decimal?> moneyWonNewestFirst)
    {
        int streak = 0;
        foreach (decimal? moneyWon in moneyWonNewestFirst)
        {
            if (moneyWon > 0) break;
            streak++;
        }
        return streak;
    }

    public int ResolveDisplayHandicap(int? memberHandicap, int storedHandicap, int adjustedAvg, bool isFinalized)
    {
        return TournamentCalculations.ResolveEntryHandicap(memberHandicap, storedHandicap, adjustedAvg, isFinalized);
    }

    public int ComputeEntryTotalScore(int? game1, int? game2, int? game3, int? game4, int handicap, int bonus, bool threeOutOf4)
    {
        if (threeOutOf4)
        {
            List<int> scores = new[] { game1, game2, game3, game4 }
                .Where(g => g.HasValue).Select(g => g.Value).ToList();
            if (scores.Count == 4)
                scores.Remove(scores.Min());
            return scores.Sum() + (scores.Count * (handicap + bonus));
        }

        int validGames = (game1.HasValue ? 1 : 0) + (game2.HasValue ? 1 : 0)
                       + (game3.HasValue ? 1 : 0) + (game4.HasValue ? 1 : 0);
        int scratch    = (game1 ?? 0) + (game2 ?? 0) + (game3 ?? 0) + (game4 ?? 0);
        return scratch + (validGames * (handicap + bonus));
    }

    public int[] AssignTeamPlaces(IReadOnlyList<int> combinedTotalsDescending)
    {
        int[] places = new int[combinedTotalsDescending.Count];
        if (places.Length == 0) return places;

        places[0] = 1;
        for (int i = 1; i < places.Length; i++)
            places[i] = combinedTotalsDescending[i] == combinedTotalsDescending[i - 1]
                ? places[i - 1]
                : i + 1;
        return places;
    }

    /// <summary>
    /// New bonus for a doubles bowler: a cashing team loses pins at half rate
    /// (<see cref="ComputeHalfRateBonus"/>); otherwise the bowler earns +1 for every 3rd
    /// non-cashing entry in a row, the same as singles.
    /// </summary>
    public static int ComputeDoublesBonus(int baseBonus, int place, bool isCashing,
        int nonCashingStreak, int currentEntryCount)
    {
        if (isCashing) return ComputeHalfRateBonus(baseBonus, place, true);
        int pinsEarned = PinsEarnedForNonCashingEntries(nonCashingStreak, currentEntryCount);
        return TournamentCalculations.ValidateBonusPins(baseBonus + pinsEarned);
    }

    /// <summary>
    /// Applies the 9-Tap half-rate bonus rule for doubles tournaments.
    /// Cashers lose half as many bonus pins (magnitude rounded up so the bowler
    /// retains more pins). Non-cashers keep their base bonus unchanged.
    /// </summary>
    public static int ComputeHalfRateBonus(int baseBonus, int place, bool isCashing)
    {
        if (!isCashing) return baseBonus;
        int normalResult = TournamentCalculations.DeductFromBonusPins(place, baseBonus);
        int delta        = normalResult - baseBonus; // negative for cashers
        // Round the magnitude up so the deduction is slightly larger (bowler loses
        // slightly more than a pure half, which is the standard rounding convention).
        int halfDelta = delta >= 0
            ? (int)Math.Ceiling(delta / 2.0)
            : -(int)Math.Ceiling(-delta / 2.0);
        return baseBonus + halfDelta;
    }
}
