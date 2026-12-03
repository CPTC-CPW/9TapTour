using Microsoft.VisualStudio.TestTools.UnitTesting;
using NineTapTour.Core.QueryPlayground;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace NineTapTourTests
{
    [TestClass]
    public class QueryPlaygroundEngineTests
    {
        private static IQueryable<EntryRow> Entries() => new List<EntryRow>
        {
            new() { MemberNumber = 1, FirstName = "Ann", LastName = "Alley", Year = 2025, TournamentDate = new DateTime(2025, 6, 1, 9, 0, 0), Location = "Tacoma", MoneyWon = 100m, ScratchPins = 800, GamesBowled = 4, Game1 = 200 },
            new() { MemberNumber = 1, FirstName = "Ann", LastName = "Alley", Year = 2026, TournamentDate = new DateTime(2026, 6, 1), Location = "Seattle", MoneyWon = 250m, ScratchPins = 840, GamesBowled = 4, Game1 = 290 },
            new() { MemberNumber = 2, FirstName = "Bo", LastName = "Brooks", Year = 2026, TournamentDate = new DateTime(2026, 6, 1), Location = "Seattle", MoneyWon = null, ScratchPins = 600, GamesBowled = 3, Game1 = 180 },
            new() { MemberNumber = 2, FirstName = "Bo", LastName = "Brooks", Year = 2026, TournamentDate = new DateTime(2026, 7, 4), Location = null, MoneyWon = 65m, ScratchPins = 720, GamesBowled = 4, Game1 = null },
        }.AsQueryable();

        private static PlaygroundResult Run(PlaygroundQuery query) =>
            PlaygroundEngine.Run(Entries(), PlaygroundSources.Entries, query);

        private static List<object> Column(DataTable table, string name) =>
            [.. table.Rows.Cast<DataRow>().Select(r => r[name])];

        [TestMethod]
        public void Detail_ShowsChosenColumnsFilteredAndSorted()
        {
            PlaygroundResult result = Run(new PlaygroundQuery
            {
                Columns = ["MemberNumber", "Last Name", "MoneyWon"],
                Filters = [new() { Field = "Year", Operator = PlaygroundOperator.Is, Value = "2026" }],
                SortBy = "Money Won",
                SortDescending = true,
            });

            Assert.IsTrue(result.Succeeded, result.Error);
            CollectionAssert.AreEqual(new[] { "Member #", "Last Name", "Money Won" },
                result.Table!.Columns.Cast<DataColumn>().Select(c => c.ColumnName).ToArray());
            CollectionAssert.AreEqual(new object[] { 250m, 65m, DBNull.Value }, Column(result.Table, "Money Won"));
        }

        [TestMethod]
        public void Summary_GroupsAndTotals()
        {
            PlaygroundResult result = Run(new PlaygroundQuery
            {
                GroupBy = ["MemberNumber"],
                Totals =
                [
                    new() { Function = PlaygroundTotalFunction.Sum, Field = "MoneyWon" },
                    new() { Function = PlaygroundTotalFunction.Count },
                    new() { Function = PlaygroundTotalFunction.AveragePerGame },
                ],
                SortBy = "Total Money Won",
                SortDescending = true,
            });

            Assert.IsTrue(result.Succeeded, result.Error);
            DataTable table = result.Table!;
            Assert.AreEqual(2, table.Rows.Count);
            Assert.AreEqual(1, table.Rows[0]["Member #"]);
            Assert.AreEqual(350m, table.Rows[0]["Total Money Won"]);
            Assert.AreEqual(2, table.Rows[0]["Number of rows"]);
            Assert.AreEqual(205m, table.Rows[0]["Average per game"], "(800 + 840) / 8 games");
            Assert.AreEqual(65m, table.Rows[1]["Total Money Won"], "blank money counts as nothing");
            Assert.AreEqual(188.57m, table.Rows[1]["Average per game"], "1320 / 7 games");
        }

        [TestMethod]
        public void Summary_WithoutGroups_IsOneRowOfTotals()
        {
            PlaygroundResult result = Run(new PlaygroundQuery
            {
                Totals = [new() { Function = PlaygroundTotalFunction.Highest, Field = "Game1" }],
            });

            Assert.AreEqual(1, result.Table!.Rows.Count);
            Assert.AreEqual(290m, result.Table.Rows[0]["Highest Game 1"]);
        }

        [TestMethod]
        public void TextConditions_SkipBlankValues()
        {
            PlaygroundResult contains = Run(new PlaygroundQuery
            {
                Filters = [new() { Field = "Location", Operator = PlaygroundOperator.Contains, Value = "eat" }],
            });
            PlaygroundResult blank = Run(new PlaygroundQuery
            {
                Filters = [new() { Field = "Location", Operator = PlaygroundOperator.IsBlank }],
            });
            PlaygroundResult isNot = Run(new PlaygroundQuery
            {
                Filters = [new() { Field = "Location", Operator = PlaygroundOperator.IsNot, Value = "Seattle" }],
            });

            Assert.AreEqual(2, contains.Table!.Rows.Count);
            Assert.AreEqual(1, blank.Table!.Rows.Count);
            Assert.AreEqual(2, isNot.Table!.Rows.Count, "blank locations are not Seattle either");
        }

        [TestMethod]
        public void DateIs_MatchesTheWholeDay()
        {
            PlaygroundResult result = Run(new PlaygroundQuery
            {
                Filters = [new() { Field = "Tournament Date", Operator = PlaygroundOperator.Is, Value = "6/1/2025" }],
            });

            Assert.AreEqual(1, result.Table!.Rows.Count, "9 AM on 6/1/2025 is still 6/1/2025");
        }

        [TestMethod]
        public void NumberConditions_HandleBlankScores()
        {
            PlaygroundResult result = Run(new PlaygroundQuery
            {
                Filters = [new() { Field = "Game 1", Operator = PlaygroundOperator.IsAtLeast, Value = "200" }],
            });

            Assert.AreEqual(2, result.Table!.Rows.Count);
        }

        [TestMethod]
        public void Top_LimitsRows()
        {
            PlaygroundResult result = Run(new PlaygroundQuery { SortBy = "ScratchPins", SortDescending = true, Top = 2 });

            CollectionAssert.AreEqual(new object[] { 840, 800 }, Column(result.Table!, "Scratch Pins"));
            Assert.IsFalse(result.Truncated);
        }

        [TestMethod]
        [DataRow("Year", PlaygroundOperator.Is, "twenty", "needs a number")]
        [DataRow("Tournament Date", PlaygroundOperator.Is, "someday", "needs a date")]
        [DataRow("Last Name", PlaygroundOperator.IsMoreThan, "A", "does not work with")]
        [DataRow("Shoe Size", PlaygroundOperator.Is, "10", "Pick a column")]
        public void Validate_ExplainsBadConditionsInPlainEnglish(string field, PlaygroundOperator op, string value, string expected)
        {
            PlaygroundResult result = Run(new PlaygroundQuery
            {
                Filters = [new() { Field = field, Operator = op, Value = value }],
            });

            Assert.IsFalse(result.Succeeded);
            StringAssert.Contains(result.Error, expected);
        }

        [TestMethod]
        public void Validate_RejectsSumOfText()
        {
            PlaygroundResult result = Run(new PlaygroundQuery
            {
                Totals = [new() { Function = PlaygroundTotalFunction.Sum, Field = "LastName" }],
            });

            StringAssert.Contains(result.Error, "Can't work out the total of Last Name");
        }

        [TestMethod]
        public void Describe_ReadsLikeASentence()
        {
            PlaygroundQuery query = PlaygroundExamples.All.First(q => q.Name == "Top money winners this year");

            string text = PlaygroundText.Describe(PlaygroundSources.Entries, query);

            StringAssert.StartsWith(text, "Show Total Money Won, Number of rows from Tournament Entries for each Member # and First Name and Last Name");
            StringAssert.Contains(text, $"where Year is {DateTime.Today.Year}");
            StringAssert.EndsWith(text, "sorted by Total Money Won (highest first), showing the top 25.");
        }

        [TestMethod]
        public void Sources_NeverOfferSocialSecurityNumbers()
        {
            foreach (PlaygroundSource source in PlaygroundSources.All)
            {
                Assert.IsFalse(source.Fields.Any(f => f.Key.Contains("SSN", StringComparison.OrdinalIgnoreCase)
                    || f.Label.Contains("Social", StringComparison.OrdinalIgnoreCase)), source.Name);
            }
            Assert.IsNull(typeof(MemberRow).GetProperty("SSN"));
        }

        [TestMethod]
        public void Examples_AllValidate()
        {
            foreach (PlaygroundQuery example in PlaygroundExamples.All)
            {
                PlaygroundSource source = PlaygroundSources.Find(example.Source)!;
                Assert.IsNull(PlaygroundEngine.Validate(source, example), example.Name);
            }
        }
    }
}
