using System.IO.Abstractions;

namespace Innana.Module.DummyMovieDb;

/// <summary>
/// An actor as read from <c>actors.csv</c> of a dummy movie database dump.
/// Only the id and name are required; anything else may be missing in a dump.
/// </summary>
public record DummyMovieDbDumpActorV0(
    string Id,
    string Name,
    string? SortName,
    DateOnly? BirthDate,
    int? BirthYear,
    int? DeathYear,
    string? Gender,
    string? Nationality,
    string? CountryCode);

/// <summary>
/// Reads the actors of an <c>actors.csv</c> of a dummy movie database dump.
/// </summary>
/// <remarks>
/// Leaves out popularity and title_count by design, to simulate a dump that holds less than the truth the generator knows.
/// </remarks>
public class DummyMovieDbDumpActorsReaderV0(IFileSystem fileSystem, string filePath)
{
    public static readonly IReadOnlyList<string> ColumnNames =
    [
        "actor_id", "name", "sort_name", "birth_date", "birth_year", "death_year", "gender", "nationality", "country_code",
    ];

    /// <summary>
    /// Reads the file record by record, on enumeration.
    /// </summary>
    /// <exception cref="InvalidDataException">When the file lacks one of the <see cref="ColumnNames"/> or a field is invalid</exception>
    public IEnumerable<DummyMovieDbDumpActorV0> ReadActors()
    {
        var csv = new DummyMovieDbDumpCsv(fileSystem, filePath);
        return csv.ReadRecords(ColumnNames, row => new DummyMovieDbDumpActorV0(
            Id: csv.Text(row, "actor_id"),
            Name: csv.Text(row, "name"),
            SortName: csv.OptionalText(row, "sort_name"),
            BirthDate: csv.OptionalDate(row, "birth_date"),
            BirthYear: csv.OptionalInt(row, "birth_year"),
            DeathYear: csv.OptionalInt(row, "death_year"),
            Gender: csv.OptionalText(row, "gender"),
            Nationality: csv.OptionalText(row, "nationality"),
            CountryCode: csv.OptionalText(row, "country_code")));
    }
}