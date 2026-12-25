using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO.Abstractions;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Innana.Core.DummyData;

/// <summary>
/// Finds the repository by walking up from the folder of the running app, else from the current folder, then runs the generator script with Python 3 from the PATH.
/// </summary>
public class DummyDataGeneratorService : IDummyDataGeneratorService
{
    public const string GenerateOption = "--gen-dummy-data";
    public const string ForceGenerateOption = "--force-gen-dummy-data";
    public const string DataRootPathOption = "--gen-dummy-data-path";
    public const int DefaultSeed = 42;
    public const string DataFolderName = "dummydata";
    public const int GenerationCount = 3;
    public const int AddedTitlesPerGeneration = 10;
    public const int ModifiedTitlesPerGeneration = 10;
    public const int RemovedTitlesPerGeneration = 10;
    public const string GenerationFolderNamePrefix = "gen";
    public const string ManifestFileName = "manifest.json";
    public const string ChangesFileName = "changes.csv";
    public static readonly IReadOnlyList<string> DataFileNames = ["titles.csv", "actors.csv", "episodes.csv"];

    public bool IsGenerationRequested => _launchOptions.Value.IsGenerationRequested;
    public bool IsForcedGenerationRequested => _launchOptions.Value.IsForcedGenerationRequested;
    public int RequestedSeed => _launchOptions.Value.Seed;

    public DummyDataGeneratorService(IFileSystem fileSystem, ILogger<DummyDataGeneratorService> logger, IReadOnlyList<string> args)
    {
        _fileSystem = fileSystem;
        _logger = logger;
        _args = args;
        _launchOptions = new Lazy<LaunchOptions>(ReadLaunchOptions);
    }

    public string? GetDataRootPath()
    {
        if (_launchOptions.Value.DataRootPath is { } dataRootPath)
            return dataRootPath;
        var repositoryRootPath = FindRepositoryRootPath();
        return repositoryRootPath is null ? null : _fileSystem.Path.Combine(repositoryRootPath, DataFolderName);
    }

    public string? GetDataFolderPath(int seed = DefaultSeed)
    {
        var dataRootPath = GetDataRootPath();
        return dataRootPath is null ? null : GetDataFolderPath(dataRootPath, seed);
    }

    public string? GetGenerationFolderPath(int generation, int seed = DefaultSeed)
    {
        if (generation is < 1 or > GenerationCount)
            throw new ArgumentOutOfRangeException(nameof(generation), generation, $"The dummy data has generations 1 to {GenerationCount}.");
        var dataFolderPath = GetDataFolderPath(seed);
        return dataFolderPath is null ? null : GetGenerationFolderPath(dataFolderPath, generation);
    }

    public Task<string> GenerateIfMissingAsync(int seed = DefaultSeed, CancellationToken cancellationToken = default)
    {
        return GenerateAsync(seed, false, cancellationToken);
    }

    public Task<string> RegenerateAsync(int seed = DefaultSeed, CancellationToken cancellationToken = default)
    {
        return GenerateAsync(seed, true, cancellationToken);
    }

    private async Task<string> GenerateAsync(int seed, bool replaceExisting, CancellationToken cancellationToken)
    {
        var repositoryRootPath = FindRepositoryRootPath()
            ?? throw new InvalidOperationException($"Found no repository (a folder holding {RepositoryMarkerFileName}) above {AppContext.BaseDirectory} " +
                                                   $"or the current folder {_fileSystem.Directory.GetCurrentDirectory()}. " +
                                                   "Dummy data can only be generated from within a checkout of the repository.");
        var dataRootPath = _launchOptions.Value.DataRootPath ?? _fileSystem.Path.Combine(repositoryRootPath, DataFolderName);
        var dataFolderPath = GetDataFolderPath(dataRootPath, seed);
        if (!replaceExisting && IsDataComplete(dataFolderPath, seed))
        {
            _logger.LogDebug("Dummy data of seed {Seed} already exists in {FolderPath}", seed, dataFolderPath);
            return dataFolderPath;
        }

        // Generate into a folder of its own first, so a failed or concurrent run never leaves a folder that only looks complete
        var incompleteFolderPath = $"{dataFolderPath}.incomplete-{Guid.NewGuid():N}";
        try
        {
            var scriptPath = _fileSystem.Path.Combine(repositoryRootPath, GeneratorScriptRelativePath);
            await RunGeneratorScriptAsync(scriptPath, seed, incompleteFolderPath, cancellationToken);
            MoveIntoPlace(incompleteFolderPath, dataFolderPath, seed, replaceExisting);
        }
        finally
        {
            if (_fileSystem.Directory.Exists(incompleteFolderPath))
                _fileSystem.Directory.Delete(incompleteFolderPath, true);
        }
        _logger.LogInformation("Generated the dummy data of seed {Seed} into {FolderPath}", seed, dataFolderPath);
        return dataFolderPath;
    }

    private LaunchOptions ReadLaunchOptions()
    {
        var options = new LaunchOptions();
        foreach (var arg in _args)
        {
            if (string.Equals(arg, GenerateOption, StringComparison.OrdinalIgnoreCase))
            {
                options.IsGenerationRequested = true;
            }
            else if (arg.StartsWith(GenerateOptionWithValue, StringComparison.OrdinalIgnoreCase))
            {
                options.IsGenerationRequested = true;
                var value = arg[GenerateOptionWithValue.Length..];
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seed))
                    options.Seed = seed;
                else
                    _logger.LogWarning("Skipped the seed of {Option}={Value}, as it is no whole number, eg. {Option}={DefaultSeed}",
                        GenerateOption, value, GenerateOption, DefaultSeed);
            }
            else if (string.Equals(arg, ForceGenerateOption, StringComparison.OrdinalIgnoreCase))
            {
                options.IsGenerationRequested = true;
                options.IsForcedGenerationRequested = true;
            }
            else if (string.Equals(arg, DataRootPathOption, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("Skipped {Option}, as it needs a value, eg. {Option}=./{DataFolderName}", DataRootPathOption, DataRootPathOption, DataFolderName);
            }
            else if (arg.StartsWith(DataRootPathOptionWithValue, StringComparison.OrdinalIgnoreCase))
            {
                var value = arg[DataRootPathOptionWithValue.Length..];
                if (string.IsNullOrWhiteSpace(value))
                    _logger.LogWarning("Skipped {Option}=, as it needs a path, eg. {Option}=./{DataFolderName}", DataRootPathOption, DataRootPathOption, DataFolderName);
                else
                    options.DataRootPath = _fileSystem.Path.GetFullPath(value);
            }
        }
        return options;
    }

    private string? FindRepositoryRootPath()
    {
        // The app folder finds it for builds in the repository, the current folder for apps run from elsewhere, eg. by dotnet run
        return FindRepositoryRootPathAbove(AppContext.BaseDirectory) ?? FindRepositoryRootPathAbove(_fileSystem.Directory.GetCurrentDirectory());
    }

    private string? FindRepositoryRootPathAbove(string startFolderPath)
    {
        var folder = _fileSystem.DirectoryInfo.New(startFolderPath);
        while (folder is not null)
        {
            if (_fileSystem.File.Exists(_fileSystem.Path.Combine(folder.FullName, RepositoryMarkerFileName)))
                return folder.FullName;
            folder = folder.Parent;
        }
        return null;
    }

    private string GetDataFolderPath(string dataRootPath, int seed)
    {
        return _fileSystem.Path.Combine(dataRootPath, $"seed{seed.ToString(CultureInfo.InvariantCulture)}");
    }

    private string GetGenerationFolderPath(string dataFolderPath, int generation)
    {
        return _fileSystem.Path.Combine(dataFolderPath, $"{GenerationFolderNamePrefix}{generation.ToString(CultureInfo.InvariantCulture)}");
    }

    /// <returns>Whether all generations are there and the manifest names the same seed and counts, ie. the data was generated as it is wanted now</returns>
    private bool IsDataComplete(string dataFolderPath, int seed)
    {
        for (var generation = 1; generation <= GenerationCount; generation++)
        {
            var generationFolderPath = GetGenerationFolderPath(dataFolderPath, generation);
            var fileNames = generation == 1 ? DataFileNames : DataFileNames.Append(ChangesFileName);
            if (!fileNames.All(fileName => _fileSystem.File.Exists(_fileSystem.Path.Combine(generationFolderPath, fileName))))
                return false;
        }
        return IsManifestMatching(_fileSystem.Path.Combine(dataFolderPath, ManifestFileName), seed);
    }

    private bool IsManifestMatching(string manifestPath, int seed)
    {
        if (!_fileSystem.File.Exists(manifestPath))
            return false;
        try
        {
            using var manifest = JsonDocument.Parse(_fileSystem.File.ReadAllText(manifestPath));
            return HasValue(manifest.RootElement, "seed", seed)
                   && HasValue(manifest.RootElement, "generations", GenerationCount)
                   && HasValue(manifest.RootElement, "added", AddedTitlesPerGeneration)
                   && HasValue(manifest.RootElement, "modified", ModifiedTitlesPerGeneration)
                   && HasValue(manifest.RootElement, "removed", RemovedTitlesPerGeneration);
        }
        catch (JsonException)
        {
            return false;
        }

        static bool HasValue(JsonElement element, string propertyName, int expectedValue)
        {
            return element.ValueKind == JsonValueKind.Object
                   && element.TryGetProperty(propertyName, out var property)
                   && property.ValueKind == JsonValueKind.Number
                   && property.TryGetInt32(out var value)
                   && value == expectedValue;
        }
    }

    private void MoveIntoPlace(string generatedFolderPath, string dataFolderPath, int seed, bool replaceExisting)
    {
        // Data that is incomplete or generated with other counts is replaced as well, eg. with files deleted by hand
        if (_fileSystem.Directory.Exists(dataFolderPath) && (replaceExisting || !IsDataComplete(dataFolderPath, seed)))
            _fileSystem.Directory.Delete(dataFolderPath, true);
        try
        {
            _fileSystem.Directory.Move(generatedFolderPath, dataFolderPath);
        }
        catch (IOException) when (IsDataComplete(dataFolderPath, seed))
        {
            // Another run generated the same data first
        }
    }

    private static async Task RunGeneratorScriptAsync(string scriptPath, int seed, string outputFolderPath, CancellationToken cancellationToken)
    {
        // Windows installs usually only have python on the PATH, Linux usually only python3
        var pythonCommand = OperatingSystem.IsWindows() ? "python" : "python3";
        var startInfo = new ProcessStartInfo(pythonCommand)
        {
            ArgumentList =
            {
                "-I", scriptPath, "--seed", seed.ToString(CultureInfo.InvariantCulture), "--out", outputFolderPath,
                "--generations", GenerationCount.ToString(CultureInfo.InvariantCulture),
                "--added", AddedTitlesPerGeneration.ToString(CultureInfo.InvariantCulture),
                "--modified", ModifiedTitlesPerGeneration.ToString(CultureInfo.InvariantCulture),
                "--removed", RemovedTitlesPerGeneration.ToString(CultureInfo.InvariantCulture),
            },
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        Process process;
        try
        {
            process = Process.Start(startInfo) ?? throw new InvalidOperationException($"Could not start {pythonCommand} to generate the dummy data.");
        }
        catch (Win32Exception exception)
        {
            throw new InvalidOperationException($"Could not start {pythonCommand} to generate the dummy data. Install Python 3 and make sure {pythonCommand} is on the PATH.", exception);
        }

        using (process)
        {
            var standardOutputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var standardErrorTask = process.StandardError.ReadToEndAsync(cancellationToken);
            try
            {
                await process.WaitForExitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                process.Kill(true);
                throw;
            }
            await standardOutputTask;
            var standardError = await standardErrorTask;
            if (process.ExitCode != 0)
                throw new InvalidOperationException($"The dummy data generator {scriptPath} failed with exit code {process.ExitCode}: {standardError.Trim()}");
        }
    }

    private sealed class LaunchOptions
    {
        public bool IsGenerationRequested { get; set; }
        public bool IsForcedGenerationRequested { get; set; }
        public int Seed { get; set; } = DefaultSeed;
        public string? DataRootPath { get; set; }
    }

    private const string GenerateOptionWithValue = $"{GenerateOption}=";
    private const string DataRootPathOptionWithValue = $"{DataRootPathOption}=";
    private const string RepositoryMarkerFileName = "Innana.slnx";
    private static readonly string GeneratorScriptRelativePath = Path.Combine("tools", "datagen", "generate_dummymoviedb_data.py");

    private readonly IFileSystem _fileSystem;
    private readonly ILogger<DummyDataGeneratorService> _logger;
    private readonly IReadOnlyList<string> _args;
    private readonly Lazy<LaunchOptions> _launchOptions;
}