using System.Text;
using Microsoft.VisualBasic.FileIO;

namespace Innana.Module.DummyMovieDb;

/// <summary>
/// Reads the CSV files of one generation of the dummy movie/series data, as written by <c>tools/datagen/generate_dummymoviedb_data.py</c>.
/// Each record is returned as its fields by column name, all as text, with empty text for empty fields.
/// </summary>
/// <remarks>
/// A stub to get at the data; it neither validates the files nor turns records into DataShards yet.
/// Reads the whole file on each call.
/// </remarks>
public class DummyMovieDbDumpReader
{
    public const string TitlesFileName = "titles.csv";
    public const string ActorsFileName = "actors.csv";
    public const string EpisodesFileName = "episodes.csv";

    /// <returns>The folder of the generation, eg. <c>dummydata/seed42/gen2</c></returns>
    public string GenerationFolderPath { get; }

    public DummyMovieDbDumpReader(string generationFolderPath)
    {
        GenerationFolderPath = generationFolderPath;
    }

    public IReadOnlyList<IReadOnlyDictionary<string, string>> ReadTitles() => ReadRecords(TitlesFileName);

    public IReadOnlyList<IReadOnlyDictionary<string, string>> ReadActors() => ReadRecords(ActorsFileName);

    public IReadOnlyList<IReadOnlyDictionary<string, string>> ReadEpisodes() => ReadRecords(EpisodesFileName);

    /// <summary>
    /// Reads all records of the given file of the generation, keyed by the column names of its header line.
    /// </summary>
    /// <exception cref="FileNotFoundException">When the generation has no such file</exception>
    /// <exception cref="InvalidDataException">When the file has no header line, or a record has another number of fields than the header</exception>
    public IReadOnlyList<IReadOnlyDictionary<string, string>> ReadRecords(string fileName)
    {
        var filePath = Path.Combine(GenerationFolderPath, fileName);
        // Fields may hold commas and quotes, eg. "Rosenhain, Amara", so a plain split by comma is not enough
        using var parser = new TextFieldParser(filePath, Encoding.UTF8);
        parser.SetDelimiters(",");
        parser.HasFieldsEnclosedInQuotes = true;
        parser.TrimWhiteSpace = false;

        var columnNames = parser.ReadFields() ?? throw new InvalidDataException($"{filePath} has no header line.");
        var records = new List<IReadOnlyDictionary<string, string>>();
        while (parser.ReadFields() is { } fields)
        {
            if (fields.Length != columnNames.Length)
                throw new InvalidDataException($"Record {records.Count + 1} of {filePath} has {fields.Length} fields, but the header has {columnNames.Length}.");
            records.Add(columnNames.Zip(fields).ToDictionary(pair => pair.First, pair => pair.Second));
        }
        return records;
    }
}