using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NineTapTour.Core.Data;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;

namespace NineTapTour.Core.QueryPlayground;

/// <summary>
/// A table and its columns, for the reference list beside the SQL box.
/// </summary>
public sealed record SqlTableInfo(string Name, IReadOnlyList<SqlColumnInfo> Columns);

public sealed record SqlColumnInfo(string Name, string DataType);

/// <summary>
/// Runs SQL written by the CPTC team for the advanced report screen. Only a single
/// SELECT is accepted, and it can never change data.
/// </summary>
public interface ISqlReportService
{
    /// <summary>
    /// Checks and runs the SQL. Returns the rows (at most <see cref="PlaygroundEngine.MaxRows"/>)
    /// or a plain-English reason it could not be run.
    /// </summary>
    PlaygroundResult Run(string sql);

    /// <summary>
    /// The tables a report can read and their columns, leaving out SSN.
    /// </summary>
    IReadOnlyList<SqlTableInfo> GetTables();
}

public class SqlReportService : ISqlReportService
{
    public const int CommandTimeoutSeconds = 30;

    private const string MigrationsTable = "__EFMigrationsHistory";

    private readonly IDbContextFactory<NineTapDb> dbFactory;

    public SqlReportService(IDbContextFactory<NineTapDb> dbFactory)
    {
        this.dbFactory = dbFactory;
    }

    public PlaygroundResult Run(string sql)
    {
        string? error = SqlReportValidator.Validate(sql);
        if (error != null)
        {
            return PlaygroundResult.Fail(error);
        }
        return Execute(sql);
    }

    /// <summary>
    /// Runs SQL inside a transaction that is always rolled back, so even SQL that got past
    /// the checks cannot keep any change. Internal so tests can show the rollback on its own.
    /// </summary>
    internal PlaygroundResult Execute(string sql)
    {
        try
        {
            using NineTapDb db = dbFactory.CreateDbContext();
            DbConnection connection = db.Database.GetDbConnection();
            connection.Open();
            using DbTransaction transaction = connection.BeginTransaction(IsolationLevel.ReadCommitted);
            try
            {
                using DbCommand command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = sql;
                command.CommandTimeout = CommandTimeoutSeconds;
                return ReadResults(command);
            }
            finally
            {
                transaction.Rollback();
            }
        }
        catch (SqlException ex) when (ex.Number == -2)
        {
            return PlaygroundResult.Fail($"The report took longer than {CommandTimeoutSeconds} seconds and was stopped. " +
                "Try adding conditions to narrow it down, or ask the CPTC team for help.");
        }
        catch (SqlException ex)
        {
            return PlaygroundResult.Fail($"The database could not run this SQL (line {ex.LineNumber}): {ex.Message} " +
                "Check that it was copied completely, or ask the CPTC team to look at it.");
        }
        catch (DbException ex)
        {
            return PlaygroundResult.Fail("The database could not run this SQL: " + ex.Message);
        }
    }

    private static PlaygroundResult ReadResults(DbCommand command)
    {
        DataTable table = new("Report");
        bool truncated = false;

        using (DbDataReader reader = command.ExecuteReader())
        {
            // Columns that are kept, with where each one comes from in the reader
            List<int> sourceOrdinals = [];
            List<bool> isBinary = [];
            HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < reader.FieldCount; i++)
            {
                string name = reader.GetName(i);
                if (SqlReportValidator.IsHiddenName(name))
                {
                    continue;
                }

                Type type = reader.GetFieldType(i);
                bool binary = type == typeof(byte[]);
                table.Columns.Add(UniqueName(names, name, i), binary ? typeof(string) : type);
                sourceOrdinals.Add(i);
                isBinary.Add(binary);
            }

            object[] values = new object[sourceOrdinals.Count];
            while (reader.Read())
            {
                if (table.Rows.Count >= PlaygroundEngine.MaxRows)
                {
                    truncated = true;
                    // Stop the server sending the rest instead of reading through it on close
                    command.Cancel();
                    break;
                }
                for (int c = 0; c < sourceOrdinals.Count; c++)
                {
                    object value = reader.GetValue(sourceOrdinals[c]);
                    values[c] = isBinary[c] && value is byte[] bytes ? "0x" + Convert.ToHexString(bytes) : value;
                }
                table.Rows.Add(values);
            }
        }

        return new PlaygroundResult { Table = table, Truncated = truncated };
    }

    /// <summary>
    /// A grid needs every column name to be different and not blank, so "SELECT COUNT(*), a.Id, b.Id"
    /// gets Column1, Id and Id2.
    /// </summary>
    private static string UniqueName(HashSet<string> names, string name, int ordinal)
    {
        string baseName = string.IsNullOrWhiteSpace(name) ? $"Column{ordinal + 1}" : name;
        string unique = baseName;
        for (int n = 2; !names.Add(unique); n++)
        {
            unique = baseName + n;
        }
        return unique;
    }

    public IReadOnlyList<SqlTableInfo> GetTables()
    {
        using NineTapDb db = dbFactory.CreateDbContext();
        DbConnection connection = db.Database.GetDbConnection();
        connection.Open();
        using DbCommand command = connection.CreateCommand();
        command.CommandText =
            "SELECT c.TABLE_NAME, c.COLUMN_NAME, c.DATA_TYPE " +
            "FROM INFORMATION_SCHEMA.COLUMNS c " +
            "JOIN INFORMATION_SCHEMA.TABLES t ON t.TABLE_SCHEMA = c.TABLE_SCHEMA AND t.TABLE_NAME = c.TABLE_NAME " +
            "WHERE t.TABLE_TYPE = 'BASE TABLE' " +
            "ORDER BY c.TABLE_NAME, c.ORDINAL_POSITION";
        command.CommandTimeout = CommandTimeoutSeconds;

        List<(string Table, SqlColumnInfo Column)> rows = [];
        using (DbDataReader reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                string tableName = reader.GetString(0);
                string columnName = reader.GetString(1);
                if (tableName == MigrationsTable || SqlReportValidator.IsHiddenName(columnName))
                {
                    continue;
                }
                rows.Add((tableName, new SqlColumnInfo(columnName, reader.GetString(2))));
            }
        }

        return [.. rows.GroupBy(r => r.Table)
            .Select(g => new SqlTableInfo(g.Key, [.. g.Select(r => r.Column)]))];
    }
}
