param([Parameter(Mandatory=$true)][string]$Source)
$ErrorActionPreference = 'Stop'
$dest = Join-Path $PSScriptRoot '..\references'
$books = Import-Csv (Join-Path $dest 'books.csv') -Encoding UTF8
foreach ($book in $books) {
    if ($book.File -notmatch '^[^/\\:]+\.pdf$') { throw 'Invalid filename' }
    $target = Join-Path $dest $book.File
    $path = if (Test-Path -LiteralPath $target) { $target } else { Join-Path $Source $book.File }
    if ((Get-FileHash -LiteralPath $path).Hash -ne $book.SHA256) { throw "Different edition or damaged file: $path" }
}
foreach ($book in $books) {
    $target = Join-Path $dest $book.File
    if (!(Test-Path -LiteralPath $target)) {
        [IO.File]::Copy((Resolve-Path -LiteralPath (Join-Path $Source $book.File)).Path,$target,$false)
    }
    if ((Get-FileHash -LiteralPath $target).Hash -ne $book.SHA256) { throw "Check failed: $target" }
    Write-Output "Verified $($book.File)"
}
