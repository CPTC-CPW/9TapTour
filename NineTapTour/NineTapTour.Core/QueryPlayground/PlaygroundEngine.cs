using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace NineTapTour.Core.QueryPlayground;

/// <summary>
/// The outcome of running a playground query: a table of results or a plain-English error.
/// </summary>
public sealed class PlaygroundResult
{
    public DataTable? Table { get; init; }
    public string? Error { get; init; }

    /// <summary>
    /// True when there were more rows than <see cref="PlaygroundEngine.MaxRows"/> and only the first ones are shown.
    /// </summary>
    public bool Truncated { get; init; }

    public bool Succeeded => Error == null;

    public static PlaygroundResult Fail(string error) => new() { Error = error };
}

/// <summary>
/// Runs a <see cref="PlaygroundQuery"/> against any queryable set of rows. Conditions are
/// built as expressions so a database query applies them in SQL; grouping and totals are
/// worked out in memory. Nothing here can change data.
/// </summary>
public static class PlaygroundEngine
{
    /// <summary>
    /// Most detail rows shown at once, so a query with no conditions stays quick.
    /// </summary>
    public const int MaxRows = 20000;

    /// <summary>
    /// Checks the query before running it. Returns null when it is fine.
    /// </summary>
    public static string? Validate(PlaygroundSource source, PlaygroundQuery query)
    {
        foreach (string column in query.Columns.Concat(query.GroupBy))
        {
            if (source.FindField(column) == null)
            {
                return $"\"{column}\" is not a column in {source.Name}.";
            }
        }

        foreach (PlaygroundFilter filter in query.Filters)
        {
            PlaygroundField? field = source.FindField(filter.Field);
            if (field == null)
            {
                return $"Pick a column for every condition (\"{filter.Field}\" is not a column in {source.Name}).";
            }
            if (!AllowedOperators(field.Type).Contains(filter.Operator))
            {
                return $"\"{PlaygroundText.Describe(filter.Operator)}\" does not work with {field.Label}.";
            }
            if (PlaygroundText.NeedsValue(filter.Operator) && !TryParseValue(field.Type, filter.Value, out _))
            {
                return field.Type switch
                {
                    PlaygroundFieldType.Number => $"{field.Label} needs a number, not \"{filter.Value}\".",
                    PlaygroundFieldType.Money => $"{field.Label} needs a dollar amount, not \"{filter.Value}\".",
                    PlaygroundFieldType.Date => $"{field.Label} needs a date such as 6/15/2026, not \"{filter.Value}\".",
                    PlaygroundFieldType.YesNo => $"{field.Label} needs Yes or No, not \"{filter.Value}\".",
                    _ => $"Enter a value for {field.Label}."
                };
            }
        }

        foreach (PlaygroundTotal total in query.Totals)
        {
            if (total.Function == PlaygroundTotalFunction.AveragePerGame)
            {
                if (source.FindField(nameof(EntryRow.ScratchPins)) == null || source.FindField(nameof(EntryRow.GamesBowled)) == null)
                {
                    return $"Average per game only works with {PlaygroundSources.EntriesName}.";
                }
                continue;
            }
            if (!PlaygroundText.NeedsField(total.Function))
            {
                continue;
            }
            PlaygroundField? field = source.FindField(total.Field);
            if (field == null)
            {
                return $"Pick a column for the \"{PlaygroundText.Describe(total.Function)}\" total.";
            }
            bool numeric = field.Type is PlaygroundFieldType.Number or PlaygroundFieldType.Money;
            bool ordered = numeric || field.Type == PlaygroundFieldType.Date;
            if ((total.Function is PlaygroundTotalFunction.Sum or PlaygroundTotalFunction.Average && !numeric)
                || (total.Function is PlaygroundTotalFunction.Highest or PlaygroundTotalFunction.Lowest && !ordered))
            {
                return $"Can't work out the {PlaygroundText.Describe(total.Function).ToLowerInvariant()} of {field.Label}.";
            }
        }

        if (query.Top < 0)
        {
            return "Show top must be 0 (all rows) or more.";
        }

        // Detail rows can be sorted by any column; summaries only by a column they show
        bool canSort = query.IsSummary
            ? OutputColumns(source, query).Contains(query.SortBy, StringComparer.OrdinalIgnoreCase)
            : source.FindField(query.SortBy) != null;
        if (!string.IsNullOrWhiteSpace(query.SortBy) && !canSort)
        {
            return $"Can't sort by \"{query.SortBy}\" because it is not one of the columns shown.";
        }

        return null;
    }

    /// <summary>
    /// The conditions that make sense for a type of column.
    /// </summary>
    public static IReadOnlyList<PlaygroundOperator> AllowedOperators(PlaygroundFieldType type) => type switch
    {
        PlaygroundFieldType.Text =>
        [
            PlaygroundOperator.Is, PlaygroundOperator.IsNot, PlaygroundOperator.Contains, PlaygroundOperator.StartsWith,
            PlaygroundOperator.IsBlank, PlaygroundOperator.IsNotBlank
        ],
        PlaygroundFieldType.YesNo => [PlaygroundOperator.Is],
        _ =>
        [
            PlaygroundOperator.Is, PlaygroundOperator.IsNot, PlaygroundOperator.IsMoreThan, PlaygroundOperator.IsAtLeast,
            PlaygroundOperator.IsLessThan, PlaygroundOperator.IsAtMost, PlaygroundOperator.IsBlank, PlaygroundOperator.IsNotBlank
        ],
    };

    /// <summary>
    /// The column names the results will have, in order.
    /// </summary>
    public static List<string> OutputColumns(PlaygroundSource source, PlaygroundQuery query)
    {
        if (query.IsSummary)
        {
            return
            [
                .. query.GroupBy.Select(g => source.FindField(g)?.Label ?? g),
                .. query.Totals.Select(t => PlaygroundText.TotalLabel(source, t)).Distinct()
            ];
        }
        return [.. DetailFields(source, query).Select(f => f.Label)];
    }

    public static PlaygroundResult Run<TRow>(IQueryable<TRow> rows, PlaygroundSource source, PlaygroundQuery query)
    {
        string? error = Validate(source, query);
        if (error != null)
        {
            return PlaygroundResult.Fail(error);
        }

        foreach (PlaygroundFilter filter in query.Filters)
        {
            rows = rows.Where(BuildPredicate<TRow>(source.FindField(filter.Field)!, filter));
        }

        return query.IsSummary ? RunSummary(rows, source, query) : RunDetail(rows, source, query);
    }

    private static List<PlaygroundField> DetailFields(PlaygroundSource source, PlaygroundQuery query) =>
        query.Columns.Count > 0 ? [.. query.Columns.Select(c => source.FindField(c)!)] : [.. source.Fields];

    private static PlaygroundResult RunDetail<TRow>(IQueryable<TRow> rows, PlaygroundSource source, PlaygroundQuery query)
    {
        List<PlaygroundField> fields = DetailFields(source, query);

        PlaygroundField? sortField = source.FindField(query.SortBy);
        if (sortField != null)
        {
            rows = OrderBy(rows, sortField.Key, query.SortDescending);
        }

        int limit = query.Top > 0 ? Math.Min(query.Top, MaxRows) : MaxRows;
        List<TRow> list = [.. rows.Take(limit + 1)];
        bool truncated = list.Count > limit && (query.Top == 0 || query.Top > MaxRows);
        if (list.Count > limit)
        {
            list.RemoveAt(list.Count - 1);
        }

        DataTable table = new("Results");
        List<PropertyInfo> properties = [];
        foreach (PlaygroundField field in fields)
        {
            PropertyInfo property = typeof(TRow).GetProperty(field.Key)!;
            properties.Add(property);
            table.Columns.Add(field.Label, ColumnType(field, property.PropertyType));
        }

        foreach (TRow row in list)
        {
            table.Rows.Add([.. properties.Select((p, i) => ToCell(fields[i], p.GetValue(row)))]);
        }

        return new PlaygroundResult { Table = table, Truncated = truncated };
    }

    private static PlaygroundResult RunSummary<TRow>(IQueryable<TRow> rows, PlaygroundSource source, PlaygroundQuery query)
    {
        List<TRow> list = [.. rows];

        List<(PlaygroundField Field, PropertyInfo Property)> groupFields =
            [.. query.GroupBy.Select(g => source.FindField(g)!).Select(f => (f, typeof(TRow).GetProperty(f.Key)!))];

        // One total per output column; asking for the same total twice shows it once
        List<PlaygroundTotal> totals = [.. query.Totals
            .GroupBy(t => PlaygroundText.TotalLabel(source, t), StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())];

        DataTable table = new("Results");
        foreach ((PlaygroundField field, PropertyInfo property) in groupFields)
        {
            table.Columns.Add(field.Label, ColumnType(field, property.PropertyType));
        }
        foreach (PlaygroundTotal total in totals)
        {
            table.Columns.Add(PlaygroundText.TotalLabel(source, total), TotalType(source, total));
        }

        IEnumerable<IGrouping<string, TRow>> groups = groupFields.Count == 0
            ? list.GroupBy(_ => "")
            : list.GroupBy(r => string.Join("\u001F", groupFields.Select(g => Convert.ToString(g.Property.GetValue(r), CultureInfo.InvariantCulture))));

        foreach (IGrouping<string, TRow> group in groups)
        {
            TRow first = group.First();
            List<object?> cells = [.. groupFields.Select(g => ToCell(g.Field, g.Property.GetValue(first)))];
            cells.AddRange(totals.Select(t => ComputeTotal(source, t, group.ToList())));
            table.Rows.Add([.. cells.Select(c => c ?? DBNull.Value)]);
        }

        // A total over no rows still shows one row of zeros
        if (groupFields.Count == 0 && table.Rows.Count == 0)
        {
            table.Rows.Add([.. totals.Select(t => ComputeTotal<TRow>(source, t, []) ?? DBNull.Value)]);
        }

        if (!string.IsNullOrWhiteSpace(query.SortBy))
        {
            DataView view = table.DefaultView;
            view.Sort = $"[{query.SortBy.Replace("]", "\\]")}] {(query.SortDescending ? "DESC" : "ASC")}";
            table = view.ToTable();
        }

        if (query.Top > 0)
        {
            while (table.Rows.Count > query.Top)
            {
                table.Rows.RemoveAt(table.Rows.Count - 1);
            }
        }

        return new PlaygroundResult { Table = table };
    }

    private static object? ComputeTotal<TRow>(PlaygroundSource source, PlaygroundTotal total, List<TRow> rows)
    {
        if (total.Function == PlaygroundTotalFunction.Count)
        {
            return rows.Count;
        }

        if (total.Function == PlaygroundTotalFunction.AveragePerGame)
        {
            PropertyInfo pins = typeof(TRow).GetProperty(nameof(EntryRow.ScratchPins))!;
            PropertyInfo games = typeof(TRow).GetProperty(nameof(EntryRow.GamesBowled))!;
            int pinTotal = rows.Sum(r => Convert.ToInt32(pins.GetValue(r)));
            int gameTotal = rows.Sum(r => Convert.ToInt32(games.GetValue(r)));
            return gameTotal == 0 ? 0m : Math.Round((decimal)pinTotal / gameTotal, 2);
        }

        PlaygroundField field = source.FindField(total.Field)!;
        PropertyInfo property = typeof(TRow).GetProperty(field.Key)!;
        List<object> values = [.. rows.Select(r => property.GetValue(r)).Where(v => v != null).Select(v => v!)];

        if (field.Type == PlaygroundFieldType.Date)
        {
            List<DateTime> dates = [.. values.Cast<DateTime>()];
            if (dates.Count == 0)
            {
                return null;
            }
            return total.Function == PlaygroundTotalFunction.Highest ? dates.Max() : dates.Min();
        }

        List<decimal> numbers = [.. values.Select(v => Convert.ToDecimal(v, CultureInfo.InvariantCulture))];
        return total.Function switch
        {
            PlaygroundTotalFunction.Sum => numbers.Sum(),
            PlaygroundTotalFunction.Average => numbers.Count == 0 ? null : Math.Round(numbers.Average(), 2),
            PlaygroundTotalFunction.Highest => numbers.Count == 0 ? null : numbers.Max(),
            PlaygroundTotalFunction.Lowest => numbers.Count == 0 ? null : numbers.Min(),
            _ => null
        };
    }

    private static Type TotalType(PlaygroundSource source, PlaygroundTotal total)
    {
        if (total.Function == PlaygroundTotalFunction.Count)
        {
            return typeof(int);
        }
        if (total.Function == PlaygroundTotalFunction.AveragePerGame)
        {
            return typeof(decimal);
        }
        return source.FindField(total.Field)?.Type == PlaygroundFieldType.Date ? typeof(DateTime) : typeof(decimal);
    }

    private static Type ColumnType(PlaygroundField field, Type propertyType) => field.Type switch
    {
        PlaygroundFieldType.YesNo => typeof(string),
        PlaygroundFieldType.Text => typeof(string),
        _ => Nullable.GetUnderlyingType(propertyType) ?? propertyType
    };

    private static object ToCell(PlaygroundField field, object? value)
    {
        if (value == null)
        {
            return DBNull.Value;
        }
        if (field.Type == PlaygroundFieldType.YesNo)
        {
            return (bool)value ? "Yes" : "No";
        }
        return value;
    }

    /// <summary>
    /// Reads what the director typed for a condition as the column's kind of value.
    /// </summary>
    public static bool TryParseValue(PlaygroundFieldType type, string? text, out object? value)
    {
        text = (text ?? "").Trim();
        value = null;
        switch (type)
        {
            case PlaygroundFieldType.Text:
                value = text;
                return text.Length > 0;
            case PlaygroundFieldType.Number:
            case PlaygroundFieldType.Money:
                if (decimal.TryParse(text.Replace("$", "").Replace(",", ""), NumberStyles.Number, CultureInfo.CurrentCulture, out decimal number))
                {
                    value = number;
                    return true;
                }
                return false;
            case PlaygroundFieldType.Date:
                if (DateTime.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.None, out DateTime date))
                {
                    value = date.Date;
                    return true;
                }
                return false;
            case PlaygroundFieldType.YesNo:
                string lower = text.ToLowerInvariant();
                if (lower is "yes" or "y" or "true")
                {
                    value = true;
                    return true;
                }
                if (lower is "no" or "n" or "false")
                {
                    value = false;
                    return true;
                }
                return false;
            default:
                return false;
        }
    }

    private static Expression<Func<TRow, bool>> BuildPredicate<TRow>(PlaygroundField field, PlaygroundFilter filter)
    {
        ParameterExpression row = Expression.Parameter(typeof(TRow), "row");
        MemberExpression property = Expression.Property(row, field.Key);
        Type propertyType = property.Type;
        bool canBeNull = !propertyType.IsValueType || Nullable.GetUnderlyingType(propertyType) != null;
        Expression nullConstant = canBeNull ? Expression.Constant(null, propertyType) : Expression.Default(propertyType);

        if (filter.Operator is PlaygroundOperator.IsBlank or PlaygroundOperator.IsNotBlank)
        {
            Expression blank = !canBeNull
                ? Expression.Constant(false)
                : propertyType == typeof(string)
                    ? Expression.OrElse(Expression.Equal(property, nullConstant), Expression.Equal(property, Expression.Constant("")))
                    : Expression.Equal(property, nullConstant);
            Expression body = filter.Operator == PlaygroundOperator.IsBlank ? blank : Expression.Not(blank);
            return Expression.Lambda<Func<TRow, bool>>(body, row);
        }

        TryParseValue(field.Type, filter.Value, out object? parsed);

        if (field.Type == PlaygroundFieldType.Text)
        {
            Expression text = Expression.Constant((string)parsed!, typeof(string));
            Expression notNull = Expression.NotEqual(property, nullConstant);
            Expression body = filter.Operator switch
            {
                PlaygroundOperator.Is => Expression.Equal(property, text),
                PlaygroundOperator.IsNot => Expression.OrElse(Expression.Equal(property, nullConstant), Expression.NotEqual(property, text)),
                PlaygroundOperator.Contains => Expression.AndAlso(notNull,
                    Expression.Call(property, typeof(string).GetMethod(nameof(string.Contains), [typeof(string)])!, text)),
                PlaygroundOperator.StartsWith => Expression.AndAlso(notNull,
                    Expression.Call(property, typeof(string).GetMethod(nameof(string.StartsWith), [typeof(string)])!, text)),
                _ => throw new InvalidOperationException($"{filter.Operator} does not apply to text.")
            };
            return Expression.Lambda<Func<TRow, bool>>(body, row);
        }

        Type underlying = Nullable.GetUnderlyingType(propertyType) ?? propertyType;

        if (field.Type == PlaygroundFieldType.Date && filter.Operator is PlaygroundOperator.Is or PlaygroundOperator.IsNot
            or PlaygroundOperator.IsMoreThan or PlaygroundOperator.IsAtMost)
        {
            // A date means the whole day: "is 6/15/2026" matches any time that day
            DateTime day = (DateTime)parsed!;
            Expression start = Expression.Constant(day, propertyType);
            Expression nextDay = Expression.Constant(day.AddDays(1), propertyType);
            Expression body = filter.Operator switch
            {
                PlaygroundOperator.Is => Expression.AndAlso(Expression.GreaterThanOrEqual(property, start), Expression.LessThan(property, nextDay)),
                PlaygroundOperator.IsNot => Expression.Not(Expression.AndAlso(Expression.GreaterThanOrEqual(property, start), Expression.LessThan(property, nextDay))),
                PlaygroundOperator.IsMoreThan => Expression.GreaterThanOrEqual(property, nextDay),
                _ => Expression.LessThan(property, nextDay),
            };
            return Expression.Lambda<Func<TRow, bool>>(body, row);
        }

        object converted = underlying == typeof(bool) || underlying == typeof(DateTime)
            ? parsed!
            : Convert.ChangeType(parsed!, underlying, CultureInfo.InvariantCulture);
        Expression constant = Expression.Constant(converted, propertyType);

        Expression comparison = filter.Operator switch
        {
            PlaygroundOperator.Is => Expression.Equal(property, constant),
            PlaygroundOperator.IsNot => canBeNull
                ? Expression.OrElse(Expression.Equal(property, nullConstant), Expression.NotEqual(property, constant))
                : Expression.NotEqual(property, constant),
            PlaygroundOperator.IsMoreThan => Expression.GreaterThan(property, constant),
            PlaygroundOperator.IsAtLeast => Expression.GreaterThanOrEqual(property, constant),
            PlaygroundOperator.IsLessThan => Expression.LessThan(property, constant),
            PlaygroundOperator.IsAtMost => Expression.LessThanOrEqual(property, constant),
            _ => throw new InvalidOperationException($"{filter.Operator} does not apply to {field.Label}.")
        };
        return Expression.Lambda<Func<TRow, bool>>(comparison, row);
    }

    private static IQueryable<TRow> OrderBy<TRow>(IQueryable<TRow> rows, string key, bool descending)
    {
        ParameterExpression row = Expression.Parameter(typeof(TRow), "row");
        MemberExpression property = Expression.Property(row, key);
        LambdaExpression selector = Expression.Lambda(property, row);
        string method = descending ? nameof(Queryable.OrderByDescending) : nameof(Queryable.OrderBy);
        MethodCallExpression call = Expression.Call(typeof(Queryable), method, [typeof(TRow), property.Type],
            rows.Expression, Expression.Quote(selector));
        return rows.Provider.CreateQuery<TRow>(call);
    }
}
