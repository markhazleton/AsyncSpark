#requires -Version 7.0
[CmdletBinding()]
param(
    [string]$OutputDirectory = 'artifacts',
    [switch]$NoBuild
)

$ErrorActionPreference = 'Stop'
$repoRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$projectDirectory = Join-Path $repoRoot 'AsyncSpark.Web'
$outputRoot = [System.IO.Path]::GetFullPath($OutputDirectory, $repoRoot)
$tempRoot = [System.IO.Path]::GetFullPath([System.IO.Path]::GetTempPath())
$workingDirectory = Join-Path $tempRoot ('asyncspark-publish-' + [guid]::NewGuid().ToString('N'))
$publishDirectory = Join-Path $workingDirectory 'publish'
$zipPath = Join-Path $outputRoot 'AsyncSpark.Web.zip'

try {
    New-Item -ItemType Directory -Path $publishDirectory -Force | Out-Null
    if (-not $NoBuild) {
        & npm ci --prefix $projectDirectory
        if ($LASTEXITCODE -ne 0) { throw 'npm dependency installation failed.' }
        & npm audit --prefix $projectDirectory --audit-level=low
        if ($LASTEXITCODE -ne 0) { throw 'npm security audit failed.' }
    }

    $publishArguments = @('publish', (Join-Path $projectDirectory 'AsyncSpark.Web.csproj'),
        '--configuration', 'Release', '--no-self-contained', '-p:UseAppHost=false',
        '--output', $publishDirectory)
    if ($NoBuild) { $publishArguments += @('--no-build', '--no-restore') }
    & dotnet @publishArguments
    if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }

    # Publish to a fresh directory so stale files from an older package cannot be shipped.
    foreach ($required in @('AsyncSpark.Web.dll', 'AsyncSpark.Web.deps.json',
        'AsyncSpark.Web.runtimeconfig.json', 'wwwroot/css/site.min.css')) {
        if (-not (Test-Path -LiteralPath (Join-Path $publishDirectory $required) -PathType Leaf)) {
            throw "Publish output is missing $required."
        }
    }

    $temporaryZip = Join-Path $workingDirectory 'AsyncSpark.Web.zip'
    [System.IO.Compression.ZipFile]::CreateFromDirectory($publishDirectory, $temporaryZip)
    New-Item -ItemType Directory -Path $outputRoot -Force | Out-Null
    Move-Item -LiteralPath $temporaryZip -Destination $zipPath -Force
    $hash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
    [System.IO.File]::WriteAllText("$zipPath.sha256", "$hash  AsyncSpark.Web.zip`n")
    Write-Host "Publish ZIP: $zipPath"
    Write-Host "SHA256: $hash"
}
finally {
    # Only remove the private temporary directory created by this invocation.
    $resolvedWork = [System.IO.Path]::GetFullPath($workingDirectory)
    $expectedParent = $tempRoot.TrimEnd([System.IO.Path]::DirectorySeparatorChar,
        [System.IO.Path]::AltDirectorySeparatorChar)
    if ([System.IO.Path]::GetDirectoryName($resolvedWork) -ne $expectedParent -or
        [System.IO.Path]::GetFileName($resolvedWork) -notlike 'asyncspark-publish-*') {
        throw 'Refusing to clean a path outside the publish temporary directory.'
    }
    if (Test-Path -LiteralPath $resolvedWork) {
        Remove-Item -LiteralPath $resolvedWork -Recurse -Force
    }
}
