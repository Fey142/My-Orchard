param(
    [Parameter(Mandatory=$true)][string]$BaseZip,
    [Parameter(Mandatory=$true)][string]$TargetZip,
    [Parameter(Mandatory=$true)][string]$OutputDirectory,
    [Parameter(Mandatory=$true)][string]$BaseVersion,
    [Parameter(Mandatory=$true)][string]$TargetVersion
)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
if($BaseVersion -notmatch '^\d+\.\d+\.\d+$' -or $TargetVersion -notmatch '^\d+\.\d+\.\d+$' -or [version]$BaseVersion -ge [version]$TargetVersion){throw 'Invalid patch version range.'}
if([IO.Path]::GetFileName($BaseZip) -cnotin @("My-Orchard-$BaseVersion-Windows.zip","My-Orchard-$BaseVersion-Windows-split.zip") -or [IO.Path]::GetFileName($TargetZip) -cnotin @("My-Orchard-$TargetVersion-Windows.zip","My-Orchard-$TargetVersion-Windows-split.zip")){throw 'Use the verified full release archives, not an installed orchard.'}
$required=@('My Orchard.exe','Microsoft.Web.WebView2.Core.dll','WebView2Loader.dll','LICENSE','CC0-1.0.txt','CHANGELOG.md','Instructions.txt','THIRD_PARTY_NOTICES.md',
'Catalog/descriptions.tsv','Catalog/entries.tsv','Catalog/Humek1923.tsv','Catalog/Instructions.txt','Catalog/Primerjava.tsv','Catalog/Sadni-izbor.md','Catalog/saskatoon-details.tsv','Catalog/selection.tsv','Catalog/sources.tsv','Catalog/species-photos.tsv','Catalog/species.tsv','Catalog/variety-photos.tsv',
'references/books.csv','references/Praktični sadjar - Martin Humek (1923).pdf','references/Sadni izbor 1928.pdf','references/Sadni izbor 2010.pdf','references/Sadni izbor 2014.pdf','references/Sadni izbor 2018.pdf','references/Sadni-izbor-2026_koncna-elektronska-oblika.pdf','references/Sadni_izbor_2022.pdf','references/fruit-icons/LICENSE.md')
function Get-Distribution($archive){
    if($archive.Entries.Count -lt $required.Count -or $archive.Entries.Count -gt $required.Count+1){throw 'Unexpected entry count.'}
    $map=[Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
    $hash=[Security.Cryptography.SHA256]::Create()
    try {
        foreach($entry in $archive.Entries){
            if(!$entry.FullName.StartsWith('My Orchard/',[StringComparison]::Ordinal)){throw 'Invalid archive root.'}
            $name=$entry.FullName.Substring(11)
            if($name -cnotin ($required+@("My Orchard.assets.zip")) -or $map.ContainsKey($name) -or (($entry.ExternalAttributes -shr 16) -band 0xf000) -eq 0xa000 -or ($entry.ExternalAttributes -band 0x400)){throw 'Unexpected archive entry.'}
            $from=$entry.Open()
            try {$digest=[BitConverter]::ToString($hash.ComputeHash($from)).Replace('-','').ToLowerInvariant()} finally {$from.Dispose()}
            $map.Add($name,[pscustomobject]@{Entry=$entry;Hash=$digest;Length=$entry.Length})
        }
    } finally {$hash.Dispose()}
    foreach($name in $required){if(!$map.ContainsKey($name)){throw "Missing distribution file: $name"}}; return ,$map
}
$base=[IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $BaseZip).Path)
$target=[IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $TargetZip).Path)
try{
    $old=Get-Distribution $base; $new=Get-Distribution $target
    $targetNames=@($required);if($new.ContainsKey("My Orchard.assets.zip")){$targetNames+= "My Orchard.assets.zip"}; $changed=@($targetNames|Where-Object {!$old.ContainsKey($_) -or $old[$_].Hash -ne $new[$_].Hash})
    if('My Orchard.exe' -cnotin $changed){throw 'Expected a changed executable in the target release.'}
    $manifest=@("my-orchard-patch-v1`t$BaseVersion`t$TargetVersion")
    foreach($name in $targetNames){
        $item=$new[$name]
        $flag=if($name -cin $changed){1}else{0}
        $manifest+=($item.Hash+"`t"+$item.Length.ToString([Globalization.CultureInfo]::InvariantCulture)+"`t"+$flag+"`t"+$name)
    }
    $dir=(Resolve-Path -LiteralPath $OutputDirectory).Path
    $filename="My-Orchard-$BaseVersion-to-$TargetVersion-Update.zip"
    $patch=Join-Path $dir $filename
    $stream=[IO.File]::Open($patch,[IO.FileMode]::CreateNew)
    try{
        $a=New-Object IO.Compression.ZipArchive($stream,[IO.Compression.ZipArchiveMode]::Create,$true)
        try{
            $e=$a.CreateEntry('patch-manifest.tsv',[IO.Compression.CompressionLevel]::Optimal)
            $e.ExternalAttributes=0
            $w=New-Object IO.StreamWriter($e.Open(),(New-Object Text.UTF8Encoding($false)))
            try{$w.Write(($manifest -join "`n")+"`n")}finally{$w.Dispose()}
            foreach($name in $changed){
                $e=$a.CreateEntry(("My Orchard/"+$name),[IO.Compression.CompressionLevel]::Optimal)
                $e.ExternalAttributes=0
                $from=$new[$name].Entry.Open();$to=$e.Open()
                try{$from.CopyTo($to)}finally{$to.Dispose();$from.Dispose()}
            }
        }finally{$a.Dispose()}
    }finally{$stream.Dispose()}
    $size=(Get-Item -LiteralPath $patch).Length
    $fullSize=(Get-Item -LiteralPath $TargetZip).Length
    if($size -ge $fullSize){Write-Warning 'Patch is not smaller than full ZIP; do not upload it.'}
    $hash=(Get-FileHash -LiteralPath $patch -Algorithm SHA256).Hash.ToLowerInvariant()
    [pscustomobject]@{Patch=$patch;ChangedFiles=$changed;Bytes=$size;FullBytes=$fullSize;ChecksumLine="$hash  $filename"}
}finally{$target.Dispose();$base.Dispose()}
