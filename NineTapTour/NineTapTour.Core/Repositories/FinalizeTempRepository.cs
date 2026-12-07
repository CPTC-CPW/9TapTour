#nullable disable
using Microsoft.EntityFrameworkCore;
using NineTapTour.Core.Data;
using NineTapTour.Core.Entities;
using NineTapTour.Core.Models;
using NineTapTour.Core.Services;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NineTapTour.Core.Repositories;

public class FinalizeTempRepository : IFinalizeTempRepository
{
    private readonly IDbContextFactory<NineTapDb> dbFactory;

    public FinalizeTempRepository(IDbContextFactory<NineTapDb> dbFactory)
    {
        this.dbFactory = dbFactory;
    }

    /// <summary>
    /// Calculates league average for given member based off last 30 games
    /// or total games played if less than 30.
    /// </summary>
    public double Get30GameAverage(Member mem)
    {
        // Represents the number of past games for the player
        int howManyGames = 30;
        using(var db = dbFactory.CreateDbContext())
        {
            var getGames = (from p in db.Participants
                       join m in db.Members on p.Member.Id equals m.Id
                       join g in db.Games on p.Game.Id equals g.Id
                       join t in db.Tournaments on p.Tournament.Id equals t.Id
                       where mem.Id == m.Id
                       orderby t.Date descending
                       select new { g.Game1, g.Game2, g.Game3, g.Game4, g.UseGame1, g.UseGame2, g.UseGame3, g.UseGame4 })
                          .Take(howManyGames).ToList();

            List<double> allAverages = [];
            foreach (var avg in getGames)
            {
                allAverages.Add(Convert.ToDouble(avg.Game1 + avg.Game2 + avg.Game3 + avg.Game4) /
                    LeagueAverageHelper(avg.UseGame1, avg.UseGame2, avg.UseGame3, avg.UseGame4));
            }

            return allAverages.Sum() / allAverages.Count;
        }
    }

    /// <summary>
    /// This is a helper method for <see cref="Get30GameAverage(Member)"/>
    /// that takes the useGames from the database to see if they are true or null.
    /// We are saying that null is true, because they are optional booleans in the database.
    /// (Assuming that during the import process these are not being updated)
    /// </summary>
    /// <param name="g1">UseGame1 From GameDB</param>
    /// <param name="g2">UseGame2 From GameDB</param>
    /// <param name="g3">UseGame3 From GameDB</param>
    /// <param name="g4">UseGame4 From GameDB</param>
    public int LeagueAverageHelper(bool? g1, bool? g2,
        bool? g3, bool? g4)
    {
        // Total games played (Max: 4)
        int totalGamesPlayed = 0;
        if (g1 == null || g1.Value)
        {
            totalGamesPlayed++;
        }

        if (g2 == null || g2.Value)
        {
            totalGamesPlayed++;
        }

        if (g3 == null || g3.Value)
        {
            totalGamesPlayed++;
        }

        if (g4 == null || g4.Value)
        {
            totalGamesPlayed++;
        }
        return totalGamesPlayed;
    }

    /// <summary>
    /// Returns the member's true average saved on each game at finalize: counted pins ÷
    /// counted games over their most recent 30 entries, rounded to 1 decimal. This
    /// tournament's entries count first, then earlier finalized entries newest first.
    /// Same rules as the Finalize grid's "30 Entry AVG" column.
    /// </summary>
    /// <param name="memberNumber">The member number NOT id</param>
    /// <param name="tournamentId">The id of the tournament being finalized</param>
    public double Get30GameAverage(int memberNumber, int tournamentId)
    {
        using var db = dbFactory.CreateDbContext();

        List<HistoryGameEntry> current = [.. db.Participants
            .Where(p => p.Member.Number == memberNumber && p.Tournament.Id == tournamentId)
            .Select(p => new HistoryGameEntry(p.Game.Game1, p.Game.Game2, p.Game.Game3, p.Game.Game4,
                p.Game.UseGame1, p.Game.UseGame2, p.Game.UseGame3, p.Game.UseGame4))];

        // Earlier entries by date (newest first), never by prize money. This tournament is
        // left out so re-finalizing it does not count its entries twice.
        // Only the entries the window can use are read: entries with no counted game are
        // skipped there without taking a place, so they are left out here and the rest is
        // cut to the places this tournament's entries leave open.
        int earlierLimit = Math.Max(FinalizeCalculationService.ThirtyEntryWindow - current.Count, 0);
        List<HistoryGameEntry> earlier = [.. db.Participants
            .Where(p => p.Member.Number == memberNumber && p.Tournament.Id != tournamentId && p.Game.IsFinalized)
            .Where(p => (p.Game.UseGame1 != false && p.Game.Game1 != null)
                     || (p.Game.UseGame2 != false && p.Game.Game2 != null)
                     || (p.Game.UseGame3 != false && p.Game.Game3 != null)
                     || (p.Game.UseGame4 != false && p.Game.Game4 != null))
            .OrderByDescending(p => p.Tournament.Date)
            .ThenByDescending(p => p.Game.Id)
            .Take(earlierLimit)
            .Select(p => new HistoryGameEntry(p.Game.Game1, p.Game.Game2, p.Game.Game3, p.Game.Game4,
                p.Game.UseGame1, p.Game.UseGame2, p.Game.UseGame3, p.Game.UseGame4))];

        (int currentScratch, int currentGames) = FinalizeCalculationService.SumThirtyEntryHistory(current, 0);
        (int earlierScratch, int earlierGames) = FinalizeCalculationService.SumThirtyEntryHistory(earlier, current.Count);
        return FinalizeCalculationService.ThirtyEntryAverage(earlierScratch, earlierGames, currentScratch, currentGames);
    }

    /// <summary>
    /// <see cref="Get30GameAverage(int, int)"/> for many members at once, in two queries
    /// instead of two per member. Same rules and same results.
    /// </summary>
    /// <param name="memberNumbers">The member numbers NOT ids</param>
    /// <param name="tournamentId">The id of the tournament being finalized</param>
    /// <returns>Each requested member number with its average</returns>
    public Dictionary<int, double> Get30GameAverages(IEnumerable<int> memberNumbers, int tournamentId)
    {
        List<int> numbers = [.. memberNumbers.Distinct()];
        using var db = dbFactory.CreateDbContext();

        ILookup<int, HistoryGameEntry> currentByMember = db.Participants
            .Where(p => numbers.Contains(p.Member.Number) && p.Tournament.Id == tournamentId)
            .Select(p => new
            {
                p.Member.Number,
                Entry = new HistoryGameEntry(p.Game.Game1, p.Game.Game2, p.Game.Game3, p.Game.Game4,
                    p.Game.UseGame1, p.Game.UseGame2, p.Game.UseGame3, p.Game.UseGame4)
            })
            .ToList()
            .ToLookup(x => x.Number, x => x.Entry);

        // Same filter and order as the single-member query; the lookup keeps that order per member.
        ILookup<int, HistoryGameEntry> earlierByMember = db.Participants
            .Where(p => numbers.Contains(p.Member.Number) && p.Tournament.Id != tournamentId && p.Game.IsFinalized)
            .Where(p => (p.Game.UseGame1 != false && p.Game.Game1 != null)
                     || (p.Game.UseGame2 != false && p.Game.Game2 != null)
                     || (p.Game.UseGame3 != false && p.Game.Game3 != null)
                     || (p.Game.UseGame4 != false && p.Game.Game4 != null))
            .OrderByDescending(p => p.Tournament.Date)
            .ThenByDescending(p => p.Game.Id)
            .Select(p => new
            {
                p.Member.Number,
                Entry = new HistoryGameEntry(p.Game.Game1, p.Game.Game2, p.Game.Game3, p.Game.Game4,
                    p.Game.UseGame1, p.Game.UseGame2, p.Game.UseGame3, p.Game.UseGame4)
            })
            .ToList()
            .ToLookup(x => x.Number, x => x.Entry);

        Dictionary<int, double> averages = [];
        foreach (int number in numbers)
        {
            List<HistoryGameEntry> current = [.. currentByMember[number]];
            (int currentScratch, int currentGames) = FinalizeCalculationService.SumThirtyEntryHistory(current, 0);
            (int earlierScratch, int earlierGames) = FinalizeCalculationService.SumThirtyEntryHistory(earlierByMember[number], current.Count);
            averages[number] = FinalizeCalculationService.ThirtyEntryAverage(earlierScratch, earlierGames, currentScratch, currentGames);
        }
        return averages;
    }

    /// <summary>
    /// [Phase 4 REFACTORED] Updates Game entity with finalization properties.
    /// FinalizeTemp writes are deprecated - only Games table is updated.
    /// </summary>
    public void AddFinalizeTemp(GameViewModel temp)
    {
        using(var db = dbFactory.CreateDbContext())
        {
            try
            {
                // Phase 4: Only update Games table, skip FinalizeTemp entirely
                Game game = db.Games.FirstOrDefault(g => g.Id == temp.GameId);
                if (game != null)
                {
                    // Phase 4: Removed game.TournamentID (redundant - stored in Participant)
                    // Update finalization properties on Game entity
                    game.LeagueAverage = temp.LeagueAverage;
                    game.AdjustedAvg = temp.AdjustedAvg;
                    game.KeepAdjustedAvg = temp.KeepAdjustedAvg;
                    game.HandicapTotal = temp.HandicapTotal;

                    // Update member handicap
                    var member = db.Members.FirstOrDefault(x => x.Id == temp.MemberId);
                    if (member != null)
                    {
                        member.Handicap = Core.Calculations.TournamentCalculations.CalculateHandicapPins(
                            Convert.ToInt16(Get30GameAverage(member))
                        );
                    }

                    db.SaveChanges();
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"Error updating game finalization data: {ex.Message}", ex);
            }
        }
    }

    /// <summary>
    /// Retrieves a single participant from a tournament based on given gameID.
    /// Return null if no participant is found
    /// </summary>
    public Participant GetParticipantByGameId (int gameID)
    {
        using var db = dbFactory.CreateDbContext();
        return (from par in db.Participants
               where par.Game.Id == gameID
               // No tracking prevents EF from monitoring changes. This means
               // that we will have to manually update/delete entities
               select par).Include(nameof(Member)).AsNoTracking().SingleOrDefault();
    }

    /// <summary>
    /// Deletes the Participant given from the database
    /// </summary>
    public void DeleteParticipant(Participant p)
    {
        using (var db = dbFactory.CreateDbContext())
        {
            db.Entry(p).State = EntityState.Deleted;
            db.SaveChanges();
        }
    }

    /// <summary>
    /// Gets the entry quantity for a member in a tournament (Phase 3: reads from Games only).
    /// </summary>
    /// <returns>the amount of enties in tournament by a member</returns>
    public int GetMembersGameEntryCount(int tourneyId, int memberNum)
    {
        using (var db = dbFactory.CreateDbContext())
        {
            // Phase 3: Read from Games via Participants join
            return (from p in db.Participants
                   join m in db.Members on p.Member.Id equals m.Id
                   join g in db.Games on p.Game.Id equals g.Id
                   where p.Tournament.Id == tourneyId && m.Number == memberNum
                   select g).Count();
        }
    }
}
