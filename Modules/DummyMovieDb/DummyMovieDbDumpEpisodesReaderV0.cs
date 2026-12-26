using System.IO.Abstractions;

namespace Innana.Module.DummyMovieDb;

/// <summary>
/// An episode of a series as read from <c>episodes.csv</c> of a dummy movie database dump.
/// Only the id and the series id are required; anything else may be missing in a dump.
/// </summary>
public record DummyMovieDbDumpEpisodeV0(
    string Id,
    string SeriesId,
    string? SeriesTitle,
    int? SeasonNumber,
    int? EpisodeNumber,
    int? AbsoluteNumber,
    string? EpisodeCode,
    string? Title,
    DateOnly? AirDate,
    int? RuntimeMinutes,
    double? Rating,
    int? Votes);

/// <summary>
/// Reads the episodes of an <c>episodes.csv</c> of a dummy movie database dump, with all of its columns.
/// </summary>
public class DummyMovieDbDumpEpisodesReaderV0(IFileSystem fileSystem, string filePath)
{
    public static readonly IReadOnlyList<string> ColumnNames =
    [
        "episode_id", "series_id", "series_title", "season_number", "episode_number", "absolute_number",
        "episode_code", "title", "air_date", "runtime_minutes", "rating", "votes",
    ];

    /// <summary>
    /// Reads the file record by record, on enumeration.
    /// </summary>
    /// <exception cref="InvalidDataException">When the file lacks one of the <see cref="ColumnNames"/> or a field is invalid</exception>
    public IEnumerable<DummyMovieDbDumpEpisodeV0> ReadEpisodes()
    {
        var csv = new DummyMovieDbDumpCsv(fileSystem, filePath);
        return csv.ReadRecords(ColumnNames, row => new DummyMovieDbDumpEpisodeV0(
            Id: csv.Text(row, "episode_id"),
            SeriesId: csv.Text(row, "series_id"),
            SeriesTitle: csv.OptionalText(row, "series_title"),
            SeasonNumber: csv.OptionalInt(row, "season_number"),
            EpisodeNumber: csv.OptionalInt(row, "episode_number"),
            AbsoluteNumber: csv.OptionalInt(row, "absolute_number"),
            EpisodeCode: csv.OptionalText(row, "episode_code"),
            Title: csv.OptionalText(row, "title"),
            AirDate: csv.OptionalDate(row, "air_date"),
            RuntimeMinutes: csv.OptionalInt(row, "runtime_minutes"),
            Rating: csv.OptionalDouble(row, "rating"),
            Votes: csv.OptionalInt(row, "votes")));
    }
}