#nullable disable
using Microsoft.EntityFrameworkCore;
using NineTapTour.Core.Data;
using NineTapTour.Core.Entities;
using NineTapTour.Core.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NineTapTour.Core.Repositories;

public class ReportsRepository : IReportsRepository
{
    private readonly IDbContextFactory<NineTapDb> dbFactory;

    public ReportsRepository(IDbContextFactory<NineTapDb> dbFactory)
    {
        this.dbFactory = dbFactory;
    }

    /// <summary>
    /// Returns all finalized tournament entries flattened for report calculations,
    /// optionally filtered by tournament year range and/or a single member.
    /// </summary>
    /// <param name="startYear">Earliest tournament year to include, or null for no lower bound</param>
    /// <param name="endYear">Latest tournament year to include, or null for no upper bound</param>
    /// <param name="memberNumber">If set, only entries for this member number are returned</param>
    /// <param name="includeImported">When false, tournaments created by the legacy history import are excluded</param>
    public List<ReportGameEntry> GetReportEntries(int? startYear, int? endYear, int? memberNumber = null, bool includeImported = true)
    {
        using var db = dbFactory.CreateDbContext();

        var query = db.Games.AsNoTracking()
            .Include(g => g.Participant)
                .ThenInclude(p => p.Member)
            .Include(g => g.Participant.Tournament)
            .Where(g => g.IsFinalized
                     && g.Participant != null
                     && g.Participant.Member != null
                     && g.Participant.Tournament != null);

        if (startYear.HasValue)
        {
            query = query.Where(g => g.Participant.Tournament.Date.Year >= startYear.Value);
        }
        if (endYear.HasValue)
        {
            query = query.Where(g => g.Participant.Tournament.Date.Year <= endYear.Value);
        }
        if (memberNumber.HasValue)
        {
            query = query.Where(g => g.Participant.Member.Number == memberNumber.Value);
        }
        if (!includeImported)
        {
            query = query.Where(g => !g.Participant.Tournament.IsImported);
        }

        var games = query.ToList();

        return games.Select(g => new ReportGameEntry
        {
            MemberNumber = g.Participant.Member.Number,
            FirstName = g.Participant.Member.FirstName,
            LastName = g.Participant.Member.LastName,
            TournamentId = g.Participant.Tournament.Id,
            TournamentDate = g.Participant.Tournament.Date,
            Location = g.Participant.Tournament.Location,
            Event = g.Participant.Tournament.Event,
            GameScores = GetUsedGameScores(g),
            ScratchSeries = g.ScratchTotal,
            HandicapSeries = g.HandicapTotal,
            GamesPlayed = g.GamesPlayed,
            MoneyWon = g.MoneyWon ?? 0,
            SidePot = g.SidePot ?? 0,
            PlaceStanding = g.PlaceStanding
        }).ToList();
    }

    /// <summary>
    /// Returns cash not tied to a tournament entry (see <see cref="OtherEarning"/>),
    /// optionally filtered by year range and/or a single member. Rows with no date
    /// are only returned when no year range is given, since their year is unknown.
    /// </summary>
    /// <param name="includeImported">When false, rows created by the legacy history import are excluded</param>
    public List<OtherEarningEntry> GetOtherEarnings(int? startYear, int? endYear, int? memberNumber = null, bool includeImported = true)
    {
        using var db = dbFactory.CreateDbContext();

        IQueryable<OtherEarning> query = db.OtherEarnings.Where(o => o.Member != null);

        if (startYear.HasValue || endYear.HasValue)
        {
            query = query.Where(o => o.Date != null);
        }
        if (startYear.HasValue)
        {
            query = query.Where(o => o.Date.Value.Year >= startYear.Value);
        }
        if (endYear.HasValue)
        {
            query = query.Where(o => o.Date.Value.Year <= endYear.Value);
        }
        if (memberNumber.HasValue)
        {
            query = query.Where(o => o.Member.Number == memberNumber.Value);
        }
        if (!includeImported)
        {
            query = query.Where(o => !o.IsImported);
        }

        return query
            .Select(o => new OtherEarningEntry
            {
                MemberNumber = o.Member.Number,
                FirstName = o.Member.FirstName,
                LastName = o.Member.LastName,
                Amount = o.Amount,
                Date = o.Date
            })
            .ToList();
    }

    /// <summary>
    /// Returns the distinct years that have at least one tournament, newest first.
    /// Used to populate the year dropdowns on the reports form.
    /// </summary>
    public List<int> GetTournamentYears()
    {
        using var db = dbFactory.CreateDbContext();
        return db.Tournaments
            .Select(t => t.Date.Year)
            .Distinct()
            .OrderByDescending(y => y)
            .ToList();
    }

    /// <summary>
    /// Returns the date of each member's most recent tournament entry, keyed by
    /// member Id. Every tournament counts, finalized or not and including
    /// imported history, since any entry means the member bowled that day.
    /// </summary>
    public Dictionary<int, DateTime> GetLastEntryDates()
    {
        using var db = dbFactory.CreateDbContext();
        return db.Participants
            .Where(p => p.Member != null && p.Tournament != null)
            .Select(p => new { MemberId = p.Member.Id, p.Tournament.Date })
            .GroupBy(x => x.MemberId)
            .Select(g => new { MemberId = g.Key, LastDate = g.Max(x => x.Date) })
            .ToDictionary(x => x.MemberId, x => x.LastDate);
    }

    /// <summary>
    /// Returns the individual game scores that are marked as "used" (UseGameX = true).
    /// Null UseGame flags default to true, matching Game.ScratchTotal.
    /// </summary>
    private static List<int> GetUsedGameScores(Game g)
    {
        List<int> scores = [];

        if ((g.UseGame1 ?? true) && g.Game1.HasValue)
            scores.Add(g.Game1.Value);

        if ((g.UseGame2 ?? true) && g.Game2.HasValue)
            scores.Add(g.Game2.Value);

        if ((g.UseGame3 ?? true) && g.Game3.HasValue)
            scores.Add(g.Game3.Value);

        if ((g.UseGame4 ?? true) && g.Game4.HasValue)
            scores.Add(g.Game4.Value);

        return scores;
    }
}
