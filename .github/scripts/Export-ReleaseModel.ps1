param(
    [Parameter(Mandatory)]
    [string] $ArchivePath,

    [Parameter(Mandatory)]
    [string] $OutputDirectory
)

$ErrorActionPreference = 'Stop'

$assetName = 'ImageClassifier-flowers-5class-v1.zip'
$expectedSize = 59464038
$expectedHash = '7562B16A388A08770308E46B302D0B6B82738365DF674A8365FB401B7FA79352'

$archive = [System.IO.Compression.ZipFile]::OpenRead($ArchivePath)
try {
    $entry = $archive.GetEntry('models/flowers.zip')
    if ($null -eq $entry -or $entry.Length -ne $expectedSize) {
        throw 'The source package is missing the expected flower model.'
    }

    $stagedModel = Join-Path $OutputDirectory "$assetName.partial"
    try {
        [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $stagedModel)
        if ((Get-FileHash -LiteralPath $stagedModel -Algorithm SHA256).Hash -ne $expectedHash) {
            throw 'The extracted model did not match the expected SHA-256.'
        }

        $modelPath = Join-Path $OutputDirectory $assetName
        Move-Item -LiteralPath $stagedModel -Destination $modelPath
        $modelPath
    } finally {
        if (Test-Path -LiteralPath $stagedModel) {
            Remove-Item -LiteralPath $stagedModel
        }
    }
} finally {
    $archive.Dispose()
}
