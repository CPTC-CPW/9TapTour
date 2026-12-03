using Microsoft.EntityFrameworkCore;
using NineTapTour.Core.Data;
using NineTapTour.Core.Entities;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace NineTapTour.Core.QueryPlayground;

/// <summary>
/// Runs the director's ad-hoc reports against the database, read-only.
/// </summary>
public interface IQueryPlaygroundService
{
    PlaygroundResult Run(PlaygroundQuery query);

    /// <summary>
    /// Ready-made reports to start from.
    /// </summary>
    IReadOnlyList<PlaygroundQuery> Examples { get; }

    /// <summary>
    /// Reports the director has saved, by name.
    /// </summary>
    List<PlaygroundQuery> LoadSaved();

    /// <summary>
    /// Saves a report under its name, replacing one with the same name.
    /// </summary>
    void Save(PlaygroundQuery query);

    void DeleteSaved(string name);
}

public class QueryPlaygroundService : IQueryPlaygroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly IDbContextFactory<NineTapDb> dbFactory;
    private readonly string savedQueriesPath;

    public QueryPlaygroundService(IDbContextFactory<NineTapDb> dbFactory)
        : this(dbFactory, Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NineTapTour", "saved-reports.json"))
    {
    }

    public QueryPlaygroundService(IDbContextFactory<NineTapDb> dbFactory, string savedQueriesPath)
    {
        this.dbFactory = dbFactory;
        this.savedQueriesPath = savedQueriesPath;
    }

    public IReadOnlyList<PlaygroundQuery> Examples => PlaygroundExamples.All;

    public PlaygroundResult Run(PlaygroundQuery query)
    {
        PlaygroundSource? source = PlaygroundSources.Find(query.Source);
        if (source == null)
        {
            return PlaygroundResult.Fail("Pick what to report on: tournament entries, members or tournaments.");
        }

        using NineTapDb db = dbFactory.CreateDbContext();
        return source.Name switch
        {
            PlaygroundSources.EntriesName => PlaygroundEngine.Run(Entries(db), source, query),
            PlaygroundSources.MembersName => PlaygroundEngine.Run(Members(db), source, query),
            _ => PlaygroundEngine.Run(Tournaments(db), source, query),
        };
    }

    private static IQueryable<EntryRow> Entries(NineTapDb db) =>
        db.Participants.AsNoTracking().Select(p => new EntryRow
        {
            TournamentDate = p.Tournament.Date,
            Year = p.Tournament.Date.Year,
            Location = p.Tournament.Location,
            Event = p.Tournament.Event,
            IsDoubles = p.Tournament.Doubles,
            IsThreeOutOfFour = p.Tournament.ThreeOutOf4,
            IsImported = p.Tournament.IsImported,
            IsFinalized = p.Game.IsFinalized,
            MemberNumber = p.Member.Number,
            FirstName = p.Member.FirstName,
            LastName = p.Member.LastName,
            Gender = p.Member.Gender == MemberGenders.Female ? "Female" : "Male",
            IsSenior = p.Member.IsSenior,
            IsActive = p.Member.IsActive,
            Squad = p.Squad,
            Game1 = p.Game.Game1,
            Game2 = p.Game.Game2,
            Game3 = p.Game.Game3,
            Game4 = p.Game.Game4,
            // Same rule as Game.ScratchTotal / Game.GamesPlayed: a game counts unless it was unticked
            ScratchPins = ((p.Game.UseGame1 ?? true) && p.Game.Game1 != null ? p.Game.Game1.Value : 0)
                        + ((p.Game.UseGame2 ?? true) && p.Game.Game2 != null ? p.Game.Game2.Value : 0)
                        + ((p.Game.UseGame3 ?? true) && p.Game.Game3 != null ? p.Game.Game3.Value : 0)
                        + ((p.Game.UseGame4 ?? true) && p.Game.Game4 != null ? p.Game.Game4.Value : 0),
            GamesBowled = ((p.Game.UseGame1 ?? true) && p.Game.Game1 != null ? 1 : 0)
                        + ((p.Game.UseGame2 ?? true) && p.Game.Game2 != null ? 1 : 0)
                        + ((p.Game.UseGame3 ?? true) && p.Game.Game3 != null ? 1 : 0)
                        + ((p.Game.UseGame4 ?? true) && p.Game.Game4 != null ? 1 : 0),
            Handicap = p.Game.Handicap,
            Bonus = p.Game.Bonus,
            HandicapTotal = p.Game.HandicapTotal,
            Place = p.Game.PlaceStanding,
            MoneyWon = p.Game.MoneyWon,
            SidePot = p.Game.SidePot,
            IsComp = p.Game.IsComp,
        });

    private static IQueryable<MemberRow> Members(NineTapDb db) =>
        db.Members.AsNoTracking().Select(m => new MemberRow
        {
            MemberNumber = m.Number,
            FirstName = m.FirstName,
            LastName = m.LastName,
            IsActive = m.IsActive,
            Gender = m.Gender == MemberGenders.Female ? "Female" : "Male",
            IsSenior = m.IsSenior,
            IsLifetimeMember = m.IsLifetimeMember,
            DateOfBirth = m.DateOfBirth,
            City = m.City,
            State = m.State,
            PostalCode = m.PostalCode,
            Email = m.Email,
            PrimaryPhone = m.PrimaryPhone,
            Average = m.Average,
            Handicap = m.Handicap,
            Bonus = m.Bonus,
            JoinDate = m.JoinDate,
            LastBowled = m.LastBowled,
            LastPayment = m.LastPayment,
            MoneyEarned = m.MoneyEarned,
            Referrals = m.Referrals,
        });

    private static IQueryable<TournamentRow> Tournaments(NineTapDb db) =>
        db.Tournaments.AsNoTracking().Select(t => new TournamentRow
        {
            Date = t.Date,
            Year = t.Date.Year,
            Location = t.Location,
            Event = t.Event,
            Squads = t.Squads,
            IsDoubles = t.Doubles,
            IsThreeOutOfFour = t.ThreeOutOf4,
            IsThreeGames = t.IsOnlyThreeGames,
            IsTwoDay = t.IsTwoDay,
            IsFinalized = t.IsTournamentFinalized,
            IsImported = t.IsImported,
            Entries = db.Participants.Count(p => p.Tournament.Id == t.Id),
            Bowlers = db.Participants.Where(p => p.Tournament.Id == t.Id).Select(p => p.Member.Id).Distinct().Count(),
            MoneyWon = db.Participants.Where(p => p.Tournament.Id == t.Id).Sum(p => p.Game.MoneyWon ?? 0),
            SidePots = db.Participants.Where(p => p.Tournament.Id == t.Id).Sum(p => p.Game.SidePot ?? 0),
        });

    public List<PlaygroundQuery> LoadSaved()
    {
        if (!File.Exists(savedQueriesPath))
        {
            return [];
        }
        try
        {
            return JsonSerializer.Deserialize<List<PlaygroundQuery>>(File.ReadAllText(savedQueriesPath), JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            // A damaged file should not stop the screen from opening
            return [];
        }
    }

    public void Save(PlaygroundQuery query)
    {
        if (string.IsNullOrWhiteSpace(query.Name))
        {
            throw new ArgumentException("A saved report needs a name.", nameof(query));
        }
        List<PlaygroundQuery> saved = LoadSaved();
        saved.RemoveAll(q => string.Equals(q.Name, query.Name, StringComparison.OrdinalIgnoreCase));
        saved.Add(query);
        WriteSaved(saved);
    }

    public void DeleteSaved(string name)
    {
        List<PlaygroundQuery> saved = LoadSaved();
        if (saved.RemoveAll(q => string.Equals(q.Name, name, StringComparison.OrdinalIgnoreCase)) > 0)
        {
            WriteSaved(saved);
        }
    }

    private void WriteSaved(List<PlaygroundQuery> saved)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(savedQueriesPath)!);
        File.WriteAllText(savedQueriesPath, JsonSerializer.Serialize(saved.OrderBy(q => q.Name).ToList(), JsonOptions));
    }
}
