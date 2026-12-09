[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$ResultsDirectory,
    [ValidateRange(0, 100)][decimal]$Minimum = 80
)

$ErrorActionPreference = 'Stop'
try {
    $reports = @(Get-ChildItem -LiteralPath $ResultsDirectory -Filter 'coverage.cobertura.xml' -Recurse -File)
    if ($reports.Count -eq 0) { throw 'No Cobertura coverage report found.' }
    # VSTest can emit identical attachments twice; never double count them.
    $unique = @($reports | Group-Object { (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash })
    if ($unique.Count -ne 1) { throw 'Expected one combined coverage report; found multiple distinct reports.' }
    $settings = [System.Xml.XmlReaderSettings]::new()
    $settings.DtdProcessing = [System.Xml.DtdProcessing]::Prohibit
    $reader = [System.Xml.XmlReader]::Create($unique[0].Group[0].FullName, $settings)
    try {
        $document = [System.Xml.XmlDocument]::new()
        $document.XmlResolver = $null
        $document.Load($reader)
    } finally { $reader.Dispose() }
    $root = $document.DocumentElement
    if ($root.Name -ne 'coverage') { throw 'Invalid Cobertura root element.' }
    [long]$valid = 0
    [long]$covered = 0
    if (-not [long]::TryParse($root.GetAttribute('lines-valid'), [ref]$valid) -or
        -not [long]::TryParse($root.GetAttribute('lines-covered'), [ref]$covered) -or
        $valid -le 0 -or $covered -lt 0 -or $covered -gt $valid) {
        throw 'Missing or invalid coverage line counters.'
    }
    $percentage = 100D * $covered / $valid
    Write-Host ('Line coverage: {0:F2}% ({1}/{2}); required: {3}%' -f $percentage, $covered, $valid, $Minimum)
    if ($percentage -lt $Minimum) { throw 'Line coverage is below the required threshold.' }
} catch {
    Write-Error $_ -ErrorAction Continue
    exit 1
}
