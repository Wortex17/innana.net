using System.IO.Abstractions;

namespace Innana.Module.DummyMovieDb;

/// <summary>
/// A title (movie or series) as read from <c>titles.csv</c> of a dummy movie database dump.
/// Only the id, type and title are required; anything else may be missing in a dump.
/// </summary>
public record DummyMovieDbDumpTitleV0(
    string Id,
    string Type,
    string Title,
    string? OriginalTitle,
    int? ReleaseYear,
    IReadOnlyList<string> Genres,
    string? Description,
    string? Tagline,
    int? RuntimeMinutes,
    string? LeadActor,
    string? CastNames,
    int? SeasonsCount,
    int? EpisodesCount);

/// <summary>
/// Reads the titles of a <c>titles.csv</c> of a dummy movie database dump.
/// </summary>
/// <remarks>
/// Reads only some of the columns by design, to simulate a dump that holds less than the truth the generator knows.
/// The other columns of the file are ignored.
/// </remarks>
public class DummyMovieDbDumpTitlesReaderV0(IFileSystem fileSystem, string filePath)
{
    public static readonly IReadOnlyList<string> ColumnNames =
    [
        "id", "type", "title", "original_title", "release_year", "genres", "description", "tagline",
        "runtime_minutes", "lead_actor", "cast_names", "seasons_count", "episodes_count",
    ];

    /// <summary>
    /// Reads the file record by record, on enumeration.
    /// </summary>
    /// <exception cref="InvalidDataException">When the file lacks one of the <see cref="ColumnNames"/> or a field is invalid</exception>
    public IEnumerable<DummyMovieDbDumpTitleV0> ReadTitles()
    {
        var csv = new DummyMovieDbDumpCsv(fileSystem, filePath);
        return csv.ReadRecords(ColumnNames, row => new DummyMovieDbDumpTitleV0(
            Id: csv.Text(row, "id"),
            Type: csv.Text(row, "type"),
            Title: csv.Text(row, "title"),
            OriginalTitle: csv.OptionalText(row, "original_title"),
            ReleaseYear: csv.OptionalInt(row, "release_year"),
            Genres: csv.List(row, "genres", '|'),
            Description: csv.OptionalText(row, "description"),
            Tagline: csv.OptionalText(row, "tagline"),
            RuntimeMinutes: csv.OptionalInt(row, "runtime_minutes"),
            LeadActor: csv.OptionalText(row, "lead_actor"),
            // Kept as is: the dump lists cast names in several formats, eg. "Theo Yamashiro, Rosa Iyengar" or "Yamashiro, Theo; Iyengar, Rosa"
            CastNames: csv.OptionalText(row, "cast_names"),
            SeasonsCount: csv.OptionalInt(row, "seasons_count"),
            EpisodesCount: csv.OptionalInt(row, "episodes_count")));
    }
}