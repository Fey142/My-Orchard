param([switch]$Test,[switch]$LegacyEmbedded,[switch]$WebViewSmoke)
$ErrorActionPreference = 'Stop'
# .NET Framework and modern .NET encode even uncompressed ZIP entries differently.
# Run both launch paths with the Windows 11 inbox runtime for reproducible packs.
if ($PSVersionTable.PSEdition -eq 'Core') {
    $options = @()
    if ($Test) { $options += '-Test' }
    if ($LegacyEmbedded) { $options += '-LegacyEmbedded' }
    if ($WebViewSmoke) { $options += '-WebViewSmoke' }
    & "$env:WINDIR\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath @options
    if ($LASTEXITCODE) { throw "Windows PowerShell build failed ($LASTEXITCODE)." }
    return
}
if ($WebViewSmoke) { $Test=$true }
Push-Location $PSScriptRoot
try {
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $compiler = Join-Path $framework 'csc.exe'
    $flags = @('/nologo','/optimize+','/codepage:65001','/platform:anycpu',"/lib:$framework\WPF",'/r:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.IO.Compression.dll,System.Runtime.Serialization.dll')
    if (!(Test-Path GardenPlanner.ico) -or (Get-Item Art.cs).LastWriteTime -gt (Get-Item GardenPlanner.ico).LastWriteTime) {
        & $compiler @flags /define:ICON /out:LogoBuilder.exe Art.cs AssetResources.cs
        if ($LASTEXITCODE) { throw 'Icon compilation failed.' }
        & .\LogoBuilder.exe
        if ($LASTEXITCODE) { throw 'Icon rendering failed.' }
    }
    $sources = @('/resource:distribution-files.txt,distribution-files.txt','/resource:Main.xaml,Main.xaml','AssetResources.cs','BridgeResources.cs','/win32icon:GardenPlanner.ico',
        '/resource:..\Catalog\entries.tsv,entries.tsv','/resource:..\Catalog\species.tsv,species.tsv',
        '/resource:..\Catalog\Humek1923.tsv,Humek1923.tsv',
        '/resource:..\Catalog\sources.tsv,sources.tsv','App.cs','Language.cs','/resource:Slovenian.tsv,Slovenian.tsv',
        '/resource:Descriptions.sl.tsv,Descriptions.sl.tsv',
        '/resource:Rootstocks.tsv,Rootstocks.tsv','/resource:German.tsv,German.tsv','/resource:Descriptions.de.tsv,Descriptions.de.tsv','Theme.cs','PlantingDate.cs','Harvest.cs','Store.cs','Art.cs','Catalog.cs','SuggestBox.cs')
    # Pin the official WebView2 bridge used to select CLSS squares. The
    # Evergreen browser runtime itself is provided by Windows 11.
    $bridge = Join-Path $PSScriptRoot '.webview2-1.0.4402.50'
    $core = Join-Path $bridge 'lib\net462\Microsoft.Web.WebView2.Core.dll'
    $loader = Join-Path $bridge 'runtimes\win-x64\native\WebView2Loader.dll'
    if (!(Test-Path $core) -or !(Test-Path $loader)) {
        $package = Join-Path $env:TEMP ('Orchard-WebView2-' + [guid]::NewGuid().ToString('N') + '.zip')
        try {
            Invoke-WebRequest -UseBasicParsing -Uri 'https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/1.0.4402.50/microsoft.web.webview2.1.0.4402.50.nupkg' -OutFile $package
            if ((Get-FileHash $package).Hash -ne 'CE932A5FC2E49A050839434EEC3D31F8FF0B7CB8E2FFCC79CB541B256F4B1F2B') { throw 'Unexpected WebView2 package.' }
            Expand-Archive -LiteralPath $package -DestinationPath $bridge -Force
        } finally { [IO.File]::Delete($package) }
    }
    if ((Get-FileHash $core).Hash -ne 'E0D7CE1A7CD11F5BA3CA15986EEF8FEE405B40B72AA69D0FA98030BAA910B9E7' -or
        (Get-FileHash $loader).Hash -ne 'AAB9CEDC175F7C4173A864E4D8B5708CCDE7A2BD5FD07EA7365E85944E6AAFF3') { throw 'Unexpected WebView2 bridge.' }
    $target = if ($Test) { $PSScriptRoot } else { Split-Path $PSScriptRoot }
    $bridgeDir=Join-Path $target 'Data'; [IO.Directory]::CreateDirectory($bridgeDir)|Out-Null; foreach ($dll in $core,$loader) {
        $dest = Join-Path $bridgeDir (Split-Path $dll -Leaf)
        if (!(Test-Path $dest) -or (Get-FileHash $dest).Hash -ne (Get-FileHash $dll).Hash) { Copy-Item -LiteralPath $dll -Destination $dest }
    }
    $flags += "/r:$core",'/r:System.Drawing.dll'
    $sources += 'Pof.cs','ClssViewer.cs','PofMap.cs'
    $sources += '/resource:..\Catalog\selection.tsv,selection.tsv'
    $sources += 'Map.cs','MapProjection.cs','OnlineMap.cs','MapTiles.cs','MapLoading.cs','AutoMaps.cs','PlaceSearch.cs','MapNavigation.cs','Updater.cs','UpdaterPatch.cs','/resource:MapRegions.tsv,MapRegions.tsv'
    $flags += '/r:System.Net.Http.dll'
    $flags += '/r:System.Runtime.WindowsRuntime.dll,System.Runtime.dll,System.Runtime.InteropServices.WindowsRuntime.dll'
    foreach ($name in 'Foundation','Storage','Data') { $flags += "/r:$env:WINDIR\System32\WinMetadata\Windows.$name.winmd" }
    $sources += 'PdfViewer.cs','PdfSearch.cs'
    $assets=[Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    function Add-OrchardAsset([string]$name,[string]$path){
        $resolved=(Resolve-Path -LiteralPath $path).Path
        if(!(Test-Path -LiteralPath $resolved -PathType Leaf)){throw "Missing asset: $name"}
        $assets.Add($name,$resolved)
    }
    Add-OrchardAsset 'OrchardPanorama.png' 'OrchardPanorama.png'
    Add-OrchardAsset 'places.tsv.gz' '..\Catalog\places.tsv.gz'
    foreach ($year in 1923,1928,2010,2014,2018,2022,2026) {
        Add-OrchardAsset "pdf-search-$year.gz" "..\Catalog\pdf-search-$year.gz"
    }
    $sources += 'VarietyDetails.cs','/resource:..\Catalog\descriptions.tsv,descriptions.tsv','/resource:..\Catalog\variety-details.tsv,variety-details.tsv'
    $sources += 'VarietyPhoto.cs','/resource:..\Catalog\variety-photos.tsv,variety-photos.tsv'
    $sources += '/resource:..\Catalog\species-photos.tsv,species-photos.tsv'
    $species = Import-Csv '..\Catalog\species.tsv' -Delimiter "`t" -Encoding UTF8
    $images = Import-Csv '..\Catalog\species-photos.tsv' -Delimiter "`t" -Encoding UTF8
    if ($images.Count -ne $species.Count -or ($species.SpeciesId | Sort-Object -Unique).Count -ne $species.Count) {
        throw 'Expected one image per unique catalog species ID.'
    }
    foreach ($plant in $species) {
        $id = $plant.SpeciesId
        $matchesById = @($images | Where-Object { $_.SpeciesId -ceq $id })
        $photo = $matchesById[0]
        if ($id -cnotmatch '^[a-z0-9-]+$' -or $matchesById.Count -ne 1 -or $photo.Species -cne $plant.Name -or
            $photo.File -cne "$id.jpg" -or !$photo.Source -or !$photo.Created -or !(Test-Path -LiteralPath "..\Catalog\species-photos\$id.jpg" -PathType Leaf)) {
            throw "Missing or inconsistent species image for $id."
        }
        Add-OrchardAsset "Species.$id.jpg" "..\Catalog\species-photos\$id.jpg"
    }
    if (Test-Path OrchardLocation.local.cs) { $sources += 'OrchardLocation.local.cs' }
    else { $sources += 'OrchardLocation.example.cs' }
    foreach ($file in (Import-Csv '..\Catalog\variety-photos.tsv' -Delimiter "`t" -Encoding UTF8).File | Sort-Object -Unique) {
        Add-OrchardAsset ("Variety."+$file) ("..\Catalog\variety-photos\"+$file)
    }
    $icons = Get-ChildItem -LiteralPath '..\references\fruit-icons' -Filter '*.png' -File
    if ($icons.Count -ne 74) { throw 'Expected the complete set of 74 fruit icons.' }
    foreach ($icon in $icons) {
        Add-OrchardAsset ("Fruit."+$icon.Name) $icon.FullName
    }
    # Stable archive: ordinal ordering, fixed timestamps, no variable metadata.
    $names=[string[]]@($assets.Keys);[Array]::Sort($names,[StringComparer]::Ordinal)
    if($LegacyEmbedded){
        $flags += '/define:LEGACY_ASSETS'
        $rsp=[IO.Path]::GetTempFileName()
        $resources=foreach($name in $names){'/resource:"'+$assets[$name]+'",'+$name}
        [IO.File]::WriteAllLines($rsp,[string[]]$resources,[Text.Encoding]::UTF8)
        $sources += "@$rsp"
    }else{
        Add-Type -AssemblyName System.IO.Compression
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $assetDir=Join-Path $target 'Data'; [IO.Directory]::CreateDirectory($assetDir)|Out-Null; $assetPack=Join-Path $assetDir 'My Orchard.assets.zip'
        $packTemp=Join-Path $assetDir ('My-Orchard-assets-'+[guid]::NewGuid().ToString('N')+'.tmp')
        try {
            $archive=[IO.Compression.ZipFile]::Open($packTemp,[IO.Compression.ZipArchiveMode]::Create)
            try{
                foreach($name in $names){
                    $entry=$archive.CreateEntry($name,[IO.Compression.CompressionLevel]::NoCompression)
                    $entry.LastWriteTime=[DateTimeOffset]::new(2000,1,1,0,0,0,[TimeSpan]::Zero)
                    $entry.ExternalAttributes=0
                    $input=[IO.File]::OpenRead($assets[$name]);$output=$entry.Open()
                    try{$input.CopyTo($output)}finally{$output.Dispose();$input.Dispose()}
                }
            }finally{$archive.Dispose()}
            $newHash=(Get-FileHash -LiteralPath $packTemp).Hash
            if((Test-Path -LiteralPath $assetPack) -and (Get-FileHash -LiteralPath $assetPack).Hash -eq $newHash){
                [IO.File]::Delete($packTemp)
            }elseif(Test-Path -LiteralPath $assetPack){
                $backup=Join-Path $assetDir ('My-Orchard-assets-'+[guid]::NewGuid().ToString('N')+'.bak')
                [IO.File]::Replace($packTemp,$assetPack,$backup)
                [IO.File]::Delete($backup)
            }else{
                [IO.File]::Move($packTemp,$assetPack)
            }
        }finally{if(Test-Path -LiteralPath $packTemp){[IO.File]::Delete($packTemp)}}
    }
    if ($Test) {
        & $compiler @flags /define:TEST /out:Test.exe @sources Test.cs PofTests.cs MapLoadingTests.cs UpdaterTests.cs
        if ($LASTEXITCODE) { throw 'Test compilation failed.' }
        $testdir = Join-Path $env:TEMP ('MyOrchard-' + [guid]::NewGuid().ToString('N'))
        if($WebViewSmoke){
            & .\Test.exe --webview-bridge-smoke $testdir
            if($LASTEXITCODE){throw 'WebView2 smoke test failed.'}
        }else{
        & .\Test.exe create $testdir
        if ($LASTEXITCODE) { throw 'Create failed.' }
        & .\Test.exe verify $testdir
        if ($LASTEXITCODE) { throw 'Verify failed.' }
        }
    } else {
        & $compiler @flags /target:winexe '/out:..\My Garden Planner.exe' @sources
        if ($LASTEXITCODE) { throw 'Build failed.' }
    }
} finally {
    if ($rsp) { [IO.File]::Delete($rsp) }
    Pop-Location
}
