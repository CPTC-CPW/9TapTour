using Microsoft.EntityFrameworkCore;
using NineTapTour.Core.Calculations;
using NineTapTour.Core.Data;
using NineTapTour.Core.Entities;
using System;
using System.Linq;

namespace NineTapTour.Core.Services;

/// <summary>
/// What a removed tournament entry held about the member: the values it was bowled with.
/// Captured before the entry is deleted.
/// </summary>
public sealed record RemovedEntry(
    int MemberNumber, int TournamentId, DateTime TournamentDate, bool IsFinalized,
    int? Handicap, int? Bonus, int? StartingAverage);

/// <summary>
/// What happened to the member record after an entry was removed.
/// </summary>
public enum MemberRestoreOutcome
{
    /// <summary>The entry was never finalized, so the member record was never advanced.</summary>
    NotFinalized,

    /// <summary>The member still has entries in this tournament, so nothing changes yet.</summary>
    OtherEntriesRemain,

    /// <summary>A later tournament has been finalized for the member; their record reflects it.</summary>
    LaterTournamentFinalized,

    /// <summary>The average, handicap and bonus were put back to their values going into the tournament.</summary>
    Restored,

    /// <summary>The member could not be found.</summary>
    MemberNotFound,
}

public interface IEntryRemovalService
{
    /// <summary>
    /// After a tournament entry is deleted, puts the member's average, handicap and bonus
    /// back to what they were going into that tournament, when that tournament is the
    /// member's latest finalized one and they have no other entries left in it.
    /// </summary>
    MemberRestoreOutcome RestoreMemberAfterRemoval(RemovedEntry removed);
}

public class EntryRemovalService : IEntryRemovalService
{
    private readonly IDbContextFactory<NineTapDb> dbFactory;

    public EntryRemovalService(IDbContextFactory<NineTapDb> dbFactory)
    {
        this.dbFactory = dbFactory;
    }

    public MemberRestoreOutcome RestoreMemberAfterRemoval(RemovedEntry removed)
    {
        // An open tournament has not touched the member record, so the values the director
        // saved on the member form stay as they are
        if (!removed.IsFinalized)
        {
            return MemberRestoreOutcome.NotFinalized;
        }

        using NineTapDb db = dbFactory.CreateDbContext();

        bool otherEntriesRemain = db.Participants.Any(p =>
            p.Member.Number == removed.MemberNumber && p.Tournament.Id == removed.TournamentId);
        if (otherEntriesRemain)
        {
            return MemberRestoreOutcome.OtherEntriesRemain;
        }

        // When a later tournament has been finalized, the member record already carries
        // that tournament's results, so it is left alone
        bool laterTournamentFinalized = db.Participants.Any(p =>
            p.Member.Number == removed.MemberNumber
            && p.Game.IsFinalized
            && (p.Tournament.Date > removed.TournamentDate
                || (p.Tournament.Date == removed.TournamentDate && p.Tournament.Id > removed.TournamentId)));
        if (laterTournamentFinalized)
        {
            return MemberRestoreOutcome.LaterTournamentFinalized;
        }

        Member? member = db.Members.FirstOrDefault(m => m.Number == removed.MemberNumber);
        if (member == null)
        {
            return MemberRestoreOutcome.MemberNotFound;
        }

        // The entry saved the member's values going into the tournament, including any
        // change made on the member form while it was open. Entries finalized before
        // StartingAverage existed fall back to the average set at the previous tournament.
        int? average = removed.StartingAverage ?? PreviousAdjustedAverage(db, removed.MemberNumber);
        if (average.HasValue)
        {
            member.Average = average;
        }

        if (removed.Handicap.HasValue)
        {
            member.Handicap = removed.Handicap;
        }
        else if (average.HasValue)
        {
            member.Handicap = TournamentCalculations.CalculateHandicapPins(average.Value);
        }

        if (removed.Bonus.HasValue)
        {
            member.Bonus = TournamentCalculations.ValidateBonusPins(removed.Bonus.Value);
        }

        db.SaveChanges();
        return MemberRestoreOutcome.Restored;
    }

    /// <summary>
    /// The average the director set when finalizing the member's latest remaining tournament.
    /// </summary>
    private static int? PreviousAdjustedAverage(NineTapDb db, int memberNumber)
    {
        return db.Participants
            .Where(p => p.Member.Number == memberNumber && p.Game.IsFinalized && p.Game.AdjustedAvg > 0)
            .OrderByDescending(p => p.Tournament.Date)
            .ThenByDescending(p => p.Game.Id)
            .Select(p => (int?)p.Game.AdjustedAvg)
            .FirstOrDefault();
    }
}
