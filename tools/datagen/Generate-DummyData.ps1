<#
.SYNOPSIS
Generates the dummy movie/series data into dummydata/seed<Seed>/ at the repository root, unless it exists already.

.DESCRIPTION
Runs generate_dummymoviedb_data.py with a fixed seed, so every run gives the same data.
The data is written to a folder of its own first and moved into place once complete,
so a failed run never leaves a folder that only looks complete.
Hosts do the same when launched with --gen-dummy-data, see IDummyDataGeneratorService.

With -Force, existing data is replaced.

.EXAMPLE
.\tools\datagen\Generate-DummyData.ps1

.EXAMPLE
.\tools\datagen\Generate-DummyData.ps1 -Seed 7 -Force
#>
[CmdletBinding()]
param(
    [int]$Seed = 42,

    [switch]$Force
)

$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$generatorPath = Join-Path $PSScriptRoot 'generate_dummymoviedb_data.py'
$dataFolderPath = Join-Path (Join-Path $repoRoot 'dummydata') "seed$Seed"
$dataFileNames = @('titles.csv', 'actors.csv', 'episodes.csv')

function Test-DataComplete([string]$FolderPath) {
    foreach ($fileName in $dataFileNames) {
        if (-not (Test-Path -LiteralPath (Join-Path $FolderPath $fileName) -PathType Leaf)) {
            return $false
        }
    }
    $true
}

function Get-PythonCommand {
    # Windows installs usually only have python and py on the PATH, Linux usually only python3
    $onWindows = ($PSVersionTable.PSEdition -eq 'Desktop') -or $IsWindows
    $candidates = if ($onWindows) { @('python', 'py', 'python3') } else { @('python3', 'python') }
    foreach ($candidate in $candidates) {
        if (Get-Command $candidate -CommandType Application -ErrorAction SilentlyContinue) {
            return $candidate
        }
    }
    throw "Found no Python on the PATH, tried $($candidates -join ', '). Install Python 3 to generate the dummy data."
}

if ((Test-DataComplete $dataFolderPath) -and -not $Force) {
    Write-Host "Dummy data of seed $Seed already exists in $dataFolderPath. Use -Force to generate it again."
    return
}

$python = Get-PythonCommand
$incompleteFolderPath = "$dataFolderPath.incomplete-$([guid]::NewGuid().ToString('N'))"
try {
    & $python -I $generatorPath --seed $Seed --out $incompleteFolderPath
    if ($LASTEXITCODE -ne 0) {
        throw "The generator failed with exit code $LASTEXITCODE."
    }
    if (Test-Path -LiteralPath $dataFolderPath) {
        Remove-Item -LiteralPath $dataFolderPath -Recurse -Force
    }
    Move-Item -LiteralPath $incompleteFolderPath -Destination $dataFolderPath
}
finally {
    if (Test-Path -LiteralPath $incompleteFolderPath) {
        Remove-Item -LiteralPath $incompleteFolderPath -Recurse -Force
    }
}
Write-Host "Generated the dummy data of seed $Seed into $dataFolderPath."