using System;
using System.Collections.Generic;

namespace NineTapTour.Core.QueryPlayground;

/// <summary>
/// Ready-made reports the director can run as-is or change.
/// </summary>
public static class PlaygroundExamples
{
    public static IReadOnlyList<PlaygroundQuery> All { get; } = Build();

    private static List<PlaygroundQuery> Build()
    {
        string thisYear = DateTime.Today.Year.ToString();

        return
        [
            new()
            {
                Name = "Top money winners this year",
                Source = PlaygroundSources.EntriesName,
                Filters = [new() { Field = nameof(EntryRow.Year), Operator = PlaygroundOperator.Is, Value = thisYear }],
                GroupBy = [nameof(EntryRow.MemberNumber), nameof(EntryRow.FirstName), nameof(EntryRow.LastName)],
                Totals =
                [
                    new() { Function = PlaygroundTotalFunction.Sum, Field = nameof(EntryRow.MoneyWon) },
                    new() { Function = PlaygroundTotalFunction.Count },
                ],
                SortBy = "Total Money Won",
                SortDescending = true,
                Top = 25,
            },
            new()
            {
                Name = "Average per game by bowler this year",
                Source = PlaygroundSources.EntriesName,
                Filters = [new() { Field = nameof(EntryRow.Year), Operator = PlaygroundOperator.Is, Value = thisYear }],
                GroupBy = [nameof(EntryRow.MemberNumber), nameof(EntryRow.FirstName), nameof(EntryRow.LastName)],
                Totals =
                [
                    new() { Function = PlaygroundTotalFunction.AveragePerGame },
                    new() { Function = PlaygroundTotalFunction.Sum, Field = nameof(EntryRow.GamesBowled) },
                ],
                SortBy = "Average per game",
                SortDescending = true,
            },
            new()
            {
                Name = "Entries and payouts by tournament",
                Source = PlaygroundSources.TournamentsName,
                Columns =
                [
                    nameof(TournamentRow.Date), nameof(TournamentRow.Location), nameof(TournamentRow.Entries),
                    nameof(TournamentRow.Bowlers), nameof(TournamentRow.MoneyWon), nameof(TournamentRow.SidePots)
                ],
                Filters = [new() { Field = nameof(TournamentRow.IsImported), Operator = PlaygroundOperator.Is, Value = "No" }],
                SortBy = nameof(TournamentRow.Date),
                SortDescending = true,
            },
            new()
            {
                Name = "High games of 280 or more",
                Source = PlaygroundSources.EntriesName,
                Columns =
                [
                    nameof(EntryRow.TournamentDate), nameof(EntryRow.MemberNumber), nameof(EntryRow.FirstName),
                    nameof(EntryRow.LastName), nameof(EntryRow.Game1), nameof(EntryRow.Game2), nameof(EntryRow.Game3), nameof(EntryRow.Game4)
                ],
                // Conditions all have to match, so this shows high first games; change Game 1 to another game to look there
                Filters = [new() { Field = nameof(EntryRow.Game1), Operator = PlaygroundOperator.IsAtLeast, Value = "280" }],
                SortBy = nameof(EntryRow.TournamentDate),
                SortDescending = true,
            },
            new()
            {
                Name = "Active members by city",
                Source = PlaygroundSources.MembersName,
                Filters = [new() { Field = nameof(MemberRow.IsActive), Operator = PlaygroundOperator.Is, Value = "Yes" }],
                GroupBy = [nameof(MemberRow.City)],
                Totals = [new() { Function = PlaygroundTotalFunction.Count }],
                SortBy = "Number of rows",
                SortDescending = true,
            },
            new()
            {
                Name = "Members who have not bowled in a year",
                Source = PlaygroundSources.MembersName,
                Columns =
                [
                    nameof(MemberRow.MemberNumber), nameof(MemberRow.FirstName), nameof(MemberRow.LastName),
                    nameof(MemberRow.PrimaryPhone), nameof(MemberRow.LastBowled), nameof(MemberRow.Average)
                ],
                Filters =
                [
                    new() { Field = nameof(MemberRow.IsActive), Operator = PlaygroundOperator.Is, Value = "Yes" },
                    new() { Field = nameof(MemberRow.LastBowled), Operator = PlaygroundOperator.IsLessThan, Value = DateTime.Today.AddYears(-1).ToShortDateString() },
                ],
                SortBy = nameof(MemberRow.LastBowled),
            },
        ];
    }
}
