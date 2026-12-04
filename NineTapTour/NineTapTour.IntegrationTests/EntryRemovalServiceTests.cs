using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NineTapTour.Core.Data;
using NineTapTour.Core.Entities;
using NineTapTour.Core.Services;
using System;
using System.Linq;

namespace NineTapTour.IntegrationTests
{
    /// <summary>
    /// Removing a finalized entry puts the member's average, handicap and bonus back to the
    /// values they went into that tournament with.
    /// </summary>
    [TestClass]
    public class EntryRemovalServiceTests
    {
        private const int MemberNumber = 960;

        private int maxMemberId;
        private int maxTournamentId;
        private int maxGameId;
        private int maxParticipantId;

        [TestInitialize]
        public void RecordExistingIds()
        {
            using NineTapDb db = TestDatabase.DbFactory.CreateDbContext();
            maxMemberId = db.Members.Max(m => (int?)m.Id) ?? 0;
            maxTournamentId = db.Tournaments.Max(t => (int?)t.Id) ?? 0;
            maxGameId = db.Games.Max(g => (int?)g.Id) ?? 0;
            maxParticipantId = db.Participants.Max(p => (int?)p.Id) ?? 0;
        }

        [TestCleanup]
        public void DeleteTestRows()
        {
            using NineTapDb db = TestDatabase.DbFactory.CreateDbContext();
            db.Participants.Where(p => p.Id > maxParticipantId).ExecuteDelete();
            db.Games.Where(g => g.Id > maxGameId).ExecuteDelete();
            db.Tournaments.Where(t => t.Id > maxTournamentId).ExecuteDelete();
            db.Members.Where(m => m.Id > maxMemberId).ExecuteDelete();
        }

        [TestMethod]
        public void LatestTournamentRemoved_RestoresValuesGoingIntoIt()
        {
            // Tournament A: went in at 180 / 36 / 2, finalized to 190. Tournament B: went in
            // at 192 (edited on the member form during B) / 25 / 3, finalized to 195 / 22 / 0.
            AddMember(average: 195, handicap: 22, bonus: 0);
            AddEntry(new DateTime(2026, 1, 10), adjustedAvg: 190, handicap: 36, bonus: 2, startingAverage: 180);
            Tournament b = AddEntry(new DateTime(2026, 2, 10), adjustedAvg: 195, handicap: 25, bonus: 3, startingAverage: 192);

            MemberRestoreOutcome outcome = RemoveEntryIn(b);

            Assert.AreEqual(MemberRestoreOutcome.Restored, outcome);
            AssertMember(average: 192, handicap: 25, bonus: 3);
        }

        [TestMethod]
        public void EntryWithoutSavedStartingAverage_UsesThePreviousTournamentsAverage()
        {
            // Finalized before StartingAverage existed: the average comes from tournament A's ADJ AVG
            AddMember(average: 195, handicap: 22, bonus: 0);
            AddEntry(new DateTime(2026, 1, 10), adjustedAvg: 190, handicap: 36, bonus: 2, startingAverage: null);
            Tournament b = AddEntry(new DateTime(2026, 2, 10), adjustedAvg: 195, handicap: 27, bonus: 3, startingAverage: null);

            MemberRestoreOutcome outcome = RemoveEntryIn(b);

            Assert.AreEqual(MemberRestoreOutcome.Restored, outcome);
            AssertMember(average: 190, handicap: 27, bonus: 3);
        }

        [TestMethod]
        public void OtherEntriesInTheTournamentRemain_LeavesTheMemberAlone()
        {
            AddMember(average: 195, handicap: 22, bonus: 0);
            Tournament b = AddEntry(new DateTime(2026, 2, 10), adjustedAvg: 195, handicap: 25, bonus: 3, startingAverage: 192);
            AddEntry(new DateTime(2026, 2, 10), adjustedAvg: 195, handicap: 25, bonus: 3, startingAverage: 192, tournament: b, squad: 2);

            MemberRestoreOutcome outcome = RemoveEntryIn(b);

            Assert.AreEqual(MemberRestoreOutcome.OtherEntriesRemain, outcome);
            AssertMember(average: 195, handicap: 22, bonus: 0);
        }

        [TestMethod]
        public void LaterTournamentFinalized_LeavesTheMemberAlone()
        {
            // Removing an entry from an older tournament: the member record reflects tournament C
            AddMember(average: 200, handicap: 18, bonus: 1);
            Tournament b = AddEntry(new DateTime(2026, 2, 10), adjustedAvg: 195, handicap: 25, bonus: 3, startingAverage: 192);
            AddEntry(new DateTime(2026, 3, 10), adjustedAvg: 200, handicap: 22, bonus: 0, startingAverage: 195);

            MemberRestoreOutcome outcome = RemoveEntryIn(b);

            Assert.AreEqual(MemberRestoreOutcome.LaterTournamentFinalized, outcome);
            AssertMember(average: 200, handicap: 18, bonus: 1);
        }

        [TestMethod]
        public void OpenTournament_LeavesTheMemberAlone()
        {
            AddMember(average: 190, handicap: 27, bonus: 2);
            Tournament b = AddEntry(new DateTime(2026, 2, 10), adjustedAvg: 0, handicap: 27, bonus: 2, startingAverage: 190, finalized: false);

            MemberRestoreOutcome outcome = RemoveEntryIn(b, finalized: false);

            Assert.AreEqual(MemberRestoreOutcome.NotFinalized, outcome);
            AssertMember(average: 190, handicap: 27, bonus: 2);
        }

        private static void AddMember(int average, int handicap, int bonus)
        {
            using NineTapDb db = TestDatabase.DbFactory.CreateDbContext();
            db.Members.Add(new Member
            {
                Number = MemberNumber, IsActive = true, FirstName = "Rhea", LastName = "Restore", MiddleInitial = "",
                Gender = MemberGenders.Female, Street = "1 Test St", City = "Testville", State = "WA",
                PostalCode = "98000", PrimaryPhone = "555-0960", Average = average, Handicap = handicap, Bonus = bonus,
            });
            db.SaveChanges();
        }

        private static Tournament AddEntry(DateTime date, int adjustedAvg, int handicap, int bonus, int? startingAverage,
            bool finalized = true, Tournament? tournament = null, int squad = 1)
        {
            using NineTapDb db = TestDatabase.DbFactory.CreateDbContext();
            Member member = db.Members.Single(m => m.Number == MemberNumber);
            Tournament t = tournament == null
                ? new Tournament
                {
                    Date = date, Location = "Restore Lanes", Event = "Entry removal test", Sponsors = "", Notes = "",
                    Squads = 2, IsTournamentFinalized = finalized,
                }
                : db.Tournaments.Single(x => x.Id == tournament.Id);
            if (tournament == null)
            {
                db.Tournaments.Add(t);
            }

            Game game = new()
            {
                Game1 = 200, Game2 = 190, Game3 = 210, Game4 = 180, IsFinalized = finalized,
                AdjustedAvg = adjustedAvg, Handicap = handicap, Bonus = bonus, StartingAverage = startingAverage,
            };
            db.Games.Add(game);
            db.Participants.Add(new Participant { Squad = squad, Member = member, Game = game, Tournament = t });
            db.SaveChanges();
            return t;
        }

        /// <summary>
        /// Deletes the member's first entry in the tournament the way the Member Scores form
        /// does, then asks the service to restore the member.
        /// </summary>
        private static MemberRestoreOutcome RemoveEntryIn(Tournament tournament, bool finalized = true)
        {
            RemovedEntry removed;
            using (NineTapDb db = TestDatabase.DbFactory.CreateDbContext())
            {
                Participant participant = db.Participants
                    .Include(p => p.Game)
                    .Where(p => p.Member.Number == MemberNumber && p.Tournament.Id == tournament.Id)
                    .OrderBy(p => p.Id)
                    .First();
                Game game = participant.Game;
                removed = new RemovedEntry(MemberNumber, tournament.Id, tournament.Date, finalized,
                    game.Handicap, game.Bonus, game.StartingAverage);
                db.Participants.Remove(participant);
                db.Games.Remove(game);
                db.SaveChanges();
            }

            return new EntryRemovalService(TestDatabase.DbFactory).RestoreMemberAfterRemoval(removed);
        }

        private static void AssertMember(int average, int handicap, int bonus)
        {
            using NineTapDb db = TestDatabase.DbFactory.CreateDbContext();
            Member member = db.Members.Single(m => m.Number == MemberNumber);
            Assert.AreEqual(average, member.Average, "Average");
            Assert.AreEqual(handicap, member.Handicap, "Handicap");
            Assert.AreEqual(bonus, member.Bonus, "Bonus");
        }
    }
}
