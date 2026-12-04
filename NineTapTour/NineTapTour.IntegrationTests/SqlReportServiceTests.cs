using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NineTapTour.Core.Data;
using NineTapTour.Core.QueryPlayground;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace NineTapTour.IntegrationTests
{
    /// <summary>
    /// Runs advanced (SQL) reports against the seeded LocalDB catalog.
    /// </summary>
    [TestClass]
    public class SqlReportServiceTests
    {
        private static SqlReportService CreateService() => new(TestDatabase.DbFactory);

        private static string FirstNameOf(int memberNumber)
        {
            using NineTapDb db = TestDatabase.DbFactory.CreateDbContext();
            return db.Members.AsNoTracking().Single(m => m.Number == memberNumber).FirstName;
        }

        [TestMethod]
        public void Select_JoinsAndGroupsSeededData()
        {
            PlaygroundResult result = CreateService().Run("""
                SELECT m.Number, m.FirstName, COUNT(*) AS Entries
                FROM Participants p
                JOIN Members m ON m.Id = p.MemberId
                JOIN Tournaments t ON t.Id = p.TournamentId
                WHERE t.Location = 'Golden Master Lanes'
                GROUP BY m.Number, m.FirstName
                ORDER BY m.Number
                """);

            Assert.IsTrue(result.Succeeded, result.Error);
            Assert.IsFalse(result.Truncated);
            DataTable table = result.Table;
            CollectionAssert.AreEqual(new[] { "Number", "FirstName", "Entries" },
                table.Columns.Cast<DataColumn>().Select(c => c.ColumnName).ToArray());
            // Members 101, 105 and 106 bowled both seeded tournaments; 102-104 the first and 107 the second
            Dictionary<int, int> entries = table.Rows.Cast<DataRow>().ToDictionary(r => (int)r["Number"], r => (int)r["Entries"]);
            Assert.AreEqual(2, entries[101]);
            Assert.AreEqual(1, entries[102]);
            Assert.AreEqual(2, entries[105]);
            Assert.AreEqual(1, entries[107]);
            Assert.AreEqual("Alice", table.Rows[0]["FirstName"]);
        }

        [TestMethod]
        public void Update_IsRejectedAndChangesNothing()
        {
            PlaygroundResult result = CreateService().Run("UPDATE Members SET FirstName = 'Changed' WHERE Number = 101");

            Assert.IsFalse(result.Succeeded);
            Assert.Contains("tries to change data (UPDATE)", result.Error);
            Assert.AreEqual("Alice", FirstNameOf(101));
        }

        [TestMethod]
        public void SelectStarFromMembers_HasNoSsnColumn()
        {
            PlaygroundResult result = CreateService().Run("SELECT * FROM Members");

            Assert.IsTrue(result.Succeeded, result.Error);
            Assert.HasCount(7, result.Table.Rows);
            List<string> columns = [.. result.Table.Columns.Cast<DataColumn>().Select(c => c.ColumnName)];
            Assert.IsFalse(columns.Any(c => string.Equals(c, "SSN", StringComparison.OrdinalIgnoreCase)),
                "SSN must not be returned: " + string.Join(", ", columns));
            CollectionAssert.Contains(columns, "FirstName");
            CollectionAssert.Contains(columns, "Number");
        }

        [TestMethod]
        public void Execute_RollsBackEvenWhenSqlChangesData()
        {
            // Skips the checks to show the second line of defence: the transaction is always rolled back
            PlaygroundResult result = CreateService().Execute(
                "UPDATE Members SET FirstName = 'Changed' WHERE Number = 101; " +
                "SELECT FirstName FROM Members WHERE Number = 101");

            Assert.IsTrue(result.Succeeded, result.Error);
            Assert.AreEqual("Changed", result.Table.Rows[0]["FirstName"], "The change is visible inside the transaction");
            Assert.AreEqual("Alice", FirstNameOf(101), "The change is gone once the report has finished");
        }

        [TestMethod]
        public void LargeResult_IsTruncatedAtMaxRows()
        {
            PlaygroundResult result = CreateService().Run(
                $"SELECT TOP ({PlaygroundEngine.MaxRows + 500}) a.object_id AS A, b.object_id AS B " +
                "FROM sys.all_objects a CROSS JOIN sys.all_objects b");

            Assert.IsTrue(result.Succeeded, result.Error);
            Assert.IsTrue(result.Truncated);
            Assert.HasCount(PlaygroundEngine.MaxRows, result.Table.Rows);
        }

        [TestMethod]
        public void DatabaseError_IsReturnedAsAMessage()
        {
            PlaygroundResult result = CreateService().Run("SELECT NoSuchColumn FROM Members");

            Assert.IsFalse(result.Succeeded);
            Assert.Contains("NoSuchColumn", result.Error);
        }

        [TestMethod]
        public void DuplicateAndBlankColumnNames_AreMadeUnique()
        {
            PlaygroundResult result = CreateService().Run(
                "SELECT COUNT(*), m.Id, p.Id FROM Members m JOIN Participants p ON p.MemberId = m.Id GROUP BY m.Id, p.Id");

            Assert.IsTrue(result.Succeeded, result.Error);
            CollectionAssert.AreEqual(new[] { "Column1", "Id", "Id2" },
                result.Table.Columns.Cast<DataColumn>().Select(c => c.ColumnName).ToArray());
        }

        [TestMethod]
        public void GetTables_ListsTablesWithoutSsnOrMigrations()
        {
            IReadOnlyList<SqlTableInfo> tables = CreateService().GetTables();

            SqlTableInfo members = tables.Single(t => t.Name == "Members");
            Assert.IsTrue(members.Columns.Any(c => c.Name == "FirstName"));
            Assert.IsFalse(members.Columns.Any(c => string.Equals(c.Name, "SSN", StringComparison.OrdinalIgnoreCase)));
            Assert.IsFalse(tables.Any(t => t.Name == "__EFMigrationsHistory"));
            Assert.IsTrue(tables.Any(t => t.Name == "Participants"));
        }
    }
}
