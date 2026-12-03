param([Parameter(Mandatory = $true)][string]$Directory)

$ErrorActionPreference = 'Stop'
$distributionRoot = (Resolve-Path -LiteralPath $Directory).Path
$files = @(Get-ChildItem -LiteralPath $distributionRoot -Recurse -File)
if ($files.Count -eq 0) { throw 'The distribution is empty.' }
$inventory = foreach ($file in $files) {
    $relative = $file.FullName.Substring($distributionRoot.TrimEnd('\', '/').Length + 1).Replace('\', '/')
    $runtimeLibrary = $relative -match '^runtimes/[^/]+/native/[^/]+\.(dll|so(\.\d+)*|dylib|a)$'
    $managedOutput = $relative -notmatch '/' -and $file.Extension -in @('.dll', '.exe', '.pdb', '.xml')
    $runtimeMetadata = $relative -in @('KingsValley1.Desktop.deps.json', 'KingsValley1.Desktop.runtimeconfig.json')
    if (!($runtimeLibrary -or $managedOutput -or $runtimeMetadata)) {
        throw "Unexpected distribution content: $relative. Only application binaries, runtime dependencies and runtime metadata are permitted."
    }
    [PSCustomObject]@{ File = $relative; Length = $file.Length; Sha256 = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash }
}
if (!(Test-Path -LiteralPath (Join-Path $distributionRoot 'KingsValley1.Desktop.dll'))) {
    throw 'The desktop application is missing.'
}
[PSCustomObject]@{ Passed = $true; Files = @($inventory) } | ConvertTo-Json -Depth 5
