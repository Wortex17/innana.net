using System.IO.Abstractions;
using System.Security.Cryptography;
using System.Text.Json;

namespace Innana.Module.DummyMovieDb;

public class DummyMovieDbBulkSource
{
    /// <summary>
    /// The displayable name of this source
    /// </summary>
    public required string Name { get; set; }
    /// <summary>
    /// The resource/file path of this source
    /// </summary>
    public required string Path { get; set; }
    /// <summary>
    /// The canonical id of the metadata provider behind this source, ie. 'tmdb' or 'soundcloud'
    /// </summary>
    public required string DataProviderId { get; set; }
    /// <summary>
    /// The canonical id of the module/disocvery service that found this source, ie. 'innana.dummymoviedb'
    /// </summary>
    public required string DiscovererId { get; set; }
}

/// <summary>
/// A store containing queryable data from a bulk source, once built
/// </summary>
public class DummyMovieDbBulkStore
{
    /// <summary>
    /// The displayable name of this store
    /// </summary>
    public required string Name { get; set; }
    public required DummyMovieDbBulkSource Source { get; set; }
    /// <summary>
    /// The canonical id of the metadata provider behind this store, ie. 'tmdb' or 'soundcloud'
    /// </summary>
    public required string ProviderId { get; set; }
    /// <summary>
    /// The fully qualified id of the store builder behind this store, usually with a version specifier
    /// ie. 'innana.moviedb.movies.v1'
    /// </summary>
    public required string StoreBuilderId { get; set; }
    /// <summary>
    /// Whether this store was built, and whether it still fits its builder and source
    /// </summary>
    public DummyMovieDbBulkStoreBuildState BuildState { get; set; } = DummyMovieDbBulkStoreBuildState.Unbuilt;
    /// <summary>
    /// The database file of this store, once built, also when out of sync
    /// </summary>
    public string? DatabaseFilePath { get; set; }
    /// <summary>
    /// The manifest file of this store, once built, also when out of sync
    /// </summary>
    public string? ManifestFilePath { get; set; }
}

public enum DummyMovieDbBulkStoreBuildState
{
    /// <summary>
    /// Never built, or the build did not finish
    /// </summary>
    Unbuilt,
    /// <summary>
    /// Built by this store builder from the source files as they are now, so it is loadable
    /// </summary>
    Built,
    /// <summary>
    /// Built, but by another store builder or version, or the source files changed since, or its manifest is unreadable.
    /// Needs a rebuild before it is loaded.
    /// </summary>
    OutOfSync,
}

public static class DummyMovieDbBulkStoreBuildStateExtensions
{
    extension(DummyMovieDbBulkStoreBuildState buildState)
    {
        /// <summary>
        /// True if the store is <see cref="DummyMovieDbBulkStoreBuildState.Built"/>, so it is loadable
        /// </summary>
        public bool IsBuilt => buildState == DummyMovieDbBulkStoreBuildState.Built;
    }
}

/// <summary>
/// Describes a built bulk store and the source files it was built from.
/// Written into the store folder as the last step of building, so a store folder without one is unfinished.
/// </summary>
public record DummyMovieDbBulkStoreManifest(
    string StoreBuilderId,
    string ProviderId,
    string SourceName,
    DateTimeOffset BuiltAt,
    string DatabaseFileName,
    IReadOnlyList<DummyMovieDbBulkStoreManifest.SourceFile> SourceFiles)
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    /// <param name="Name">The file name within the bulk source folder</param>
    /// <param name="Exists">Whether the file was there when the store was built</param>
    /// <param name="Length">The length of the file in bytes, 0 if it is missing</param>
    /// <param name="QuickHash">SHA-256 of the length, the first and the last 64 KiB of the file, null if it is missing</param>
    public record SourceFile(string Name, bool Exists, long Length, string? QuickHash);
}

public class DummyMovieDbBulkSourceDiscoverer(IFileSystem fileSystem, string discoveryRoot)
{
    public const string DataProviderId = "dummymoviedb";
    public const string DiscovererId = "innana.dummymoviedb";
    
    public async Task<List<DummyMovieDbBulkSource>> DiscoverBulkSources()
    {
        List<DummyMovieDbBulkSource> discoveredSources = new List<DummyMovieDbBulkSource>();
        var discoveryRootDir = fileSystem.DirectoryInfo.New(discoveryRoot);
        if (discoveryRootDir.Exists)
        {
            foreach (var potentialBulkSourceDir in discoveryRootDir.GetDirectories()
                         .OrderBy(directory => directory.Name, StringComparer.Ordinal))
            {
                discoveredSources.Add(new DummyMovieDbBulkSource()
                {
                    Name = potentialBulkSourceDir.Name,
                    Path = potentialBulkSourceDir.FullName,
                    DataProviderId = "dummymoviedb",
                    DiscovererId = "innana.dummymoviedb",
                });
            }
        }
        return discoveredSources;
    }
}

/// <summary>
/// Discovers potential readable dumps in a search directory.
/// </summary>
public class DummyMovieDbDumpDiscoveryService(IFileSystem fileSystem)
{
    public void ConfigureDiscoveryRoot(string discoveryRoot)
    {
        _discoveryRoot = discoveryRoot;
    }
    
    public async Task<List<DummyMovieDbBulkSource>> DiscoverBulkSources()
    {
        if (string.IsNullOrEmpty(_discoveryRoot))
            return [];
        var discoverer = new DummyMovieDbBulkSourceDiscoverer(fileSystem, _discoveryRoot);
        return await discoverer.DiscoverBulkSources();
    }
    
    private string? _discoveryRoot = null;
}

public class DummyMovieDbBulkStoreProvider(IFileSystem fileSystem)
{
    public const string DataProviderId = "dummymoviedb";
    public const string StoreBuilderVersion = "v0";
    public const string StoreBuilderId = "innana.dummymoviedb.bulkstore."+StoreBuilderVersion;
    public const string StoreManifestFileName = "manifest.json";
    public const string StoreDatabaseFileName = "store.db";

    public async Task<List<DummyMovieDbBulkStore>> DiscoverBulkStores(List<DummyMovieDbBulkSource> bulkSources)
    {
        if(bulkSources.Count == 0)
            return [];
        
        var result = new List<DummyMovieDbBulkStore>();
        foreach (var bulkSource in bulkSources)
        {
            var bulkStore = await DiscoverBulkStoreForSource(bulkSource);
            if(bulkStore != null)
                result.Add(bulkStore);
        }
        return result;
    }

    public async Task BuildBulkStore(DummyMovieDbBulkStore bulkStore, CancellationToken cancellationToken = default)
    {
        if(bulkStore.BuildState.IsBuilt)
            return;
        if(bulkStore.StoreBuilderId != StoreBuilderId)
            return;
        
        var bulkSourceDir = fileSystem.DirectoryInfo.New(bulkStore.Source.Path);
        
        //Check existing source files
        var sourceTitlesFile = bulkSourceDir.File("titles.csv");
        var sourceActorsFile = bulkSourceDir.File("actors.csv");
        var sourceEpisodesFile = bulkSourceDir.File("episodes.csv");
        
        if(!sourceTitlesFile.Exists && !sourceActorsFile.Exists && !sourceEpisodesFile.Exists)
            return; // No usable source exists

        var sourceFiles = await DescribeSourceFiles([sourceTitlesFile, sourceActorsFile, sourceEpisodesFile], cancellationToken);

        // Read before the old store is replaced, so a dump that fails to read leaves it as it is.
        // The records are dropped for now, until they go into the database.
        if (sourceTitlesFile.Exists)
            NoOpRecords(new DummyMovieDbDumpTitlesReaderV0(fileSystem, sourceTitlesFile.FullName).ReadTitles(), cancellationToken);
        if (sourceActorsFile.Exists)
            NoOpRecords(new DummyMovieDbDumpActorsReaderV0(fileSystem, sourceActorsFile.FullName).ReadActors(), cancellationToken);
        if (sourceEpisodesFile.Exists)
            NoOpRecords(new DummyMovieDbDumpEpisodesReaderV0(fileSystem, sourceEpisodesFile.FullName).ReadEpisodes(), cancellationToken);

        // Leftovers of a build that did not finish, or the out of sync store this one replaces
        var storeDir = bulkSourceDir.SubDirectory(StoreBuilderId);
        if (storeDir.Exists)
            storeDir.Delete(recursive: true);
        storeDir.Create();

        // Empty for now, until the records go into it
        var databaseFile = storeDir.File(StoreDatabaseFileName);
        await using (databaseFile.Create())
        {
        }

        var manifest = new DummyMovieDbBulkStoreManifest(
            StoreBuilderId, DataProviderId, bulkStore.Source.Name, DateTimeOffset.UtcNow, StoreDatabaseFileName, sourceFiles);
        var manifestFile = storeDir.File(StoreManifestFileName);
        await using (var manifestStream = manifestFile.Create())
            await JsonSerializer.SerializeAsync(manifestStream, manifest, DummyMovieDbBulkStoreManifest.JsonOptions, cancellationToken);

        bulkStore.DatabaseFilePath = databaseFile.FullName;
        bulkStore.ManifestFilePath = manifestFile.FullName;
        bulkStore.BuildState = DummyMovieDbBulkStoreBuildState.Built;
    }

    private static void NoOpRecords<TRecord>(IEnumerable<TRecord> records, CancellationToken cancellationToken)
    {
        //DO nothing but read for now
        foreach (var _ in records)
            cancellationToken.ThrowIfCancellationRequested();
    }

    private static async Task<List<DummyMovieDbBulkStoreManifest.SourceFile>> DescribeSourceFiles(IFileInfo[] files, CancellationToken cancellationToken)
    {
        var sourceFiles = new List<DummyMovieDbBulkStoreManifest.SourceFile>();
        foreach (var file in files)
            sourceFiles.Add(await DescribeSourceFile(file, cancellationToken));
        return sourceFiles;
    }

    /// <summary>
    /// Checks that the manifest was written by this store builder, of this version, from source files that still look the same.
    /// </summary>
    /// <returns><see cref="DummyMovieDbBulkStoreBuildState.Built"/> if all matches, else <see cref="DummyMovieDbBulkStoreBuildState.OutOfSync"/></returns>
    private static async Task<DummyMovieDbBulkStoreBuildState> VerifyManifest(IFileInfo manifestFile, IFileInfo[] sourceFiles, CancellationToken cancellationToken)
    {
        DummyMovieDbBulkStoreManifest? manifest;
        try
        {
            await using var manifestStream = manifestFile.OpenRead();
            manifest = await JsonSerializer.DeserializeAsync<DummyMovieDbBulkStoreManifest>(manifestStream, DummyMovieDbBulkStoreManifest.JsonOptions, cancellationToken);
        }
        catch (JsonException)
        {
            return DummyMovieDbBulkStoreBuildState.OutOfSync;
        }

        // The id carries the version, so a store of an older builder version is out of sync as well
        if (manifest?.SourceFiles is null || manifest.StoreBuilderId != StoreBuilderId || manifest.ProviderId != DataProviderId)
            return DummyMovieDbBulkStoreBuildState.OutOfSync;

        var foundSourceFiles = await DescribeSourceFiles(sourceFiles, cancellationToken);
        return manifest.SourceFiles.SequenceEqual(foundSourceFiles)
            ? DummyMovieDbBulkStoreBuildState.Built
            : DummyMovieDbBulkStoreBuildState.OutOfSync;
    }

    private static async Task<DummyMovieDbBulkStoreManifest.SourceFile> DescribeSourceFile(IFileInfo file, CancellationToken cancellationToken)
    {
        if (!file.Exists)
            return new(file.Name, Exists: false, Length: 0, QuickHash: null);
        return new(file.Name, Exists: true, file.Length, await ComputeQuickHash(file, cancellationToken));
    }

    /// <summary>
    /// Hashes only the length, the first and the last 64 KiB of the file, so even large dumps hash fast.
    /// Good enough to notice a replaced dump; an edit in the middle of a file goes unnoticed.
    /// </summary>
    private static async Task<string> ComputeQuickHash(IFileInfo file, CancellationToken cancellationToken)
    {
        await using var stream = file.OpenRead();
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(BitConverter.GetBytes(stream.Length));

        var buffer = new byte[QuickHashSampleSize];
        var read = await stream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken);
        hash.AppendData(buffer, 0, read);
        if (stream.Length > QuickHashSampleSize)
        {
            stream.Seek(Math.Max(QuickHashSampleSize, stream.Length - QuickHashSampleSize), SeekOrigin.Begin);
            read = await stream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken);
            hash.AppendData(buffer, 0, read);
        }
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    protected async Task<DummyMovieDbBulkStore?> DiscoverBulkStoreForSource(DummyMovieDbBulkSource bulkSource)
    {
        if(!MayBeResponsibleForSource(bulkSource))
            return null; // Not something this class is repsonsible for
            
        //Check if path exists
        var bulkSourceDir = fileSystem.DirectoryInfo.New(bulkSource.Path);
        if(!bulkSourceDir.Exists)
            return null; // No usable source exists
            
        //Check existing source files
        var sourceTitlesFile = bulkSourceDir.File("titles.csv");
        var sourceActorsFile = bulkSourceDir.File("actors.csv");
        var sourceEpisodesFile = bulkSourceDir.File("episodes.csv");
        
        if(!sourceTitlesFile.Exists && !sourceActorsFile.Exists && !sourceEpisodesFile.Exists)
            return null; // No usable source exists
            
        //Extract bulk store that may already exist
        var storeDir = bulkSourceDir.SubDirectory(StoreBuilderId);
        var storeDatabaseFile = storeDir.File(StoreDatabaseFileName);
        var storeManifestFile = storeDir.File(StoreManifestFileName);
        if (storeManifestFile.Exists && storeDatabaseFile.Exists)
        {
            return new DummyMovieDbBulkStore()
            {
                ProviderId = DataProviderId,
                StoreBuilderId = StoreBuilderId,
                Name = bulkSource.Name,
                Source = bulkSource,
                BuildState = await VerifyManifest(storeManifestFile, [sourceTitlesFile, sourceActorsFile, sourceEpisodesFile], CancellationToken.None),
                DatabaseFilePath = storeDatabaseFile.FullName,
                ManifestFilePath = storeManifestFile.FullName,
            };
        }

        //Define a new unbuilt one, also for a store folder without manifest, whose build did not finish
        return new DummyMovieDbBulkStore()
        {
            ProviderId = DataProviderId,
            StoreBuilderId = StoreBuilderId,
            Name = bulkSource.Name,
            Source = bulkSource,
            BuildState = DummyMovieDbBulkStoreBuildState.Unbuilt
        };
    }

    protected bool MayBeResponsibleForSource(DummyMovieDbBulkSource bulkSource)
    {
        return bulkSource.DataProviderId == DataProviderId &&
               bulkSource.DiscovererId == DummyMovieDbBulkSourceDiscoverer.DiscovererId;
    }
    
    private const int QuickHashSampleSize = 64 * 1024;
}