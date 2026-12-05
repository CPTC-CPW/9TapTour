using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NineTapTour.Core.Data;
using NineTapTour.Core.Entities;
using NineTapTour.Core.Repositories;
using System;
using System.Linq;

namespace NineTapTour.IntegrationTests
{
    /// <summary>
    /// The true average saved on each game at finalize (Game.LeagueAverage) must use the
    /// member's most recent 30 entries, the same way the Finalize grid's 30 Entry AVG does.
    /// </summary>
    [TestClass]
    public class ThirtyEntryAverageTests
    {
        [TestMethod]
        public void Get30GameAverage_UsesMostRecentEntriesNotTheBiggestPrizes()
        {
            int maxMemberId;
            int maxTournamentId;
            int maxGameId;
            int maxParticipantId;
            using (NineTapDb db = TestDatabase.DbFactory.CreateDbContext())
            {
                maxMemberId = db.Members.Max(m => (int?)m.Id) ?? 0;
                maxTournamentId = db.Tournaments.Max(t => (int?)t.Id) ?? 0;
                maxGameId = db.Games.Max(g => (int?)g.Id) ?? 0;
                maxParticipantId = db.Participants.Max(p => (int?)p.Id) ?? 0;
            }

            int currentTournamentId;
            try
            {
                using (NineTapDb db = TestDatabase.DbFactory.CreateDbContext())
                {
                    Member member = new()
                    {
                        Number = 950, IsActive = true, FirstName = "Tess", LastName = "Thirty", MiddleInitial = "",
                        Gender = MemberGenders.Female, Street = "1 Test St", City = "Testville", State = "WA",
                        PostalCode = "98000", PrimaryPhone = "555-0950", Average = 200,
                    };
                    db.Members.Add(member);

                    // The oldest entry has the best scores and the biggest prize; 30 newer entries
                    // average exactly 200. Sorting by prize money would wrongly pull in the 300s.
                    AddEntry(db, member, new DateTime(1990, 1, 1), 300, 300, 300, 300, moneyWon: 5000m, finalized: true);
                    for (int i = 0; i < 30; i++)
                    {
                        AddEntry(db, member, new DateTime(1990, 2, 1).AddMonths(i), 200, 200, 200, 200, moneyWon: 0m, finalized: true);
                    }

                    // This tournament (3 of 4: the 100 is unticked). Already finalized once, as when
                    // the director finalizes again; its entry must not be counted twice.
                    Tournament current = AddEntry(db, member, new DateTime(1993, 1, 1), 180, 190, 200, 100,
                        moneyWon: 0m, finalized: true, useGame4: false);
                    db.SaveChanges();
                    currentTournamentId = current.Id;
                }

                FinalizeTempRepository repository = new(TestDatabase.DbFactory);
                double average = repository.Get30GameAverage(950, currentTournamentId);

                // This entry (570 pins, 3 games) + the newest 29 earlier entries (800 pins, 4 games each)
                // = 23,770 pins / 119 games = 199.75..., rounded to 1 decimal like the Finalize grid
                Assert.AreEqual(199.7, average);
            }
            finally
            {
                using NineTapDb db = TestDatabase.DbFactory.CreateDbContext();
                db.Participants.Where(p => p.Id > maxParticipantId).ExecuteDelete();
                db.Games.Where(g => g.Id > maxGameId).ExecuteDelete();
                db.Tournaments.Where(t => t.Id > maxTournamentId).ExecuteDelete();
                db.Members.Where(m => m.Id > maxMemberId).ExecuteDelete();
            }
        }

        [TestMethod]
        public void Get30GameAverages_MatchesGet30GameAverageForEachMember()
        {
            int maxMemberId;
            int maxTournamentId;
            int maxGameId;
            int maxParticipantId;
            using (NineTapDb db = TestDatabase.DbFactory.CreateDbContext())
            {
                maxMemberId = db.Members.Max(m => (int?)m.Id) ?? 0;
                maxTournamentId = db.Tournaments.Max(t => (int?)t.Id) ?? 0;
                maxGameId = db.Games.Max(g => (int?)g.Id) ?? 0;
                maxParticipantId = db.Participants.Max(p => (int?)p.Id) ?? 0;
            }

            int currentTournamentId;
            try
            {
                using (NineTapDb db = TestDatabase.DbFactory.CreateDbContext())
                {
                    Member member = NewMember(951);
                    db.Members.Add(member);
                    db.Members.Add(NewMember(952));

                    // Oldest first: a 100s entry that the window never reaches, a 260s entry that
                    // is exactly the last place left in the window, 28 entries of 200s, then the
                    // newest earlier entry with no scores. An entry with no counted games must not
                    // use up a place, or the 260s entry would drop out of the window.
                    AddEntry(db, member, new DateTime(1980, 1, 1), 100, 100, 100, 100, moneyWon: 0m, finalized: true);
                    AddEntry(db, member, new DateTime(1980, 2, 1), 260, 260, 260, 260, moneyWon: 0m, finalized: true);
                    for (int i = 0; i < 28; i++)
                    {
                        AddEntry(db, member, new DateTime(1980, 3, 1).AddMonths(i), 200, 200, 200, 200, moneyWon: 0m, finalized: true);
                    }
                    AddEntry(db, member, new DateTime(1983, 1, 1), null, null, null, null, moneyWon: 0m, finalized: true);

                    // This tournament's entry takes one of the 30 places
                    Tournament current = AddEntry(db, member, new DateTime(1984, 1, 1), 200, 200, 200, 200,
                        moneyWon: 0m, finalized: false);
                    db.SaveChanges();
                    currentTournamentId = current.Id;
                }

                FinalizeTempRepository repository = new(TestDatabase.DbFactory);
                var averages = repository.Get30GameAverages([951, 952, 951], currentTournamentId);

                // This entry (800 pins, 4 games) + 28 x 800 + the 260s entry (1,040)
                // = 24,240 pins / 120 games = 202.0
                Assert.AreEqual(202.0, repository.Get30GameAverage(951, currentTournamentId));
                Assert.AreEqual(202.0, averages[951]);
                // A member with no entries averages 0, the same both ways
                Assert.AreEqual(0, repository.Get30GameAverage(952, currentTournamentId));
                Assert.AreEqual(0, averages[952]);
                Assert.HasCount(2, averages, "each member once, even when asked for twice");
            }
            finally
            {
                using NineTapDb db = TestDatabase.DbFactory.CreateDbContext();
                db.Participants.Where(p => p.Id > maxParticipantId).ExecuteDelete();
                db.Games.Where(g => g.Id > maxGameId).ExecuteDelete();
                db.Tournaments.Where(t => t.Id > maxTournamentId).ExecuteDelete();
                db.Members.Where(m => m.Id > maxMemberId).ExecuteDelete();
            }
        }

        private static Member NewMember(int number)
        {
            return new Member
            {
                Number = number, IsActive = true, FirstName = "Bea", LastName = "Batch", MiddleInitial = "",
                Gender = MemberGenders.Female, Street = "1 Test St", City = "Testville", State = "WA",
                PostalCode = "98000", PrimaryPhone = "555-0951", Average = 200,
            };
        }

        private static Tournament AddEntry(NineTapDb db, Member member, DateTime date, int? g1, int? g2, int? g3, int? g4,
            decimal moneyWon, bool finalized, bool useGame4 = true)
        {
            Tournament tournament = new()
            {
                Date = date, Location = "Average Lanes", Event = "30 AVG test", Sponsors = "", Notes = "", Squads = 1,
                ThreeOutOf4 = !useGame4,
            };
            Game game = new()
            {
                Game1 = g1, Game2 = g2, Game3 = g3, Game4 = g4, UseGame4 = useGame4,
                MoneyWon = moneyWon, IsFinalized = finalized,
            };
            db.Tournaments.Add(tournament);
            db.Games.Add(game);
            db.Participants.Add(new Participant { Squad = 1, Member = member, Game = game, Tournament = tournament });
            return tournament;
        }
    }
}
