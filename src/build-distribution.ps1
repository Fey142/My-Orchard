param(
    [Parameter(Mandatory=$true)][string]$OutputDirectory,
    [Parameter(Mandatory=$true)][string]$Version,
    [string]$BaseZip,
    [string]$BaseVersion
)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
if($Version -notmatch '^\d+\.\d+\.\d+$'){throw 'Invalid release version.'}
if([bool]$BaseZip -ne [bool]$BaseVersion){throw 'Supply both BaseZip and BaseVersion or neither.'}
if($BaseVersion -and ($BaseVersion -notmatch '^\d+\.\d+\.\d+$' -or [version]$BaseVersion -ge [version]$Version)){throw 'Invalid base release version.'}
$root=(Resolve-Path -LiteralPath (Split-Path $PSScriptRoot)).Path
$output=(Resolve-Path -LiteralPath $OutputDirectory).Path
$exe=Join-Path $root 'My Garden Planner.exe'
if(!(Test-Path -LiteralPath $exe -PathType Leaf) -or [Diagnostics.FileVersionInfo]::GetVersionInfo($exe).ProductVersion -ne $Version){throw 'Build the requested version first.'}
# Explicit public distribution allowlist; never read or bundle personal journal data.
$required=@(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'distribution-files.txt') -Encoding UTF8)
if(!$required.Count -or ($required | Sort-Object -Unique).Count -ne $required.Count){throw 'Invalid distribution file list.'}
foreach($entry in $required){
    if($entry -notmatch '^(?:Catalog/|references/(?:fruit-icons/)?)?[^/:\\]+$' -or $entry -match '[. ]$'){throw "Invalid distribution path: $entry"}
}
$inputs=@{};$hashes=@{}
foreach($name in $required){
    $path=if($name -eq 'My Orchard.exe'){$exe}elseif($name -cin @('Microsoft.Web.WebView2.Core.dll','WebView2Loader.dll','My Orchard.assets.zip')){Join-Path (Join-Path $root 'Data') $name}else{Join-Path $root $name}
    $resolved=(Resolve-Path -LiteralPath $path).Path
    if(!$resolved.StartsWith($root+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase) -or !(Test-Path -LiteralPath $resolved -PathType Leaf)){throw "Invalid distribution input: $name"}
    $inputs[$name]=$resolved
    $hashes[$name]=(Get-FileHash -LiteralPath $resolved -Algorithm SHA256).Hash
}
$legacy=Join-Path $output "My-Orchard-$Version-Windows.zip"
$branded=Join-Path $output "My-Garden-Planner-$Version-Windows.zip"
$checks=Join-Path $output 'SHA256SUMS.txt'
$expected=@($legacy,$branded,$checks)
if($BaseZip){$expected+=Join-Path $output "My-Orchard-$BaseVersion-to-$Version-Update.zip"}
foreach($p in $expected){if(Test-Path -LiteralPath $p){throw "Output already exists: $p"}}
function Write-Distribution([string]$path,[bool]$newBrand){
    $stream=[IO.File]::Open($path,[IO.FileMode]::CreateNew)
    try{
        $a=New-Object IO.Compression.ZipArchive($stream,[IO.Compression.ZipArchiveMode]::Create,$true)
        try{
            foreach($name in $required){
                $entryName=if($newBrand -and $name -eq 'My Orchard.exe'){'My Garden Planner.exe'}else{$name}
                $prefix=if($newBrand){'My Garden Planner/'}else{'My Orchard/'}
                $compression=if($name -eq 'My Orchard.assets.zip'){[IO.Compression.CompressionLevel]::NoCompression}else{[IO.Compression.CompressionLevel]::Optimal}
                $e=[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($a,$inputs[$name],$prefix+$entryName,$compression)
                $e.ExternalAttributes=0
            }
        }finally{$a.Dispose()}
    }finally{$stream.Dispose()}
    $a=[IO.Compression.ZipFile]::OpenRead($path)
    try{
        if($a.Entries.Count -ne $required.Count){throw 'Distribution entry count mismatch.'}
        foreach($name in $required){
            $entryName=if($newBrand -and $name -eq 'My Orchard.exe'){'My Garden Planner.exe'}else{$name}
            $prefix=if($newBrand){'My Garden Planner/'}else{'My Orchard/'}
            $e=$a.GetEntry($prefix+$entryName)
            if(!$e){throw "Missing file: $name"}
            $sha=[Security.Cryptography.SHA256]::Create();$input=$e.Open()
            try{$actual=[BitConverter]::ToString($sha.ComputeHash($input)).Replace('-','')}finally{$input.Dispose();$sha.Dispose()}
            if($actual -ne $hashes[$name]){throw "Distribution checksum mismatch: $name"}
        }
    }finally{$a.Dispose()}
}
# Keep the legacy executable name for existing shortcuts and the patch protocol.
Write-Distribution $legacy $false
Write-Distribution $branded $true
$packages=@($branded,$legacy)
if($BaseZip){
    $result= & (Join-Path $PSScriptRoot 'build-update-patch.ps1') -BaseZip $BaseZip -TargetZip $legacy -OutputDirectory $output -BaseVersion $BaseVersion -TargetVersion $Version
    if($result.Bytes -lt $result.FullBytes){$packages+=$result.Patch}else{Write-Warning 'Delta is not smaller than full ZIP; omit it.'}
}
$lines=@(foreach($p in $packages){(Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($p)})
[IO.File]::WriteAllText($checks,(($lines -join "`n")+"`n"),(New-Object Text.UTF8Encoding($false)))
Get-Item -LiteralPath ($packages+@($checks)) | Select-Object Name,Length
