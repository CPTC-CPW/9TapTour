using Microsoft.SqlServer.TransactSql.ScriptDom;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace NineTapTour.Core.QueryPlayground;

/// <summary>
/// Checks SQL pasted into the advanced report screen before it is run. Only a single
/// SELECT that reads data is allowed; anything else is refused with a plain-English reason.
/// </summary>
public static partial class SqlReportValidator
{
    /// <summary>
    /// Members' Social Security numbers are never shown in reports.
    /// </summary>
    public const string HiddenColumnName = "SSN";

    private const string AskForHelp = " If you need a report like this, ask the CPTC team for help.";

    // Hints that take locks other people's work would have to wait for
    private static readonly HashSet<TableHintKind> LockingHints =
    [
        TableHintKind.HoldLock, TableHintKind.PagLock, TableHintKind.RepeatableRead, TableHintKind.Rowlock,
        TableHintKind.Serializable, TableHintKind.TabLock, TableHintKind.TabLockX, TableHintKind.UpdLock,
        TableHintKind.XLock,
    ];

    /// <summary>
    /// Returns null when the SQL is a single read-only SELECT, otherwise a message for the user.
    /// </summary>
    public static string? Validate(string? sql)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            return "Type or paste a SELECT statement to run.";
        }

        TSql170Parser parser = new(true);
        TSqlFragment fragment;
        IList<ParseError> errors;
        using (StringReader reader = new(sql))
        {
            fragment = parser.Parse(reader, out errors);
        }

        if (errors.Count > 0)
        {
            ParseError first = errors[0];
            return $"This SQL has a mistake on line {first.Line}: {first.Message} " +
                "Check that it was copied completely, or ask the CPTC team to look at it.";
        }

        List<TSqlStatement> statements = fragment is TSqlScript script
            ? [.. script.Batches.SelectMany(b => b.Statements)]
            : [];
        if (statements.Count == 0)
        {
            return "Type or paste a SELECT statement to run.";
        }

        // Explain the worst problem first, so "SELECT 1; DELETE ..." is reported as a change to data
        foreach (TSqlStatement statement in statements)
        {
            string? error = CheckStatementKind(statement);
            if (error != null)
            {
                return error;
            }
        }

        if (statements.Count > 1)
        {
            return $"Only one SELECT can be run at a time. This SQL has {statements.Count} statements; " +
                "run them one by one.";
        }

        SelectStatement select = (SelectStatement)statements[0];
        SelectChecker checker = new();
        select.Accept(checker);
        return checker.Error;
    }

    /// <summary>
    /// True for SSN, written in any case, with any spacing, or in full-width letters.
    /// </summary>
    public static bool IsHiddenName(string? name)
    {
        if (name == null)
        {
            return false;
        }
        string normalized = name.Normalize(NormalizationForm.FormKC).Trim();
        return string.Equals(normalized, HiddenColumnName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Only a plain SELECT gets past here.
    /// </summary>
    private static string? CheckStatementKind(TSqlStatement statement)
    {
        if (statement.GetType() == typeof(SelectStatement))
        {
            SelectStatement select = (SelectStatement)statement;
            if (select.Into != null)
            {
                return "Only reports that read data can be run here. This SQL tries to create a new table " +
                    "(SELECT ... INTO). Remove the INTO part to just see the results.";
            }
            return null;
        }

        string? changesData = statement switch
        {
            InsertStatement => "INSERT",
            UpdateStatement => "UPDATE",
            DeleteStatement => "DELETE",
            MergeStatement => "MERGE",
            TruncateTableStatement => "TRUNCATE TABLE",
            BulkInsertBase => "BULK INSERT",
            _ => null,
        };
        if (changesData != null)
        {
            return $"Only reports that read data can be run here. This SQL tries to change data ({changesData}).";
        }

        string typeName = statement.GetType().Name;
        string reason = statement switch
        {
            ExecuteStatement or ExecuteAsStatement => "runs a stored procedure or other code (EXEC)",
            BeginTransactionStatement or CommitTransactionStatement or RollbackTransactionStatement
                or SaveTransactionStatement => "starts or ends a transaction (BEGIN, COMMIT, ROLLBACK or SAVE)",
            UseStatement => "switches to another database (USE)",
            SecurityStatement or SecurityStatementBody80 => "changes who is allowed to do what (GRANT, DENY or REVOKE)",
            BackupStatement => "backs up the database (BACKUP)",
            RestoreStatement => "restores the database (RESTORE)",
            DbccStatement => "runs a database maintenance command (DBCC)",
            _ when typeName.StartsWith("Create") || typeName.StartsWith("Alter") || typeName.StartsWith("Drop") =>
                $"changes the design of the database ({Keyword(typeName)})",
            _ when typeName.StartsWith("Set") || statement is SetOnOffStatement =>
                "changes a database setting (SET)",
            _ => $"has {WithArticle(Keyword(typeName))} statement, which is not a report",
        };
        return "Only reports that read data (a single SELECT) can be run here. This SQL " + reason + "." + AskForHelp;
    }

    /// <summary>
    /// Turns a parser type name like DropTableStatement into "DROP TABLE".
    /// </summary>
    private static string Keyword(string typeName)
    {
        string name = typeName.EndsWith("Statement") ? typeName[..^"Statement".Length] : typeName;
        return CamelCaseBoundary().Replace(name, " $1").Trim().ToUpperInvariant();
    }

    private static string WithArticle(string keyword) =>
        ("AEIOU".Contains(keyword[0]) ? "an " : "a ") + keyword;

    [GeneratedRegex("(?<!^)([A-Z])")]
    private static partial Regex CamelCaseBoundary();

    /// <summary>
    /// Walks every part of a SELECT looking for things a report must not do.
    /// </summary>
    private sealed class SelectChecker : TSqlFragmentVisitor
    {
        public string? Error { get; private set; }

        private void Fail(string message)
        {
            Error ??= message;
        }

        public override void Visit(TSqlFragment node)
        {
            switch (node)
            {
                case TSqlStatement when node is not SelectStatement:
                case DataModificationSpecification:
                case DataModificationTableReference:
                    Fail("Only reports that read data can be run here. This SQL tries to change data.");
                    break;
                case SelectStatement select when select.Into != null:
                    Fail("Only reports that read data can be run here. This SQL tries to create a new table (SELECT ... INTO).");
                    break;
                case OpenRowsetTableReference:
                case BulkOpenRowset:
                case InternalOpenRowset:
                case OpenRowsetCosmos:
                    Fail("Reports can only read from the 9-Tap database. This SQL tries to read from outside it (OPENROWSET)." + AskForHelp);
                    break;
                case OpenQueryTableReference:
                    Fail("Reports can only read from the 9-Tap database. This SQL tries to read from another server (OPENQUERY)." + AskForHelp);
                    break;
                case AdHocTableReference:
                case AdHocDataSource:
                    Fail("Reports can only read from the 9-Tap database. This SQL tries to read from outside it (OPENDATASOURCE)." + AskForHelp);
                    break;
                case OpenXmlTableReference:
                    Fail("OPENXML can't be used in reports here." + AskForHelp);
                    break;
                case SchemaObjectName name when name.ServerIdentifier != null:
                    Fail("Reports can only read from the 9-Tap database. This SQL names another server." + AskForHelp);
                    break;
                case SchemaObjectName name when name.DatabaseIdentifier != null:
                    Fail("Reports can only read from the 9-Tap database. This SQL names another database " +
                        $"({name.DatabaseIdentifier.Value}). Leave the database name off the table names." + AskForHelp);
                    break;
                case NextValueForExpression:
                    Fail("NEXT VALUE FOR changes a sequence number, so it can't be used in a report.");
                    break;
                case SelectSetVariable:
                    Fail("Reports here can't set variables (SELECT @name = ...). Remove the \"@name =\" part.");
                    break;
                case ForClause:
                    Fail("FOR XML, FOR JSON, FOR UPDATE and FOR BROWSE can't be used here. Remove the FOR part to see the results as a table.");
                    break;
                case TableHint hint when LockingHints.Contains(hint.HintKind):
                    Fail($"The table hint {hint.HintKind.ToString().ToUpperInvariant()} would make other screens wait, " +
                        "so it can't be used in a report. Remove the WITH (...) after the table name.");
                    break;
                case Identifier identifier when IsHiddenName(identifier.Value):
                    Fail("Members' Social Security numbers (SSN) can't be used in reports. Remove SSN from the SQL.");
                    break;
                case FunctionCall call when HasWildcardArgument(call)
                        && !string.Equals(call.FunctionName.Value, "COUNT", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(call.FunctionName.Value, "COUNT_BIG", StringComparison.OrdinalIgnoreCase):
                    Fail($"{call.FunctionName.Value.ToUpperInvariant()}(*) can't be used in reports here. List the columns by name instead.");
                    break;
                case BinaryQueryExpression union when ContainsStar(union):
                    Fail("When joining results together with UNION, EXCEPT or INTERSECT, list the columns by name instead of using *.");
                    break;
                case CommonTableExpression cte when cte.Columns.Count > 0 && ContainsStar(cte.QueryExpression):
                    Fail($"The WITH {cte.ExpressionName.Value} (...) column list can't be used with SELECT *. List the columns by name instead.");
                    break;
                case TableReferenceWithAliasAndColumns table when table.Columns.Count > 0 && ContainsStar(table):
                    Fail("A column list after a table alias can't be used with SELECT *. List the columns by name instead.");
                    break;
            }
            base.Visit(node);
        }

        private static bool HasWildcardArgument(FunctionCall call) =>
            call.Parameters.Any(p => p is ColumnReferenceExpression column && column.ColumnType == ColumnType.Wildcard);

        /// <summary>
        /// A SELECT * inside these could pass the SSN column through under another name.
        /// </summary>
        private static bool ContainsStar(TSqlFragment fragment)
        {
            StarFinder finder = new();
            fragment.Accept(finder);
            return finder.Found;
        }
    }

    private sealed class StarFinder : TSqlFragmentVisitor
    {
        public bool Found { get; private set; }

        public override void Visit(SelectStarExpression node)
        {
            Found = true;
        }
    }
}
