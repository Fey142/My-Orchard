# Changelog

## Unreleased

## 0.9.1

### Backups and location search

- Restore a valid backup even if the current garden has missing or damaged photos. A new prompt in English, Slovenian and German lets you cancel or save a recovery copy with all records and usable photos. The ZIP keeps the original photo references and any damaged files separately under `Recovery/`.
- Check the incoming ZIP before replacing photos. Reject incomplete backups and keep manual exports and pre-update backups strict.
- Find towns whose names begin with numbers, including 100 Mile House and 108 Mile Ranch. Invalid coordinates still show a validation message.

### Updates and packaging

- Use the renamed My-Garden-Planner GitHub repository for release checks and exact download URL validation. Install 0.9.1 manually when upgrading from 0.9.0 or earlier.
- Clean up downloaded packages, extracted files and rollback copies after a confirmed update. Keep recovery files if installation fails.
- Share one distribution file list between the installer code and both packaging scripts. Build the image and search index pack with the same Windows PowerShell runtime from either shell.
- Rename the multi-species catalog table to `Catalog/variety-details.tsv`. The app can still read the former `saskatoon-details.tsv` when the new table is absent.
- Update the Windows instructions, catalog guide, image inventory and upgrade guidance for all 75 species.

## 0.9.0

### Branding and compatibility

- Rename My Orchard to My Garden Planner with a new garden-themed icon, app title and localized backup prompts. Keep the existing journal format, data directory, map-cache path and update protocol.
- Provide a branded portable distribution and an identical-binary compatibility distribution for existing My Orchard installations. Verify upgrades and rollback without changing personal records.

## 0.8.6

### Localization

- Use Mirabolana as the Slovenian name of cherry plum (Prunus cerasifera), preserving the previous Češnjeva sliva label as a searchable alias and maintaining existing plant identities.

### Catalog

- Add 1,379 sourced cultivar and named selection entries across the remaining 15 fruit types, with English, Slovenian and German summaries and source links. Distinguish documented hybrids, historical names, research selections and ornamental strawberry-tree cultivars. Retain Japanese wineberry without verified cultivars.

- Add Japanese rose hip (Rosa rugosa) as a distinct berry species with localized names and an original AI-generated species photograph, retaining the general rose hip entry. Keep the flower and bud visible in the panoramic card header. Add a dedicated generated fruit icon rather than reusing the ordinary rose hip icon.

- Add 25 sourced Japanese rose hip cultivars, fruit selections and research accessions, with English, Slovenian and German summaries. Distinguish hybrids, sparse-fruiting ornamental cultivars and unverified fruit traits.

- Add 57 sourced loquat, rowan and service tree cultivar and selection entries with localized descriptions. Identify five documented rowan hybrids and their parent species in descriptions; retain European crabapple without named cultivars.

- Add 100 sourced cherry plum, Nanking cherry and blackthorn cultivar, historical designation and selection entries with English, Slovenian and German summaries; label documented and possible interspecific crosses and uncertain parentage rather than treating all as pure species.

- Add 197 sourced pecan and pistachio cultivar and selection entries with localized descriptions; mark 45 male pistachio pollinizers so they cannot have ripening dates or appear in the calendar. Pecan flowering types I and II remain fruit-bearing.

- Add 60 sourced Akebia and Schisandra cultivars and selections (36 and 24 respectively), including original-name aliases, localized summaries, documented species and hybrid ancestry, and distinctions between registered cultivars and research selections.

- Add 215 sourced boysenberry, American cranberry, goji and sea buckthorn cultivar and selection entries (13, 76, 46 and 80), with localized descriptions; mark 12 verified male sea buckthorn pollinizers. Retain wild bilberry without named cultivars. Keep male-sterile fruit-bearing goji selectable in the calendar.

## 0.8.5

### Calendar

- Align the no-plants-ripening message vertically with the selected date and center the entire summary vertically between the graph and the outer card border, preserving its left alignment.

- Identify documented male pollinator cultivars automatically, display Pollinator instead of a ripening period, disable the date picker and exclude them from every harvest-calendar view.

### Localization

- Use Bavarski kivi and Rumeni dren as the Slovenian names of Kiwiberry and Cornelian cherry throughout the app while preserving previous names as searchable aliases and retaining existing plant identities.

### Catalog

- Add 130 sourced cultivar and selection entries for kiwiberry, jujube, Japanese quince, autumn olive and Cornelian cherry, with English, Slovenian and German summaries and source links. Distinguish male pollinizers, trade names and registration candidates where documented.

## 0.8.4

### Calendar

- Make the selected-day harvest summary about 20 percent more compact than before, center it vertically while keeping the left alignment, use white text in dark palettes, and let users click a plant to edit that exact record.

### Distribution

- Move static species and cultivar images, fruit icons, panorama, PDF search indexes and the place search index into a stable, read-only Data/My Orchard.assets.zip pack (excluded from journal backups). Keep a legacy embedded build for older updaters. Load both WebView2 bridge libraries from Data, including during updates.

## 0.8.3

### Updates

- Make available updates more visible with a larger red arrow inside a red circle next to the Settings icon.
- Prefer a smaller verified update ZIP containing only changed distribution files when available for the installed version, with the full package as fallback.
- Display downloaded and total MB and transfer speed; show only the current release changes in the confirmation dialog.

## 0.8.2

### Updates

- Check GitHub Releases silently at startup or manually in Settings. A small green arrow marks an available update.
- Download and verify the portable package, back up the journal and replace only distribution files through an external updater process.

### Plants

- Show separate empty messages when there are no planted, planned or active plants. Search and filter guidance appears only when relevant records exist.
- Use plant terminology instead of tree terminology in English list, map, editor and backup messages.

## 0.8.1

### Location

- Save, rename, recenter and delete named map bookmarks. A bookmark restores the map center and zoom without selecting a plant or changing the orchard collection.
- Include bookmarks in local storage and ZIP backups. Older backups open with an empty bookmark list.
- Search for D96/TM easting and northing or WGS84 latitude and longitude in decimal degrees or degrees, minutes and seconds. Invalid coordinates leave the map in place.

## 0.8.0

The main tabs are now **Plants**, **Location** and **Calendar**. The map and harvest tools remain in their familiar positions.

### Calendar

- Turn off **Show planned plants** to limit all three calendar views, counts and undated lists to planted plants. The calendar remembers this choice after restart.
- Distinguish planted and planned plants with green and amber bands and a two-item legend in all three calendar views. Grouped timelines show shared dates in olive (#898D4A) across all themes.

### Plants

- Replaced the drawn orchard with a panoramic image in empty views and on cards without species artwork.
- The Archived filter now shows a dedicated empty message when the archive is empty. Search and filter suggestions appear only when archived plants exist but none match.

### Location

- Fixed loading at maximum zoom-out by using Windows TLS defaults. Showing Retry no longer resizes the map or starts a new request.
- Show download and preparation progress in English, Slovenian and German using tile counts, received bytes or processed image rows. An indeterminate bar covers work of unknown length.
- Use overview imagery for wide views and switch to local 16 cm POF sheets at orchard scale in Slovenia. Keep the last usable imagery aligned with the map during loading or provider outages.
- Reuse pending tiles, cancel obsolete requests and limit concurrent downloads. A single Retry action lets users retry a failed view without an automatic retry loop.

## 0.7.1

### Orchard Map in Slovenia

- Prefer GURS CLSS 2023–2025 POF RGB imagery at 16 cm per pixel. The map selects visible 1 km squares and aligns adjacent sheets in D96/TM.
- Save validated GeoTIFFs and reduced overviews locally for offline use. Downloads start only after the map settles at orchard scale, with a limit of 10 visible sheets and 20 download attempts per rolling 24 hours.
- Use DOF025 for areas without available POF imagery. The footer identifies the imagery source and the map keeps existing plant coordinates and markers.
- Use the public CLSS viewer through Microsoft Edge WebView2 to locate new sheets. Previously downloaded sheets work offline. The Windows ZIP includes both required DLLs.

## 0.7.0

### Plant archive

- Choose **Archive** on a plant card to keep a record of a plant you removed or no longer plan to grow. Add an optional reason in your own words. My Orchard records the local date when you confirm and displays it as DD-MM-YYYY.
- Search **Plants → Archived** to review the original status, location, photos, notes and other details. The active lists, map, harvest calendar and active counts exclude archived plants.
- Use the circular arrows to restore the previous Planted or Planned status. ZIP backups include archived plants. Existing records from earlier versions open as active.
- The shredder in **Archived** and the trash icon on a plant card or in **Edit plant** now ask for confirmation on the button itself. Click **Confirm deletion** to delete permanently. Press **Esc** or click elsewhere to cancel without losing unsaved edits.

### Plant cards and navigation

- The top bar shows the running version beside **My Orchard**. The taller plant header shows more of the species illustration and blends it into the background with less visible banding.
- The **+** beside **Photos** adds pictures without an empty upload area on the card. Archive and delete stay at the bottom as you scroll. Button borders now render correctly at 125% Windows scaling.
- Empty views keep the orchard illustration in proportion as the window resizes. When there are no planned plants, the shortcut in **Planned** opens the form with that status selected.
- New controls and tooltips are available in English, Slovenian and German.

### Harvest Overview

- All three views now share a crosshair, date marker and list of plants ripening on the selected day. Click to pin a date. Click another day or use the arrow keys to move the pin. Click the pinned day again or press **Esc** to release it.
- The pinned date survives view changes and restarts. Each timeline includes a short usage hint and an entry count. **Individual plants** shows the ripening legend, and grouped views also explain overlapping varieties.

## 0.6.0

### Plant cards and photos

- A shorter header brings planting date, ripening period, location and rootstock together below the variety. Empty fields disappear, and the description starts directly below the header.
- All 74 species have new AI-generated illustrations. The header shows the species, while verified cultivar photos and personal photos have separate sections.
- Use the pencil beside the species name to edit a plant. The Plants list now includes scientific names, with compact labels for grouped species such as *Amelanchier spp.* The add form now says **Save plant**.

### Personal descriptions and suggestions

- Edit a variety description for one plant, starting with the reference summary when available. Clearing the personal text restores the catalog description. Paragraphs and personal notes are preserved separately.
- Saving a plant remembers custom species, varieties and rootstocks as searchable **User added** choices. Varieties and rootstocks stay with their species. These choices survive plant deletion and are included in backups.
- Remove a personal suggestion with its trash button or **Shift+Delete**. Saved plants and built-in entries stay unchanged.

### Rootstocks and languages

- The catalog now covers **359 documented species and rootstock combinations across 50 species**, including propagation options and trial selections. Sources are listed in the catalog. Check compatibility before grafting.
- Choose **Own roots (ungrafted)** wherever the rootstock field is available. The picker starts blank and offers **Unknown**. Search and display names support English, Slovenian and German.
- Medlar now appears as *Mespilus germanica*. Its rootstock options include quince MA, BA and BA 29, hawthorn and wild pear seedlings.
- **Daylight Blaze**, **Mossy Midnight** and **Charcoal Grove** keep their English names in every language.

## 0.5.0

### Language settings

- Choose **English**, **Slovenščina** or **Deutsch** under **Settings → Language**. The interface updates immediately and keeps unsaved plant edits. English remains the default. My Orchard remembers the choice after restart.
- Translated the plant list and forms, calendars, orchard map controls, Harvest Overview, reference and PDF controls, backup dialogs and messages. Adjusted narrow layouts for longer labels.

### Species and variety details

- Added Slovenian and German names for all 74 fruit species. Search by a translated name to find the same catalog entry, varieties and rootstocks.
- Added offline Slovenian and German translations of 472 distinct cultivar summaries, including Saskatoon. Each summary retains its source and edition information. New or edited summaries fall back to English until a translation is available.
- Language changes preserve stored plant records, cultivar names, personal notes and original reference documents.

## [0.4.0](https://github.com/Fey142/My-Garden-Planner/releases/tag/0.4.0)

### Plants and photos

- **All fruit species** lists only species in your orchard, including planned plants. Different varieties and recognized aliases share one option. Search and status filters leave the choices available. Removing or reclassifying the last plant of the selected species returns the filter to **All fruit species**. Both plant forms still offer the full catalog.
- Use the **Sort by** icon to order plants by **Ripening time**. Plants with the same start date follow alphabetical order and undated plants come last. The plant card now shows the ripening period.
- The list uses species icons even when a plant has personal photos. Remove a photo with **×** and choose **Undo** within five seconds to restore its position. The original file stays untouched.

### Appearance and navigation

- Choose **Daylight Blaze**, **Mossy Midnight** or **Charcoal Grove** in **Settings → Color Palette**. The app applies the palette immediately and remembers it after restart.
- **Add plant** now sits beside the plant count. Compact icons open **References**, **Backups** and **Settings**. Dialog close buttons are centered and the toolbar highlight clears when a panel closes.

### Ripening calendar

- The picker shows three consecutive months and centers the month you select. A start date still marks seven days, including across New Year.
- If a new selection exceeds 100 days, the picker tries reversing the dates once. It reports the correction or asks you to shorten the period before confirming.

### References and cultivars

- Read all seven books inside My Orchard. Scroll continuously, zoom around the pointer with **Ctrl + mouse wheel**, toggle full screen with **F11** and search the current book offline with **Ctrl + F**. **Open PDF** in a cultivar description jumps to the cited section.
- Explore 46 **Saskatoon** cultivars with synonyms, offline descriptions and source links. The **Rdeči delišes** apple now has a corrected photograph.

## [0.3.0](https://github.com/Fey142/My-Garden-Planner/releases/tag/0.3.0)

### Harvest Overview

- Set an optional **Ripening period** in **Add plant** or **Edit plant**. Choose a start day to highlight seven consecutive days, extend the end date or clear the period. Ranges can cross months and New Year. The app stores the day and month separately from **Planting Date**.
- **Individual plants** lists plants in ripening order with the full date range, species, variety and location. Weekly divisions and hover details help you read the annual timeline.
- **Group by species** lets you expand and collapse each species. **Group everything** combines the whole orchard in one row. Green marks recorded periods, dark green shows overlapping varieties and gaps stay empty.
- Move the pointer across the combined timeline to see which plants ripen on a given day. Click to pin the date or use the left and right arrow keys. The app remembers the view, expanded species and pinned day after a restart.
- Edit plants directly from the overview. Saving refreshes the calendar and the **No ripening date** list. Existing records from 0.2.2 appear there until you enter a period.

### Layout and data preservation

- The navigation tabs move to a second row in narrow windows.
- Editing a plant preserves its original latitude and longitude when the map position has not changed. Orchard backups include the new ripening periods.

## [0.2.2](https://github.com/Fey142/My-Garden-Planner/releases/tag/0.2.2)

### Plant records

- The main list and forms now use **Plants**, **Add plant**, **Edit plant** and **Search plants**. The **Delete** button has a red trash icon.
- **Planting Date** accepts a year, a month and year, or a full date. You can also leave it blank. Saved records keep exactly the precision you chose, including existing year-only dates.
- Sort plants alphabetically by species and variety or by planting year in either direction. Undated plants appear last when sorting by year. The app remembers your choice after restart and keeps filters and the current selection when you change the order.

### Species and varieties

- The species picker shows the English name, scientific name and available alternative names in one entry for each of the 74 fruit types.
- Added 159 searchable cultivar entries with source links and synonyms where available, including 82 for haskap, 25 for medlar and 52 for mulberry. Updated the haskap species photograph.
- **Rootstock** now follows the selected species. It is hidden for 24 fruit types, including currants and cranberries. Switching to one of these species prevents a previous rootstock from being saved with it.
- Choose **Chance seedling** under **Variety** for any species. Where applicable, the app fills in the rootstock. Switching to a named variety clears only the automatic value and preserves a manual choice, even after reopening the record.

## [0.2.1](https://github.com/Fey142/My-Garden-Planner/releases/tag/0.2.1)

- Added 29 pawpaw cultivars from six sources. Search offline using Pawpaw, Asimina or Asimina triloba.
- Merged duplicate Boskopski kosmač apple entries. The historical spelling Boskoopski kosmač remains searchable, and existing records retain their photos, descriptions and citations.
- Included seven compressed PDFs for offline reading, covering six editions of Sadni izbor and Martin Humek’s Praktični sadjar (1923).
- Updated Git tracking rules, PDF file sizes and SHA-256 checksums for the reference library.
- Updated the application version, map client identifier, README, user guides and third-party notices for 0.2.1.
- Expanded automated tests for pawpaw searches, cultivar aliases and compatibility with existing tree records.

## 0.2.0

- Added offline header photographs for all 74 fruit species. A matching cultivar photograph still takes priority.
- Preserved the aspect ratio of portrait photographs and added source and license details on hover.
- Added a [species photo register](Catalog/species-photos.tsv) and automated checks for image selection and offline loading.

## [0.1.0](https://github.com/Fey142/My-Garden-Planner/releases/tag/0.1.0)

First public release for Windows 11. The portable ZIP includes the application, local catalog, user guide and credits.

### Features

- Manage planned and planted trees in a searchable Windows desktop list with notes, photos and optional locations.
- Search a local fruit catalog by species, cultivar, synonym or rootstock, and enter unlisted varieties.
- Read source-linked cultivar summaries and view available cultivar images and local reference books.
- Place and revisit tree markers on a compatible local orthophoto.
- Save orchard records locally and export or restore ZIP backups.
- Open the seven optional books from local files. Building requires no PDFs.
- Explore automatic regional imagery, a local GeoNames place search and an optional Open in Google Satellite browser link.
- View worldwide EOxCloudless satellite imagery and enter locations in decimal degrees.
- Use GURS DOF025 aerial imagery in Slovenia and select **Add tree here** to start a tree record at a map location.

### Repository preparation

- Documented building from source, external book verification, local storage, and the optional map.
- Added the MIT grant for original project code, third-party notices, contribution and security guidance, a roadmap, and GitHub issue forms.
- Removed 23 rootstock citations and their source record. Kept the Slovenian Fruit Selection entries.
- Expanded the credits for ten photographs and documented the CC0 dedication for the fruit icons and preview sheet.

### Redistribution

Review [distribution restrictions](THIRD_PARTY_NOTICES.md) before publishing source, data or binaries.
