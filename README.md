# My Garden Planner

![Platform: Windows 11](https://img.shields.io/badge/Windows-11-0078D4)
![Desktop: WPF](https://img.shields.io/badge/Desktop-WPF-512BD4)
![Storage: local](https://img.shields.io/badge/Storage-Local-356B42)

**My Garden Planner (formerly My Orchard) is a free Windows desktop application for home growers and fruit enthusiasts.** Plan plantings, keep a record of each plant, and explore traditional and regional fruit cultivars. The orchard journal works offline without an account. The map displays satellite and aerial imagery online without an API key.

[Wiki](https://github.com/Fey142/My-Orchard/wiki) · [Plant archive](#plant-archive) · [Calendar](#calendar) · [Screenshots](#screenshots) · [Installation](#installation) · [Getting started](#getting-started) · [User guide](Instructions.txt) · [Catalog guide](Catalog/Instructions.txt) · [Catalog](#supported-fruit-species-and-cultivar-database) · [Contributing](#contributing)

> **Latest release: [My Garden Planner 0.9.0](https://github.com/Fey142/My-Orchard/releases/tag/0.9.0)** · [Changelog](CHANGELOG.md) · [Build from source](#build-and-run-from-source)
>
> [Download the Windows ZIP](https://github.com/Fey142/My-Orchard/releases/download/0.9.0/My-Garden-Planner-0.9.0-Windows.zip) · [SHA-256 checksum](https://github.com/Fey142/My-Orchard/releases/download/0.9.0/SHA256SUMS.txt) · [Upgrade instructions](#windows-11-portable-app)
>
> Extract the ZIP to a writable folder and open **My Garden Planner.exe**. Original project code is [MIT licensed](LICENSE). [Third-party material](THIRD_PARTY_NOTICES.md) has separate terms. The [reference books](#reference-books) are included in the repository as separate PDFs.

[![Beličnik apple in My Orchard 0.7.0 with a species illustration in the header and a separate cultivar photo](docs/screenshots/tree-details.png?v=0.7.0)](docs/screenshots/tree-details.png)

*The Beličnik card in My Orchard 0.7.0. The archive and delete controls stay at the bottom of the card as you scroll.*

**New in 0.9.0** · My Orchard becomes My Garden Planner, with a new garden-themed app icon and refreshed branding in all three languages. Existing journals, backups, photos, map caches and updates remain compatible.

## About My Garden Planner

A tree may arrive with a nursery label, a local name passed down by a neighbor, or no known variety at all. My Garden Planner lets you record what you know today and refine the identification later.

The project has a particular interest in Slovenian and Central European fruit growing. Its catalog preserves regional names, documented synonyms, and historical spellings alongside modern selections. Community contributions can help growers trace a name back to a source and keep local knowledge accessible.

## Key features

- Switch between **English**, **Slovenščina** and **Deutsch** in **Settings → Language**. The interface, all 75 species names and 2,635 distinct cultivar summaries are available offline.
- Plan the harvest with a [ripening calendar](#calendar) for individual plants, each species or the whole orchard.
- Search plants by text, status and species. **All fruit species** lists species from active records, or from the archive when **Archived** is selected. **Add plant** and **Edit plant** still offer the full catalog.
- Sort by species and variety, planting year or ripening time. The app remembers the last sort order.
- Choose **Daylight Blaze**, **Mossy Midnight** or **Charcoal Grove** under **Settings → Color Palette**. These names stay in English in all three languages.
- Browse and search the seven local reference books in the built-in PDF viewer.
- Find cultivars and rootstocks by fruit species, including names with or without diacritics.
- Read source-linked cultivar descriptions and view identified fruit photographs where available.
- Place trees on a local orthophoto and open a tree record from its marker.
- Select **+** beside **Photos** to add pictures to a plant card. Use **Undo** within five seconds to restore a removed photo.
- Export and restore the orchard as a ZIP backup.
- Check GitHub Releases in **Settings → Updates**. A circled red arrow indicates a new stable release; choose **Update now** to review the changes and install it. Compatible smaller update packages download only changed files; otherwise the full ZIP is used.

## Supported fruit species and cultivar database

The [species catalog](Catalog/species.tsv) offers **75 choices in five groups**. These are practical categories for growers. Some choices, such as flat peach and nectarine, distinguish fruit types within a botanical species.

| Group | Choices | Examples |
| --- | ---: | --- |
| Pome fruit | 11 | Apple, pear, nashi, quince, medlar |
| Stone fruit | 11 | Cherry, sour cherry, apricot, peach, plum |
| Berries | 26 | Black currant, gooseberry, haskap, raspberry, strawberry |
| Nuts | 6 | Almond, chestnut, hazelnut, pecan, pistachio, walnut |
| Other fruit | 21 | Fig, kiwi, olive, persimmon, pomegranate, table grape |

Browse the [catalog entries](Catalog/entries.tsv) and [sources](Catalog/sources.tsv). Coverage varies by species. Image-backed suggestions cite their individual source records. The catalog is incomplete.

### Finding a cultivar

Choose **Apple** and type `Belicnik` to find **Beličnik**. Searching for **Cigančica** also finds **Rdeči jesenski kalvil** through a documented synonym. Use the arrow keys to navigate suggestions and **Enter** to select one.

The species picker groups the name in your chosen language, scientific name and available alternatives in a single entry. The catalog includes 82 haskap, 25 medlar and 52 mulberry cultivars. **Saskatoon** groups 46 cultivars with [offline summaries](Catalog/saskatoon-details.tsv). The same source-linked summaries cover 29 kiwiberry, 33 jujube, 11 Japanese quince, 15 autumn olive and 42 Cornelian cherry cultivar and selection entries. The Slovenian names are Bavarski kivi and Rumeni dren, with the older names still searchable. The expanded catalog includes 1,379 further sourced entries across 15 species, including citrus, guava, feijoa, pomegranate, carob, passionfruit and berry selections. Research selections and ornamental forms are identified in their summaries. **Open source** opens the cited website in your browser.

Save a plant with a custom species, variety or rootstock to remember the name under **User added**. Varieties and rootstocks appear only for the corresponding species. Remove a suggestion with the trash icon or **Shift+Delete**. This leaves saved records intact.

### Rootstock catalog

The **Rootstock** field appears for **50 of the 75** catalog choices. The catalog contains **359 documented species and rootstock combinations**, including propagation options. A rootstock used for two species counts once for each. Multiple sources for the same combination count only once.

- Search in English, Slovenian or German. For example, **Pear seedling**, **Sejanec hruške** and **Birnensämling** find the same pear rootstock. Switching languages keeps the stored value and any notes you entered.
- Select **Own roots** for an ungrafted plant. **(ungrafted)** appears below the name in smaller text. The field starts blank and **Unknown** is available when you do not know the rootstock.
- Suggestions depend on the fruit species. The [source register](Catalog/sources.tsv) includes nursery listings, extension guides and research trials. A trial entry does not establish commercial availability or compatibility with every cultivar.

The latest catalog review added 165 combinations across 20 previously covered species, including Geneva apple rootstocks, OHxF pear rootstocks and named chestnut selections. See the [catalog guide](Catalog/Instructions.txt) for editing and translation instructions.

### Sources and identification

- The [Slovenian Fruit Selection records](Catalog/Sadni-izbor.md) cover editions titled 1928, 2010, 2014, 2018, 2022, and 2026.
- Martin Humek’s *Praktični sadjar* (1923) is a separate [historical reference](Catalog/Humek1923.tsv). Historical descriptions reflect their period.
- **Pawpaw (Asimina triloba)** includes 29 cultivars selected from Slovenian and Central European nurseries and university references. The list is unranked. Search for Prima 1216, Sunflower or NC-1 to get started.
- [Additional sources](Catalog/sources.tsv) extend the catalog beyond the Slovenian selections. [Variety details](Catalog/descriptions.tsv) retain source references so readers can compare editions.
- The [cultivar photo register](Catalog/variety-photos.tsv) records the identity, author, source, and license for each linked photograph. Each catalog species has its own [AI-generated header illustration](Catalog/species-photos.tsv) created with ChatGPT in December 2026. A verified cultivar photo appears separately below the variety details when available. Hover over either image to see its source. Personal photos stay in **Photos**.

## Orchard planning and visualization

Start with **Planned** plants and a written location such as “North fence”. If there are no planned plants, the shortcut in **Planned** opens the form with this status selected. You can use the tree list and location descriptions without setting up a map.

The map shows progress while downloading and preparing imagery. Wide views use lower-resolution imagery. If loading fails, the last usable layer stays aligned with your markers. Select **Retry** when the connection is available again.

Open **Location** and search for a place or coordinates. Imagery loads automatically. Zoom around the pointer with the wheel, drag to pan, or select **Fit to view**. Select a fruit marker to open its tree. Click an empty location and choose **Add plant here** to open a new record with coordinates. Only **Save plant** writes the record.

To position a tree, use the pin beside **Location**, click the trunk position, and choose **Confirm location**. The coordinates remain in the draft until you save the tree. **Cancel** returns to the form without changing the prior position. Coordinates and written descriptions are stored separately.

## Calendar

Want to know what ripens together in September, or where the gaps are in summer? Open **Add plant** or **Edit plant** and set **Ripening period** from your own observations. Select **13 Jul** to mark **13–19 Jul**, then choose **26 Jul** to extend the range. Confirm and save the plant. The three-month picker centers the selected month. For ranges longer than 100 days it tries swapping the dates once, then asks for a correction if needed. This optional period repeats annually, can cross New Year and is independent of **Planting Date**.

[![Calendar showing three varieties ripening on 16 September and two plants without dates](docs/screenshots/harvest-overview.png?v=0.7.0)](docs/screenshots/harvest-overview.png)

*In this sample orchard, Zlati delišes, Conference and Rdeči delišes ripen together on 16 September. The blank stretch before Ontario in October shows a gap in the recorded periods.*

| View | What you can do |
| --- | --- |
| **Individual plants** | Compare full date ranges, species, varieties and locations in order of ripening. Hover over a bar for details. |
| **Group by species** | Collapse a species to see its combined periods or expand it to inspect and edit individual plants. |
| **Group everything** | Move across one timeline to see what ripens on each day. Click to pin a date, then use the left and right arrow keys to move by one day. |

In all three views, click the timeline to pin the date and the list of ripening plants. Click another date or use the arrow keys to move the pin. Click the pinned date again or press **Esc** to release it.

Green bands show planted plants and amber bands show planned plants. In grouped views, olive marks dates shared by both. Darker shades mark overlapping varieties of the same status. Gaps remain blank.

Turn off **Show planned plants** to see only planted plants in all three views, counts and lists, including **No ripening date**. Calendar remembers your choice, view, expanded groups and pinned date.

Documented non-fruiting male cultivars show **Pollinator** instead of a ripening period; the date picker is disabled and they do not appear in the calendar or its counts. **No ripening date** keeps other active plants without a period visible, including those from earlier versions. Choose **Edit** to add a period. Saving immediately updates the overview. The app remembers your last view, expanded species and pinned day.

## Plant archive

If a plant dies, moves to another garden or is no longer part of your plans, you can keep its history.

1. Choose **Archive** at the bottom of the plant card. Enter a reason if you like, then click **Archive plant**. My Garden Planner records the local date as DD-MM-YYYY.
2. Select **Plants → Archived** to find the full record, including its previous status, location, notes and photos. **All**, **Planted** and **Planned** show active plants only. Archived records stay off the map, harvest calendar and active counts.
3. Choose the **circular arrows** to restore the previous Planted or Planned status.

[![Archived blueberry with its original planting details, archive date, reason, restore button and shredder](docs/screenshots/archived.png?v=0.7.0)](docs/screenshots/archived.png)

**Permanent deletion** is a separate action. Click the shredder in **Archived** or the trash icon on an active card or in **Edit plant**. Click **Confirm deletion** on the same button to delete the record permanently. Press **Esc** or click elsewhere to cancel.

ZIP backups include both active and archived plants. Older records open as active. Use version 0.7.0 or later to restore backups that contain archived plants.

## Individual tree management

Only the fruit species is required. Add a variety, planting date, location, status, notes and photos as needed. **Planting Date** can be blank or as precise as you know, for example **2026**, **Nov 2026** or **15 Nov 2026**.

The card header shows the recorded planting date, ripening period, location and rootstock. Click the pencil beside the species name to edit the plant. In the form, the pencil beside **Variety details** opens a personal description for this plant. You can start with the reference text and clear your changes to show the catalog description again.

For an unnamed seedling, select **Chance seedling** under **Variety**. The app fills in the rootstock where applicable. A later variety change preserves any rootstock you entered manually.

**Variety details** updates when you change the cultivar. Where a source provides them, summaries can include ripening time, fruit characteristics, uses, and growing notes. Your own **Notes** and **Photos** remain separate from the shared catalog.

## Screenshots

These views show 0.7.0 with fictional plant records. Select an image to open it at full size.

| [Plants](docs/screenshots/tree-details.png) | [Add plant](docs/screenshots/add-tree.png) |
| --- | --- |
| [![Apple card with the new footer](docs/screenshots/tree-details.png?v=0.7.0)](docs/screenshots/tree-details.png) | [![Planning a Conference pear](docs/screenshots/add-tree.png?v=0.7.0)](docs/screenshots/add-tree.png) |
| [Calendar](docs/screenshots/harvest-overview.png) | [Location](docs/screenshots/orchard-map.png) |
| [![Combined ripening timeline in September](docs/screenshots/harvest-overview.png?v=0.7.0)](docs/screenshots/harvest-overview.png) | [![Ten active plants on a synthetic test plot](docs/screenshots/orchard-map.png?v=0.7.0)](docs/screenshots/orchard-map.png) |

See the [archived plant card](#plant-archive) above. The map uses a synthetic test plot supplied to the local GeoTIFF viewer. The illustration is not aerial imagery or a bundled map.

The [Beličnik tree record](docs/screenshots/tree-details.png) uses a catalog photograph from the National Fruit Collection, Brogdale, © Crown copyright, under the [Open Government Licence v2.0](https://www.nationalarchives.gov.uk/doc/open-government-licence/version/2/). See the [photo register](Catalog/variety-photos.tsv) for the original source.

## Installation

### Windows 11 portable app

1. Open the [latest release](https://github.com/Fey142/My-Orchard/releases/latest) and download the Windows ZIP under **Assets**.
2. In File Explorer, right-click the ZIP and choose **Extract All**. Use a folder where you can save files.
3. Open the extracted **My Garden Planner** folder and double-click **My Garden Planner.exe**.

The version number appears beside **My Garden Planner** in the top bar. The portable app uses .NET Framework 4.8 or 4.8.1 with WPF on x64 Windows 11. The executable is unsigned. The WebView2 bridge is stored under Data; the updater may initially stage both DLLs beside the executable and moves the verified copies after startup. New CLSS downloads require the Microsoft Edge WebView2 Runtime. Your trees and personal photos are stored in the **Data** folder beside the executable. Export a backup before replacing or moving an existing installation. Reference books open offline inside My Garden Planner using the built-in Windows PDF renderer. Press **Ctrl + F** to search the current book. The search indexes in `Catalog/pdf-search-*.gz` are derived from the text layers of the seven PDFs and follow the same terms as the source books. If a PDF changes, update `references/books.csv`, run `python src/prepare-pdf-search.py` with `pypdfium2` installed and rebuild. Normal builds use the prepared indexes.

**Existing My Orchard installations:** Update normally to 0.9.0. The installed filename stays `My Orchard.exe` so old shortcuts and the running updater remain valid; its window and product name now say My Garden Planner. To rename the executable in place without losing preferences, export a backup, complete the update, close the app and rename the updated file to `My Garden Planner.exe` (never leave two executables in use). Recreate any desktop shortcut. You may then rename the folder while the app is closed, provided all its files and Data remain together. Alternatively extract the branded ZIP into a new writable folder and restore the backup; reselect preferences in the new installation. Keep your previous folder until records, photos and map bookmarks have been checked. Map caches retain their established location.

**From 0.8.3 onward:** Open **Settings → Updates** and select **Check now** or **Update now**. The update verifies the download, exports a journal backup and replaces only distribution files. Keep separate backups of custom catalog files. Source checkouts cannot install updates.

**Upgrading from 0.8.2 or earlier?** Use **Backups → Export backup** in your current app. Put the new version in a separate writable folder and use **Backups → Restore backup** in the new app. Keep the old folder until you have checked your records and photos.

### Reference books

The repository includes seven compressed PDFs in [references](references/). Keep this folder beside **My Garden Planner.exe** to open the books offline. If your portable ZIP lacks the books, copy the folder from the source checkout. See [books.csv](references/books.csv) for the compressed edition of each file. The manifest gives the exact filenames, byte sizes, and SHA-256 hashes. These files are optional. The program opens individual books from the references folder without rebuilding. Catalog suggestions, descriptions, photos and other features work without the books.

Consult the [edition guide](Catalog/Sadni-izbor.md), [source register](Catalog/sources.tsv), and [Praktični sadjar at dLib](https://dlib.si/details/URN%3ANBN%3ASI%3ADOC-USN4KIMJ) for bibliographic information. A different scan of the same book may have a different hash or pagination.

### Build and run from source

Only developers need this step. The build uses Windows PowerShell 5.1 and the .NET Framework compiler. The first build downloads the pinned Microsoft.Web.WebView2 1.0.4402.50 SDK from NuGet and verifies its SHA-256 checksum. Later builds can reuse the cached SDK. Include `Microsoft.Web.WebView2.Core.dll`, `WebView2Loader.dll` (x64) and the [third-party notices](THIRD_PARTY_NOTICES.md) alongside the executable in a portable build.

1. Clone or extract the project into a writable folder. Open PowerShell in its root.
2. Close any running copy before rebuilding. Run the following commands in order.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\src\build.ps1
& ".\My Garden Planner.exe"
```

The [build script](src/build.ps1) embeds the catalog, translations and images. For subsequent launches, double-click **My Garden Planner.exe**.

To add a single book, place it in the **references** subfolder next to the executable with the exact manifest filename. To verify and copy the complete set from a local folder, use the [restore script](src/restore-books.ps1). Replace the example path with your own. The script checks SHA-256 hashes, skips existing matching books and never downloads files.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\src\restore-books.ps1 -Source "D:\OrchardBooks"
```

### Automatic satellite and aerial imagery

Choose **Bookmarks** to save, rename, recenter or delete named map views. Search for decimal GPS, DMS, or D96/TM coordinates. Bookmarks are saved locally and included in ZIP backups; older backups have no bookmarks.

Select **Location** or the pin beside **Location** to open the map. Press **Ctrl+F** to focus the map search. Type a place name such as `Ljubljana` and press **Enter** or choose **Search**. Click a suggestion or use the arrow keys and **Enter**. To narrow results, add a region or country after a comma, e.g. `Springfield, Massachusetts`. The search accepts names without accents. Selecting a town moves the view. Click the trunk location separately to place a tree.

Place names come from a local [GeoNames](https://www.geonames.org/) extract of worldwide towns and cities with additional settlements in Slovenia. Coverage is incomplete and does not include street addresses. Search text stays on your device. Displaying the resulting area requests map imagery online.

The map displays detailed imagery over the worldwide Sentinel-2 layer. It selects a service locally using the center of the view.

| Area | Detail layer | Appears from zoom |
| --- | --- | --- |
| Slovenia | GURS CLSS POF RGB, with DOF025 fallback | 13 for cached detail, 17 for new sheets |
| Austria | basemap.at Orthofoto | 13 |
| Switzerland | SWISSIMAGE | 13 |
| Other areas | OpenAerialMap where available | 15 |

Coverage, dates and accuracy vary. The country outlines are approximate. Near a border, center the view on the orchard. When a close-up has no detail, the map can return to a readable overview. Manual zoom is still available.

**Open in Google Satellite** launches Google Maps in the default browser for the selected point or, if none is selected, the map center. Using this button shares the coordinates with Google. The app does not load or cache Google imagery. Changes made in the browser do not update a tree. Return to My Garden Planner to confirm and save its position.

### Worldwide satellite imagery

The background from [EOxCloudless](https://cloudless.eox.at) uses Copernicus Sentinel imagery from 2016 and 2017 with approximately 10 m source pixels. Use it to find the orchard. New plantings may be missing and individual trunks are too small to locate reliably. Zooming past level 14 enlarges the same tiles.

For a measured location, enter latitude followed by longitude in decimal degrees, e.g. `-33.8688, 151.2093`. **Search** centers the map and places a temporary marker. Select **Add plant here** or, in the location picker, **Confirm location**. Save the tree to keep the position.

The global view covers the Web Mercator range (approximately 85.05° S to 85.05° N). Within the existing regional grid (13–17° E, 45–47.1° N), trees retain D96/TM coordinates (EPSG:3794). Elsewhere, the app saves WGS84 latitude and longitude. Backups preserve both formats. Use this build or later when restoring worldwide locations, as older builds only understand the regional grid.

### Aerial imagery for Slovenia

The map uses GURS when you zoom in on Slovenia. Search for a nearby town or enter latitude and longitude. Click the trunk position, check the orange dot and choose **Add plant here**. To move an existing tree, use the location pin in **Edit plant** and confirm the new point before saving.

My Garden Planner prefers **GURS CLSS 2023–2025 POF RGB** (16 cm per pixel). Zoom in to level 17 or closer and pause over your orchard. My Garden Planner uses the [CLSS viewer](https://clss.si/) through the Microsoft Edge WebView2 Runtime to select the visible kilometre squares and follow their public POF links. It checks each GeoTIFF's D96/TM registration, dimensions and pixel spacing before displaying it. The original 6250 × 6250 sheets form a continuous map, with smaller previews for wider views.

Only views covering up to 10 sheets trigger new downloads. The app fetches one missing sheet at a time and counts up to 20 attempts per rolling 24 hours on this Windows profile. The [provider's limits](https://assets.flycom.si/clss/navodila_pregledovalnik_clss.pdf#page=7) also apply to downloads made elsewhere. A single file can exceed 80 MB. Zooming out or leaving the area cancels work that is no longer needed.

Previously loaded sheets are available offline, including after a restart. Missing areas use [GURS DOF025](https://www.e-prostor.gov.si/podrocja/drzavni-topografski-sistem/daljinsko-zaznavanje/) (25 cm) where available, including at overview scales, when the limit is reached, or if WebView2 or the viewer is unavailable. The integration uses the public viewer and may require updates if its interface changes. Check positions on site when accuracy matters.

### Optional custom map for private builds

The CLSS cache requires no setup. A separately configured private build can override the automatic map with a local GURS DOF025 file. It expects a GeoTIFF with a model transformation matrix, PixelIsArea registration, D96/TM (EPSG:3794) coordinates, and a resolution of 0.25 m per pixel.

1. Supply a compatible, lawfully obtained image at `references/orchard-orthophoto.tif`.
2. Copy [OrchardLocation.example.cs](src/OrchardLocation.example.cs) to `src/OrchardLocation.local.cs` if the local file does not already exist. Set the center to the image midpoint in easting and northing.
3. Rebuild the application. The local configuration takes precedence over the example.

A compatible orthophoto opens automatically before you load online imagery. Search for a place or coordinates to switch to the online view. Without a compatible image the app goes straight to the online map.

## Getting started

English is the default. Open the gear icon and choose **Settings → Language**. You can change back at any time under **Nastavitve → Jezik** or **Einstellungen → Sprache**. My Garden Planner saves your choice in `Data/language.txt`. Cultivar names, notes and the original reference books stay in their original language.

1. Click **Add plant** and choose **Apple** under **Fruit species**.
2. Search for **Beličnik** in **Variety** and review **Variety details**.
3. Choose a rootstock or **Unknown**. Set the status to **Planned** or **Planted**.
4. Add a location, planting date, photos, or notes as needed. Click **Save plant**.
5. Find the tree in the list. Use **Edit plant** and **Save changes** to update it.
6. Open **Calendar** and choose **Edit** beside a plant under **No ripening date**. Add a period and save to see it on the timeline.
7. Choose **Backups → Export backup** and keep the ZIP on a separate device.

## Technology stack

| Component | Implementation |
| --- | --- |
| Desktop interface | C#, WPF, [XAML](src/Main.xaml), .NET Framework |
| Orchard records | [Local JSON storage](src/Store.cs), managed photo files, ZIP backups |
| Harvest calendar | [Annual ranges and WPF timeline](src/Harvest.cs) |
| Cultivar search | [C# catalog](src/Catalog.cs) and UTF-8 TSV resources |
| Map | [WPF and GeoTIFF](src/Map.cs), [online maps](src/OnlineMap.cs), [automatic imagery and Google Maps links](src/AutoMaps.cs), [tile client](src/MapTiles.cs) |
| Build and tests | Windows PowerShell, Framework C# compiler, [test harness](src/Test.cs) |


## Privacy and local data storage

The journal and local map require no cloud service. Opening **Location** or the location picker automatically requests imagery when using the online map. The app does not request map tiles at startup. Each selected provider (EOX, GURS, basemap.at, swisstopo or OpenAerialMap) receives your IP address and the requested tile area, which can reveal the approximate orchard location. The app renders markers locally and sends no tree records, notes or personal photos.

The app caches viewed tiles under `%LOCALAPPDATA%\My Orchard Public` in separate `CLSS-2023-2025`, `GURS`, `EOX2016`, `basemap.at`, `swisstopo` and `OpenAerialMap` folders. These caches can reveal viewed areas. The CLSS folder includes downloaded sheets, the viewer profile and the local request counter. The viewer receives the centers of requested kilometre squares. Map caches are separate from orchard backups.

Use a private, writable directory outside any automatically shared folder.

| Local path | Contents |
| --- | --- |
| `Data/orchard.json` | Active and archived plants, archive dates and reasons, ripening periods, notes and optional coordinates |
| `Data/theme.txt` and `Data/plant-sort.txt` | Local palette and plant sort preferences |
| `Data/harvest-view.json` | Last harvest view, expanded species and pinned day (excluded from orchard backups) |
| `Data/Photos/` | Managed copies of personal photos |
| `references/orchard-orthophoto.tif` | Optional private map |
| `src/OrchardLocation.local.cs` | Private build-time map center |
| `references/*.pdf` | Seven compressed offline reference books |

**Restore backup** replaces the current orchard and first saves a safety copy in `Data`. The ZIP includes active and archived plants, personal variety descriptions, user-added suggestions and personal photos. Keep separate copies of the books, map, and local configuration.

Git ignores private paths and build outputs. A locally built executable can contain the orchard center. Keep it, backup archives, and personal screenshots out of public issues and pull requests.

## Roadmap

See the [project roadmap](ROADMAP.md) and [changelog](CHANGELOG.md).

These are proposed priorities for community discussion. They are not shipped features or release commitments.

- **Asset licensing** — document redistribution rights for bundled assets.
- **Regional cultivars** — expand documented synonyms, cited descriptions, and reusable cultivar photographs for underrepresented fruit types.
- **Map setup** — let growers configure a compatible local image and its center without recompiling.

## Separate asset pack

The standard development build keeps large static images and search indexes in **Data/My Orchard.assets.zip**. The Windows release initially includes the pack beside the EXE for compatibility; the app moves it to Data only after successful startup. The pack is deterministic: unchanged inputs produce the same SHA-256 hash, so compatible updates can skip it. The journal and personal photos remain in Data; the static pack and WebView2 bridge DLLs are excluded from journal backups. For 0.9.0, use `src/build-distribution.ps1` to create the branded My-Garden-Planner-<version>-Windows.zip and the legacy-compatible My-Orchard-<version>-Windows.zip from the same built executable. The latter is required for 0.8.x auto-updates. Keep the previous patch protocol for compatible delta updates. The optional "src/build.ps1 -LegacyEmbedded" build remains available for development compatibility testing, but is no longer a second public package. Include SHA-256 checksums for the full ZIP and compatible update ZIP. Version 0.8.3 and later support the separate pack in the standard Windows ZIP.

## Preparing update packages

After creating and verifying the complete Windows ZIP for the new version, use "src/build-update-patch.ps1" with the previous verified full release ZIP, new full ZIP, existing output directory, and base and target versions. Upload the resulting smaller ZIP alongside the full ZIP, and append its exact ChecksumLine to SHA256SUMS.txt before publishing. The updater selects a patch only if it matches the installed version and is smaller than the full release. Additional direct patches for older versions are optional; no intermediate installations are required.

## Contributing

Read the [contribution guide](CONTRIBUTING.md). For vulnerabilities, follow the [security policy](SECURITY.md).

Growers, pomologists, photographers, translators, and developers can all help. A correction with a page reference is as useful as a code change.

- **Cultivar records** — include the fruit species, original spelling, source, edition, and page or accession number. Provide evidence for synonyms and preserve conflicting accounts separately.
- **Photos** — document cultivar identity, photographer, source URL, reuse license, and any edits. Avoid images that reveal private locations.
- **Bug reports** — include Windows version, reproduction steps, and expected and actual behavior. Use fictional trees and remove identifying information.
- **Code changes** — keep changes focused, check the [Git allow-list](.gitignore), and test in a clean working copy.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\src\build.ps1 -Test
```

The tests use temporary orchard records and separate processes to exercise persistence. Without a local map, the test harness generates a synthetic GeoTIFF. It also checks catalog links, image decoding, and backup recovery.

## License

Original My Garden Planner code is licensed under the [MIT License](LICENSE), copyright 2026 Miha Katnik. The grant excludes datasets, photographs, icons, reference works, and third-party material. See [Third-party notices](THIRD_PARTY_NOTICES.md) before redistribution.

The [original 73 fruit icons and their preview sheet](references/fruit-icons/LICENSE.md) are offered under [CC0 1.0 Universal](CC0-1.0.txt) to the extent permitted by law.

Third-party material has separate terms. Consult the [photo register](Catalog/variety-photos.tsv) for attribution and license links, including [National Fruit Collection](https://nationalfruitcollection.org.uk/) material under the Open Government Licence and images under various Creative Commons licenses. Preserve required credits and comply with the applicable terms for adaptations.

Redistribution rights for the reference books and compiled datasets still require review. Access to a source document does not establish permission to redistribute it.
