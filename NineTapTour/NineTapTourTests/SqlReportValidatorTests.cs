using Microsoft.VisualStudio.TestTools.UnitTesting;
using NineTapTour.Core.QueryPlayground;

namespace NineTapTourTests
{
    [TestClass]
    public class SqlReportValidatorTests
    {
        private static void AssertAllowed(string sql)
        {
            string error = SqlReportValidator.Validate(sql);
            Assert.IsNull(error, $"Expected the SQL to be allowed but got: {error}\n{sql}");
        }

        private static string AssertRejected(string sql, string expectedText = null)
        {
            string error = SqlReportValidator.Validate(sql);
            Assert.IsNotNull(error, $"Expected the SQL to be rejected:\n{sql}");
            if (expectedText != null)
            {
                Assert.Contains(expectedText, error, $"Unexpected message for:\n{sql}");
            }
            return error;
        }

        #region Allowed

        [TestMethod]
        public void Allows_SimpleSelect()
        {
            AssertAllowed("SELECT Number, FirstName, LastName FROM Members WHERE IsActive = 1 ORDER BY LastName");
        }

        [TestMethod]
        public void Allows_SelectStarFromMembers()
        {
            // The SSN column is dropped from the results instead
            AssertAllowed("SELECT * FROM Members");
            AssertAllowed("SELECT m.* FROM Members m");
        }

        [TestMethod]
        public void Allows_JoinsWithGroupByAndHaving()
        {
            AssertAllowed("""
                SELECT m.Number, m.FirstName + ' ' + m.LastName AS Name,
                       COUNT(*) AS Entries, SUM(ISNULL(g.MoneyWon, 0)) AS Won
                FROM Participants p
                JOIN Members m ON m.Id = p.MemberId
                LEFT JOIN Games g ON g.Id = p.GameId
                JOIN Tournaments t ON t.Id = p.TournamentId
                WHERE YEAR(t.Date) = 2026
                GROUP BY m.Number, m.FirstName, m.LastName
                HAVING COUNT(*) > 1
                ORDER BY Won DESC;
                """);
        }

        [TestMethod]
        public void Allows_CommonTableExpressionsAndWindowFunctions()
        {
            AssertAllowed("""
                WITH Totals AS (
                    SELECT p.MemberId, SUM(g.Game1 + g.Game2 + g.Game3) AS Pins
                    FROM Participants p JOIN Games g ON g.Id = p.GameId
                    GROUP BY p.MemberId
                ), Ranked AS (
                    SELECT MemberId, Pins, RANK() OVER (ORDER BY Pins DESC) AS PinRank FROM Totals
                )
                SELECT TOP (10) r.PinRank, m.LastName, r.Pins
                FROM Ranked r JOIN Members m ON m.Id = r.MemberId
                ORDER BY r.PinRank
                """);
        }

        [TestMethod]
        public void Allows_SubqueriesCaseAndNoLock()
        {
            AssertAllowed("""
                SELECT t.Event,
                       (SELECT COUNT(*) FROM Participants p WHERE p.TournamentId = t.Id) AS Entries,
                       CASE WHEN t.Doubles = 1 THEN 'Doubles' ELSE 'Singles' END AS Kind
                FROM Tournaments t WITH (NOLOCK)
                WHERE EXISTS (SELECT 1 FROM Participants p WHERE p.TournamentId = t.Id)
                  AND t.Id IN (SELECT TournamentId FROM Participants)
                """);
        }

        [TestMethod]
        public void Allows_UnionOfNamedColumns()
        {
            AssertAllowed("SELECT FirstName FROM Members UNION ALL SELECT Event FROM Tournaments");
        }

        [TestMethod]
        public void Allows_SelectStarFromDerivedTableWithoutColumnList()
        {
            AssertAllowed("SELECT * FROM (SELECT * FROM Members WHERE IsActive = 1) a");
        }

        [TestMethod]
        public void Allows_SsnInsideAStringLiteral()
        {
            AssertAllowed("SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE COLUMN_NAME <> 'SSN'");
        }

        #endregion

        #region Changing data

        [TestMethod]
        [DataRow("UPDATE Members SET FirstName = 'X'", "UPDATE")]
        [DataRow("INSERT INTO Members (FirstName) VALUES ('X')", "INSERT")]
        [DataRow("DELETE FROM Members", "DELETE")]
        [DataRow("MERGE Members AS t USING Members AS s ON t.Id = s.Id WHEN MATCHED THEN UPDATE SET t.FirstName = s.FirstName;", "MERGE")]
        [DataRow("TRUNCATE TABLE Members", "TRUNCATE TABLE")]
        [DataRow("BULK INSERT Members FROM 'c:\\x.csv'", "BULK INSERT")]
        public void Rejects_DataChanges(string sql, string keyword)
        {
            string error = AssertRejected(sql, "tries to change data");
            Assert.Contains(keyword, error);
        }

        [TestMethod]
        public void Rejects_UpdateWithPlainEnglishMessage()
        {
            Assert.AreEqual(
                "Only reports that read data can be run here. This SQL tries to change data (UPDATE).",
                SqlReportValidator.Validate("UPDATE Members SET Bonus = 0"));
        }

        [TestMethod]
        public void Rejects_SelectInto()
        {
            AssertRejected("SELECT * INTO MembersCopy FROM Members", "SELECT ... INTO");
            AssertRejected("SELECT Number INTO #Temp FROM Members", "SELECT ... INTO");
        }

        #endregion

        #region Other statements

        [TestMethod]
        [DataRow("CREATE TABLE X (Id int)", "changes the design of the database")]
        [DataRow("ALTER TABLE Members ADD X int", "changes the design of the database")]
        [DataRow("DROP TABLE Members", "changes the design of the database")]
        [DataRow("CREATE VIEW V AS SELECT 1 AS A", "changes the design of the database")]
        [DataRow("CREATE INDEX IX ON Members (LastName)", "changes the design of the database")]
        public void Rejects_Ddl(string sql, string expected)
        {
            AssertRejected(sql, expected);
        }

        [TestMethod]
        [DataRow("EXEC sp_who")]
        [DataRow("EXECUTE ('SELECT 1')")]
        [DataRow("EXEC sp_executesql N'DELETE FROM Members'")]
        [DataRow("sp_who")]
        public void Rejects_Execute(string sql)
        {
            AssertRejected(sql, "(EXEC)");
        }

        [TestMethod]
        [DataRow("BEGIN TRANSACTION")]
        [DataRow("BEGIN TRAN")]
        [DataRow("COMMIT")]
        [DataRow("COMMIT TRANSACTION")]
        [DataRow("ROLLBACK")]
        [DataRow("SAVE TRANSACTION here")]
        public void Rejects_TransactionStatements(string sql)
        {
            AssertRejected(sql, "transaction");
        }

        [TestMethod]
        public void Rejects_Use()
        {
            AssertRejected("USE master", "(USE)");
        }

        [TestMethod]
        [DataRow("SET NOCOUNT ON")]
        [DataRow("SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED")]
        [DataRow("SET IDENTITY_INSERT Members ON")]
        [DataRow("SET ROWCOUNT 10")]
        [DataRow("SET LANGUAGE French")]
        public void Rejects_SetOptions(string sql)
        {
            AssertRejected(sql, "(SET)");
        }

        [TestMethod]
        [DataRow("GRANT SELECT ON Members TO public")]
        [DataRow("DENY SELECT ON Members TO public")]
        [DataRow("REVOKE SELECT ON Members FROM public")]
        public void Rejects_Permissions(string sql)
        {
            AssertRejected(sql, "GRANT, DENY or REVOKE");
        }

        [TestMethod]
        public void Rejects_BackupAndRestore()
        {
            AssertRejected("BACKUP DATABASE NineTapDb TO DISK = 'c:\\x.bak'", "(BACKUP)");
            AssertRejected("RESTORE DATABASE NineTapDb FROM DISK = 'c:\\x.bak'", "(RESTORE)");
        }

        [TestMethod]
        public void Rejects_Dbcc()
        {
            AssertRejected("DBCC CHECKDB", "(DBCC)");
        }

        [TestMethod]
        [DataRow("DECLARE @x int")]
        [DataRow("WAITFOR DELAY '00:01:00'")]
        [DataRow("IF 1 = 1 SELECT 1")]
        [DataRow("BEGIN SELECT 1 END")]
        [DataRow("PRINT 'hi'")]
        public void Rejects_AnythingNotASelect(string sql)
        {
            AssertRejected(sql, "Only reports that read data");
        }

        #endregion

        #region Reading from outside the database

        [TestMethod]
        public void Rejects_OpenRowset()
        {
            AssertRejected("SELECT * FROM OPENROWSET('SQLNCLI', 'Server=x;Trusted_Connection=yes;', 'SELECT 1')", "OPENROWSET");
            AssertRejected("SELECT * FROM OPENROWSET(BULK 'c:\\secret.txt', SINGLE_CLOB) AS f", "OPENROWSET");
        }

        [TestMethod]
        public void Rejects_OpenQuery()
        {
            AssertRejected("SELECT * FROM OPENQUERY(OtherServer, 'SELECT 1')", "OPENQUERY");
        }

        [TestMethod]
        public void Rejects_OpenDataSource()
        {
            AssertRejected("SELECT * FROM OPENDATASOURCE('SQLNCLI', 'Data Source=x;Integrated Security=SSPI').db.dbo.T", "OPENDATASOURCE");
        }

        [TestMethod]
        public void Rejects_OtherDatabasesAndServers()
        {
            AssertRejected("SELECT name FROM master.sys.sql_logins", "another database");
            AssertRejected("SELECT * FROM OtherServer.NineTapDb.dbo.Members", "another server");
        }

        #endregion

        #region Other checks

        [TestMethod]
        public void Rejects_MultipleStatements()
        {
            AssertRejected("SELECT 1; SELECT 2", "one SELECT");
            AssertRejected("SELECT 1\nGO\nSELECT 2", "one SELECT");
        }

        [TestMethod]
        public void Rejects_SelectFollowedByCommit()
        {
            AssertRejected("SELECT * FROM Members; COMMIT", "transaction");
        }

        [TestMethod]
        public void Rejects_SelectFollowedByDelete_AsADataChange()
        {
            AssertRejected("SELECT 1; DELETE FROM Members", "tries to change data (DELETE)");
        }

        [TestMethod]
        public void Rejects_ParseErrorsWithLineNumber()
        {
            string error = AssertRejected("SELECT Number\nFORM Members\nWHERE", "line ");
            Assert.Contains("line 2", error);
            Assert.Contains("Incorrect syntax", error);
        }

        [TestMethod]
        public void Rejects_Blank()
        {
            AssertRejected("", "Type or paste");
            AssertRejected("   \r\n ", "Type or paste");
            AssertRejected("-- just a comment", "Type or paste");
        }

        [TestMethod]
        [DataRow("SELECT SSN FROM Members")]
        [DataRow("SELECT m.SSN FROM Members m")]
        [DataRow("SELECT [ssn] FROM Members")]
        [DataRow("SELECT \"Ssn\" FROM Members")]
        [DataRow("SELECT FirstName FROM Members WHERE SSN LIKE '123%'")]
        [DataRow("SELECT FirstName FROM Members ORDER BY SSN")]
        [DataRow("SELECT FirstName AS SSN FROM Members")]
        [DataRow("WITH x AS (SELECT SSN AS Hidden FROM Members) SELECT Hidden FROM x")]
        [DataRow("SELECT [ＳＳＮ] FROM Members")]
        public void Rejects_SsnReferences(string sql)
        {
            AssertRejected(sql, "Social Security");
        }

        [TestMethod]
        [DataRow("SELECT Number, FirstName, LastName, 'x' AS a, 'x' AS b FROM Members UNION ALL SELECT * FROM Members", "UNION")]
        [DataRow("WITH x (a, b, c) AS (SELECT * FROM Members) SELECT * FROM x", "column list")]
        [DataRow("SELECT * FROM (SELECT * FROM Members) AS x (a, b, c)", "column list")]
        [DataRow("SELECT (SELECT * FROM Members FOR JSON PATH)", "FOR JSON")]
        [DataRow("SELECT * FROM Members FOR XML AUTO", "FOR XML")]
        [DataRow("SELECT CHECKSUM(*) FROM Members", "CHECKSUM(*)")]
        public void Rejects_WaysToRenameSsnWithoutNamingIt(string sql, string expected)
        {
            AssertRejected(sql, expected);
        }

        [TestMethod]
        [DataRow("SELECT * FROM Members WITH (UPDLOCK)")]
        [DataRow("SELECT * FROM Members WITH (TABLOCKX, HOLDLOCK)")]
        public void Rejects_LockingHints(string sql)
        {
            AssertRejected(sql, "would make other screens wait");
        }

        [TestMethod]
        public void Rejects_VariableAssignmentAndSequences()
        {
            AssertRejected("SELECT @n = COUNT(*) FROM Members", "variables");
            AssertRejected("SELECT NEXT VALUE FOR dbo.SomeSequence", "NEXT VALUE FOR");
        }

        [TestMethod]
        public void IsHiddenName_MatchesSsnOnly()
        {
            Assert.IsTrue(SqlReportValidator.IsHiddenName("SSN"));
            Assert.IsTrue(SqlReportValidator.IsHiddenName("ssn "));
            Assert.IsFalse(SqlReportValidator.IsHiddenName("SSNumber"));
            Assert.IsFalse(SqlReportValidator.IsHiddenName("Number"));
            Assert.IsFalse(SqlReportValidator.IsHiddenName(null));
        }

        #endregion
    }
}
