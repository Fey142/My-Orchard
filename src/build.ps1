param([switch]$Test)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $compiler = Join-Path $framework 'csc.exe'
    $flags = @('/nologo','/optimize+','/codepage:65001','/platform:anycpu',"/lib:$framework\WPF",'/r:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.IO.Compression.dll,System.Runtime.Serialization.dll')
    if (!(Test-Path Orchard.ico) -or (Get-Item Art.cs).LastWriteTime -gt (Get-Item Orchard.ico).LastWriteTime) {
        & $compiler @flags /define:ICON /out:LogoBuilder.exe Art.cs
        if ($LASTEXITCODE) { throw 'Icon compilation failed.' }
        & .\LogoBuilder.exe
        if ($LASTEXITCODE) { throw 'Icon rendering failed.' }
    }
    $sources = @('/resource:Main.xaml,Main.xaml','/resource:OrchardPanorama.png,OrchardPanorama.png','/win32icon:Orchard.ico',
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
    foreach ($dll in $core,$loader) {
        $dest = Join-Path $target (Split-Path $dll -Leaf)
        if (!(Test-Path $dest) -or (Get-FileHash $dest).Hash -ne (Get-FileHash $dll).Hash) { Copy-Item -LiteralPath $dll -Destination $dest }
    }
    $flags += "/r:$core",'/r:System.Drawing.dll'
    $sources += 'Pof.cs','ClssViewer.cs','PofMap.cs'
    $sources += '/resource:..\Catalog\selection.tsv,selection.tsv'
    $sources += 'Map.cs','MapProjection.cs','OnlineMap.cs','MapTiles.cs','MapLoading.cs','AutoMaps.cs','PlaceSearch.cs','MapNavigation.cs','Updater.cs','UpdaterPatch.cs','/resource:..\Catalog\places.tsv.gz,places.tsv.gz','/resource:MapRegions.tsv,MapRegions.tsv'
    $flags += '/r:System.Net.Http.dll'
    $flags += '/r:System.Runtime.WindowsRuntime.dll,System.Runtime.dll,System.Runtime.InteropServices.WindowsRuntime.dll'
    foreach ($name in 'Foundation','Storage','Data') { $flags += "/r:$env:WINDIR\System32\WinMetadata\Windows.$name.winmd" }
    $sources += 'PdfViewer.cs','PdfSearch.cs'
    foreach ($year in 1923,1928,2010,2014,2018,2022,2026) {
        $sources += "/resource:..\Catalog\pdf-search-$year.gz,pdf-search-$year.gz"
    }
    $sources += 'VarietyDetails.cs','/resource:..\Catalog\descriptions.tsv,descriptions.tsv','/resource:..\Catalog\saskatoon-details.tsv,saskatoon-details.tsv'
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
        $sources += "/resource:..\Catalog\species-photos\$id.jpg,Species.$id.jpg"
    }
    if (Test-Path OrchardLocation.local.cs) { $sources += 'OrchardLocation.local.cs' }
    else { $sources += 'OrchardLocation.example.cs' }
    # Keep the compiler command line short even for thousands of cultivars.
    $rsp = [IO.Path]::GetTempFileName()
    $resources = foreach ($file in (Import-Csv '..\Catalog\variety-photos.tsv' -Delimiter "`t" -Encoding UTF8).File | Sort-Object -Unique) {
        '/resource:"..\Catalog\variety-photos\'+$file+'",Variety.'+$file
    }
    [IO.File]::WriteAllLines($rsp,[string[]]$resources,[Text.Encoding]::UTF8)
    $sources += "@$rsp"
    $icons = Get-ChildItem -LiteralPath '..\references\fruit-icons' -Filter '*.png' -File
    if ($icons.Count -ne 73) { throw 'Expected the complete set of 73 fruit icons.' }
    foreach ($icon in $icons) {
        $sources += "/resource:$($icon.FullName),Fruit.$($icon.Name)"
    }
    if ($Test) {
        & $compiler @flags /define:TEST /out:Test.exe @sources Test.cs PofTests.cs MapLoadingTests.cs UpdaterTests.cs
        if ($LASTEXITCODE) { throw 'Test compilation failed.' }
        $testdir = Join-Path $env:TEMP ('MyOrchard-' + [guid]::NewGuid().ToString('N'))
        & .\Test.exe create $testdir
        if ($LASTEXITCODE) { throw 'Create failed.' }
        & .\Test.exe verify $testdir
        if ($LASTEXITCODE) { throw 'Verify failed.' }
    } else {
        & $compiler @flags /target:winexe '/out:..\My Orchard.exe' @sources
        if ($LASTEXITCODE) { throw 'Build failed.' }
    }
} finally {
    if ($rsp) { [IO.File]::Delete($rsp) }
    Pop-Location
}
