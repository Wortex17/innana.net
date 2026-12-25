using Innana.Core.DummyData;
using Innana.Testkit.DummyData;

namespace Innana.Module.DummyMovieDb.Tests;

public class DummyMovieDbDumpReaderTests(DummyDataFixture dummyData)
{
    public static TheoryData<int> Generations => new(Enumerable.Range(1, DummyDataGeneratorService.GenerationCount));

    [Theory]
    [MemberData(nameof(Generations))]
    public void ReadTitles_EachGeneration_ReadsTitlesWithUniqueIds(int generation)
    {
        var titles = CreateReader(generation).ReadTitles();

        Assert.NotEmpty(titles);
        Assert.All(titles, title => Assert.False(string.IsNullOrEmpty(title["id"]) || string.IsNullOrEmpty(title["title"]), "A title has no id or title"));
        Assert.Equal(titles.Count, titles.Select(title => title["id"]).Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(Generations))]
    public void ReadTitles_EachGeneration_KeepsCommasWithinQuotedFields(int generation)
    {
        var titles = CreateReader(generation).ReadTitles();

        Assert.Contains(titles, title => title["description"].Contains(','));
    }

    [Theory]
    [MemberData(nameof(Generations))]
    public void ReadActors_EachGeneration_ReadsActorsOfAllCastIds(int generation)
    {
        var reader = CreateReader(generation);

        var actorIds = reader.ReadActors().Select(actor => actor["actor_id"]).ToHashSet();
        var castIds = reader.ReadTitles()
            .SelectMany(title => Enumerable.Range(1, 5).Select(index => title[$"actor_{index}_id"]))
            .Where(actorId => actorId != "");

        Assert.NotEmpty(actorIds);
        Assert.All(castIds, castId => Assert.Contains(castId, actorIds));
    }

    [Theory]
    [MemberData(nameof(Generations))]
    public void ReadEpisodes_EachGeneration_ReadsEpisodesOfSeriesOnly(int generation)
    {
        var reader = CreateReader(generation);

        var seriesIds = reader.ReadTitles().Where(title => title["type"] == "series").Select(title => title["id"]).ToHashSet();
        var episodes = reader.ReadEpisodes();

        Assert.NotEmpty(episodes);
        Assert.All(episodes, episode => Assert.Contains(episode["series_id"], seriesIds));
    }

    private DummyMovieDbDumpReader CreateReader(int generation) => new(dummyData.GetGenerationFolderPath(generation));
}