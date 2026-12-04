using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace NineTapTour.Core.QueryPlayground;

/// <summary>
/// What kind of value a field holds; decides which conditions and totals make sense.
/// </summary>
public enum PlaygroundFieldType
{
    Text,
    Number,
    Money,
    Date,
    YesNo
}

/// <summary>
/// One column the director can show, filter, group or total.
/// </summary>
/// <param name="Key">Property name on the source's row type</param>
/// <param name="Label">Name shown to the director</param>
public sealed record PlaygroundField(string Key, string Label, PlaygroundFieldType Type)
{
    public override string ToString() => Label;
}

/// <summary>
/// A set of rows the director can report on, such as tournament entries or members.
/// </summary>
public sealed record PlaygroundSource(string Name, string Description, IReadOnlyList<PlaygroundField> Fields)
{
    public PlaygroundField? FindField(string? keyOrLabel)
    {
        if (string.IsNullOrWhiteSpace(keyOrLabel))
        {
            return null;
        }
        return Fields.FirstOrDefault(f => string.Equals(f.Key, keyOrLabel, StringComparison.OrdinalIgnoreCase))
            ?? Fields.FirstOrDefault(f => string.Equals(f.Label, keyOrLabel, StringComparison.OrdinalIgnoreCase));
    }

    public override string ToString() => Name;
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PlaygroundOperator
{
    Is,
    IsNot,
    IsMoreThan,
    IsAtLeast,
    IsLessThan,
    IsAtMost,
    Contains,
    StartsWith,
    IsBlank,
    IsNotBlank
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PlaygroundTotalFunction
{
    Count,
    Sum,
    Average,
    Highest,
    Lowest,
    AveragePerGame
}

/// <summary>
/// "Only include rows where [Field] [Operator] [Value]".
/// </summary>
public sealed class PlaygroundFilter
{
    public string Field { get; set; } = "";
    public PlaygroundOperator Operator { get; set; }
    public string Value { get; set; } = "";
}

/// <summary>
/// A total worked out for each group, such as the sum of Money Won.
/// </summary>
public sealed class PlaygroundTotal
{
    public PlaygroundTotalFunction Function { get; set; }

    /// <summary>
    /// Field to total; not used by Count or AveragePerGame.
    /// </summary>
    public string Field { get; set; } = "";
}

/// <summary>
/// A report the director builds without writing SQL. Saved as JSON.
/// </summary>
public sealed class PlaygroundQuery
{
    public string Name { get; set; } = "";
    public string Source { get; set; } = "";

    /// <summary>
    /// Columns shown when nothing is grouped or totaled. Empty shows every column.
    /// </summary>
    public List<string> Columns { get; set; } = [];
    public List<PlaygroundFilter> Filters { get; set; } = [];

    /// <summary>
    /// Rows with the same values in these fields become one row with totals.
    /// </summary>
    public List<string> GroupBy { get; set; } = [];
    public List<PlaygroundTotal> Totals { get; set; } = [];

    /// <summary>
    /// Column name (as shown in the results) to sort by.
    /// </summary>
    public string SortBy { get; set; } = "";
    public bool SortDescending { get; set; }

    /// <summary>
    /// Only show this many rows; 0 shows all.
    /// </summary>
    public int Top { get; set; }

    public bool IsSummary => GroupBy.Count > 0 || Totals.Count > 0;
}

/// <summary>
/// Plain-English names for conditions and totals, shared by the screen and the query description.
/// </summary>
public static class PlaygroundText
{
    public static string Describe(PlaygroundOperator op) => op switch
    {
        PlaygroundOperator.Is => "is",
        PlaygroundOperator.IsNot => "is not",
        PlaygroundOperator.IsMoreThan => "is more than",
        PlaygroundOperator.IsAtLeast => "is at least",
        PlaygroundOperator.IsLessThan => "is less than",
        PlaygroundOperator.IsAtMost => "is at most",
        PlaygroundOperator.Contains => "contains",
        PlaygroundOperator.StartsWith => "starts with",
        PlaygroundOperator.IsBlank => "is blank",
        PlaygroundOperator.IsNotBlank => "is not blank",
        _ => op.ToString()
    };

    public static string Describe(PlaygroundTotalFunction function) => function switch
    {
        PlaygroundTotalFunction.Count => "Number of rows",
        PlaygroundTotalFunction.Sum => "Total",
        PlaygroundTotalFunction.Average => "Average",
        PlaygroundTotalFunction.Highest => "Highest",
        PlaygroundTotalFunction.Lowest => "Lowest",
        PlaygroundTotalFunction.AveragePerGame => "Average per game",
        _ => function.ToString()
    };

    public static bool NeedsValue(PlaygroundOperator op) =>
        op is not (PlaygroundOperator.IsBlank or PlaygroundOperator.IsNotBlank);

    public static bool NeedsField(PlaygroundTotalFunction function) =>
        function is not (PlaygroundTotalFunction.Count or PlaygroundTotalFunction.AveragePerGame);

    /// <summary>
    /// The column name a total gets in the results, such as "Total Money Won".
    /// </summary>
    public static string TotalLabel(PlaygroundSource source, PlaygroundTotal total)
    {
        if (!NeedsField(total.Function))
        {
            return Describe(total.Function);
        }
        string field = source.FindField(total.Field)?.Label ?? total.Field;
        return $"{Describe(total.Function)} {field}";
    }

    /// <summary>
    /// Reads the query back as a sentence so the director can check it does what they meant.
    /// </summary>
    public static string Describe(PlaygroundSource source, PlaygroundQuery query)
    {
        string Label(string key) => source.FindField(key)?.Label ?? key;

        List<string> parts = [];
        if (query.IsSummary)
        {
            List<string> totals = [.. query.Totals.Select(t => TotalLabel(source, t))];
            string what = totals.Count > 0 ? string.Join(", ", totals) : "each group";
            string groups = query.GroupBy.Count > 0 ? $" for each {string.Join(" and ", query.GroupBy.Select(Label))}" : "";
            parts.Add($"Show {what} from {source.Name}{groups}");
        }
        else
        {
            string columns = query.Columns.Count > 0 ? string.Join(", ", query.Columns.Select(Label)) : "every column";
            parts.Add($"Show {columns} from {source.Name}");
        }

        if (query.Filters.Count > 0)
        {
            IEnumerable<string> conditions = query.Filters.Select(f => NeedsValue(f.Operator)
                ? $"{Label(f.Field)} {Describe(f.Operator)} {f.Value}"
                : $"{Label(f.Field)} {Describe(f.Operator)}");
            parts.Add("where " + string.Join(" and ", conditions));
        }

        if (!string.IsNullOrWhiteSpace(query.SortBy))
        {
            parts.Add($"sorted by {Label(query.SortBy)} ({(query.SortDescending ? "highest first" : "lowest first")})");
        }

        if (query.Top > 0)
        {
            parts.Add($"showing the top {query.Top}");
        }

        return string.Join(", ", parts) + ".";
    }
}
