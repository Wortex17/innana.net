using System.Globalization;
using System.IO.Abstractions;
using nietras.SeparatedValues;

namespace Innana.Module.DummyMovieDb;

/// <summary>
/// One CSV file of a dummy movie database dump, read with Sep.
/// Adds what the readers share on top: checking the columns they need, empty fields as null, and errors naming file, line and column.
/// </summary>
internal sealed class DummyMovieDbDumpCsv(IFileSystem fileSystem, string filePath)
{
    /// <summary>
    /// Reads the file record by record, on enumeration, without loading it as a whole.
    /// </summary>
    /// <param name="columnNames">The columns <paramref name="createRecord"/> reads; the file may hold more</param>
    /// <exception cref="InvalidDataException">When the file lacks one of <paramref name="columnNames"/> or a field is invalid</exception>
    public IEnumerable<TRecord> ReadRecords<TRecord>(IReadOnlyCollection<string> columnNames, SepReader.RowFunc<TRecord> createRecord)
    {
        using var stream = fileSystem.File.OpenRead(filePath);
        // Unescape, as fields may be quoted to hold commas and quotes, eg. "Rosenhain, Amara"
        using var reader = Sep.New(',').Reader(options => options with { Unescape = true }).From(stream);

        var missingColumnNames = columnNames.Except(reader.Header.ColNames).ToList();
        if (missingColumnNames.Count > 0)
            throw new InvalidDataException($"{filePath} lacks the columns {string.Join(", ", missingColumnNames)}.");

        foreach (var record in reader.Enumerate(createRecord))
            yield return record;
    }

    /// <exception cref="InvalidDataException">When the field is empty</exception>
    public string Text(SepReader.Row row, string columnName)
    {
        return OptionalText(row, columnName) ?? throw InvalidField(row, columnName, "is empty");
    }

    /// <returns>The field, or null if it is empty</returns>
    public string? OptionalText(SepReader.Row row, string columnName)
    {
        var col = row[columnName];
        return col.Span.IsEmpty ? null : col.ToString();
    }

    /// <returns>The items of the field split by <paramref name="separator"/>, empty if the field is empty</returns>
    public IReadOnlyList<string> List(SepReader.Row row, string columnName, char separator)
    {
        return OptionalText(row, columnName)?.Split(separator) ?? [];
    }

    /// <exception cref="InvalidDataException">When the field is neither empty nor a whole number</exception>
    public int? OptionalInt(SepReader.Row row, string columnName)
    {
        var col = row[columnName];
        if (col.Span.IsEmpty)
            return null;
        return col.TryParse<int>() ?? throw InvalidField(row, columnName, $"is not a whole number: '{col.ToString()}'");
    }

    /// <exception cref="InvalidDataException">When the field is neither empty nor a number</exception>
    public double? OptionalDouble(SepReader.Row row, string columnName)
    {
        var col = row[columnName];
        if (col.Span.IsEmpty)
            return null;
        return col.TryParse<double>() ?? throw InvalidField(row, columnName, $"is not a number: '{col.ToString()}'");
    }

    /// <exception cref="InvalidDataException">When the field is neither empty nor a date like <c>2010-03-21</c></exception>
    public DateOnly? OptionalDate(SepReader.Row row, string columnName)
    {
        var col = row[columnName];
        if (col.Span.IsEmpty)
            return null;
        if (DateOnly.TryParseExact(col.Span, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return date;
        throw InvalidField(row, columnName, $"is not a date like 2010-03-21: '{col.ToString()}'");
    }

    private InvalidDataException InvalidField(SepReader.Row row, string columnName, string problem)
    {
        return new InvalidDataException($"Field {columnName} on line {row.LineNumberFrom} of {filePath} {problem}.");
    }
}