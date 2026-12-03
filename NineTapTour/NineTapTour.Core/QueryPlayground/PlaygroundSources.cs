using System;
using System.Collections.Generic;
using System.Linq;

namespace NineTapTour.Core.QueryPlayground;

/// <summary>
/// One bowler's entry in one tournament (a row per squad entered).
/// </summary>
public sealed class EntryRow
{
    public DateTime TournamentDate { get; set; }
    public int Year { get; set; }
    public string? Location { get; set; }
    public string? Event { get; set; }
    public bool IsDoubles { get; set; }
    public bool IsThreeOutOfFour { get; set; }
    public bool IsImported { get; set; }
    public bool IsFinalized { get; set; }
    public int MemberNumber { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Gender { get; set; }
    public bool IsSenior { get; set; }
    public bool IsActive { get; set; }
    public int Squad { get; set; }
    public int? Game1 { get; set; }
    public int? Game2 { get; set; }
    public int? Game3 { get; set; }
    public int? Game4 { get; set; }
    public int ScratchPins { get; set; }
    public int GamesBowled { get; set; }
    public int? Handicap { get; set; }
    public int? Bonus { get; set; }
    public int HandicapTotal { get; set; }
    public int? Place { get; set; }
    public decimal? MoneyWon { get; set; }
    public decimal? SidePot { get; set; }
    public bool IsComp { get; set; }
}

/// <summary>
/// One member. Social security numbers are deliberately not available.
/// </summary>
public sealed class MemberRow
{
    public int MemberNumber { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public bool IsActive { get; set; }
    public string? Gender { get; set; }
    public bool IsSenior { get; set; }
    public bool IsLifetimeMember { get; set; }
    public DateTime? DateOfBirth { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? PostalCode { get; set; }
    public string? Email { get; set; }
    public string? PrimaryPhone { get; set; }
    public int? Average { get; set; }
    public int? Handicap { get; set; }
    public int Bonus { get; set; }
    public DateTime? JoinDate { get; set; }
    public DateTime? LastBowled { get; set; }
    public DateTime? LastPayment { get; set; }
    public decimal MoneyEarned { get; set; }
    public int? Referrals { get; set; }
}

/// <summary>
/// One tournament, with its entry count and prize money.
/// </summary>
public sealed class TournamentRow
{
    public DateTime Date { get; set; }
    public int Year { get; set; }
    public string? Location { get; set; }
    public string? Event { get; set; }
    public int Squads { get; set; }
    public bool IsDoubles { get; set; }
    public bool IsThreeOutOfFour { get; set; }
    public bool IsThreeGames { get; set; }
    public bool IsTwoDay { get; set; }
    public bool IsFinalized { get; set; }
    public bool IsImported { get; set; }
    public int Entries { get; set; }
    public int Bowlers { get; set; }
    public decimal MoneyWon { get; set; }
    public decimal SidePots { get; set; }
}

/// <summary>
/// The data sets the query playground offers, with director-friendly column names.
/// </summary>
public static class PlaygroundSources
{
    public const string EntriesName = "Tournament Entries";
    public const string MembersName = "Members";
    public const string TournamentsName = "Tournaments";

    private static PlaygroundField Text(string key, string label) => new(key, label, PlaygroundFieldType.Text);
    private static PlaygroundField Number(string key, string label) => new(key, label, PlaygroundFieldType.Number);
    private static PlaygroundField Money(string key, string label) => new(key, label, PlaygroundFieldType.Money);
    private static PlaygroundField Date(string key, string label) => new(key, label, PlaygroundFieldType.Date);
    private static PlaygroundField YesNo(string key, string label) => new(key, label, PlaygroundFieldType.YesNo);

    public static PlaygroundSource Entries { get; } = new(EntriesName,
        "One row for each bowler's entry in a tournament: scores, place and money won.",
        [
            Date(nameof(EntryRow.TournamentDate), "Tournament Date"),
            Number(nameof(EntryRow.Year), "Year"),
            Text(nameof(EntryRow.Location), "Location"),
            Text(nameof(EntryRow.Event), "Event"),
            YesNo(nameof(EntryRow.IsDoubles), "Doubles"),
            YesNo(nameof(EntryRow.IsThreeOutOfFour), "3 of 4"),
            YesNo(nameof(EntryRow.IsImported), "Imported History"),
            YesNo(nameof(EntryRow.IsFinalized), "Finalized"),
            Number(nameof(EntryRow.MemberNumber), "Member #"),
            Text(nameof(EntryRow.FirstName), "First Name"),
            Text(nameof(EntryRow.LastName), "Last Name"),
            Text(nameof(EntryRow.Gender), "Gender"),
            YesNo(nameof(EntryRow.IsSenior), "Senior"),
            YesNo(nameof(EntryRow.IsActive), "Active Member"),
            Number(nameof(EntryRow.Squad), "Squad"),
            Number(nameof(EntryRow.Game1), "Game 1"),
            Number(nameof(EntryRow.Game2), "Game 2"),
            Number(nameof(EntryRow.Game3), "Game 3"),
            Number(nameof(EntryRow.Game4), "Game 4"),
            Number(nameof(EntryRow.ScratchPins), "Scratch Pins"),
            Number(nameof(EntryRow.GamesBowled), "Games Bowled"),
            Number(nameof(EntryRow.Handicap), "Handicap"),
            Number(nameof(EntryRow.Bonus), "Bonus Pins"),
            Number(nameof(EntryRow.HandicapTotal), "Handicap Total"),
            Number(nameof(EntryRow.Place), "Place"),
            Money(nameof(EntryRow.MoneyWon), "Money Won"),
            Money(nameof(EntryRow.SidePot), "Side Pot"),
            YesNo(nameof(EntryRow.IsComp), "Comp Entry"),
        ]);

    public static PlaygroundSource Members { get; } = new(MembersName,
        "One row for each member, with their current average, handicap and bonus.",
        [
            Number(nameof(MemberRow.MemberNumber), "Member #"),
            Text(nameof(MemberRow.FirstName), "First Name"),
            Text(nameof(MemberRow.LastName), "Last Name"),
            YesNo(nameof(MemberRow.IsActive), "Active"),
            Text(nameof(MemberRow.Gender), "Gender"),
            YesNo(nameof(MemberRow.IsSenior), "Senior"),
            YesNo(nameof(MemberRow.IsLifetimeMember), "Lifetime Member"),
            Date(nameof(MemberRow.DateOfBirth), "Date of Birth"),
            Text(nameof(MemberRow.City), "City"),
            Text(nameof(MemberRow.State), "State"),
            Text(nameof(MemberRow.PostalCode), "Zip"),
            Text(nameof(MemberRow.Email), "Email"),
            Text(nameof(MemberRow.PrimaryPhone), "Phone"),
            Number(nameof(MemberRow.Average), "Average"),
            Number(nameof(MemberRow.Handicap), "Handicap"),
            Number(nameof(MemberRow.Bonus), "Bonus Pins"),
            Date(nameof(MemberRow.JoinDate), "Join Date"),
            Date(nameof(MemberRow.LastBowled), "Last Bowled"),
            Date(nameof(MemberRow.LastPayment), "Last Payment"),
            Money(nameof(MemberRow.MoneyEarned), "Money Earned"),
            Number(nameof(MemberRow.Referrals), "Referrals"),
        ]);

    public static PlaygroundSource Tournaments { get; } = new(TournamentsName,
        "One row for each tournament, with how many entered and how much was paid out.",
        [
            Date(nameof(TournamentRow.Date), "Date"),
            Number(nameof(TournamentRow.Year), "Year"),
            Text(nameof(TournamentRow.Location), "Location"),
            Text(nameof(TournamentRow.Event), "Event"),
            Number(nameof(TournamentRow.Squads), "Squads"),
            YesNo(nameof(TournamentRow.IsDoubles), "Doubles"),
            YesNo(nameof(TournamentRow.IsThreeOutOfFour), "3 of 4"),
            YesNo(nameof(TournamentRow.IsThreeGames), "3 Games Only"),
            YesNo(nameof(TournamentRow.IsTwoDay), "2-Day"),
            YesNo(nameof(TournamentRow.IsFinalized), "Finalized"),
            YesNo(nameof(TournamentRow.IsImported), "Imported History"),
            Number(nameof(TournamentRow.Entries), "Entries"),
            Number(nameof(TournamentRow.Bowlers), "Bowlers"),
            Money(nameof(TournamentRow.MoneyWon), "Money Paid"),
            Money(nameof(TournamentRow.SidePots), "Side Pots Paid"),
        ]);

    public static IReadOnlyList<PlaygroundSource> All { get; } = [Entries, Members, Tournaments];

    public static PlaygroundSource? Find(string? name) =>
        All.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
}
