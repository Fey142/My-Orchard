# Third-party notices and redistribution review

The [MIT grant](LICENSE) covers original My Orchard code. A checkout and a compiled application contain material with other rights. This inventory records the available evidence. It does not certify permission to redistribute the complete repository or a binary.

## Species illustrations

The [species image register](Catalog/species-photos.tsv) maps 74 illustrative images generated with ChatGPT in December 2026 to catalog species IDs. The project owner supplied the original PNGs. The app embeds JPEG copies at the original 1536 × 1024 resolution. These images represent species and do not authenticate cultivars. No third-party photo credits or CC0 designations from earlier species images apply to these replacements.

## Cultivar photographs

Use [variety-photos.tsv](Catalog/variety-photos.tsv) as the **per-image attribution register**. Match the filename under `Catalog/variety-photos/` to **File**. Retain the accession or title, **Author**, **Source**, **License**, **LicenseURL**, and identification notes. Some photographs are linked to several cultivar records. The counts below group by distinct filename.

| Recorded terms | Files | Conditions to check |
| --- | ---: | --- |
| [Open Government Licence v2.0](https://www.nationalarchives.gov.uk/doc/open-government-licence/version/2/) | 19 | Preserve provider attribution and version-specific terms. |
| [Open Government Licence v3.0](https://www.nationalarchives.gov.uk/doc/open-government-licence/version/3/) | 763 | Preserve provider attribution and check exclusions. |
| CC BY [2.0](https://creativecommons.org/licenses/by/2.0/), [3.0](https://creativecommons.org/licenses/by/3.0/), [4.0](https://creativecommons.org/licenses/by/4.0/) | 27 | Credit the creator and source, link the applicable license and record edits. |
| CC BY-SA [2.0](https://creativecommons.org/licenses/by-sa/2.0/), [3.0](https://creativecommons.org/licenses/by-sa/3.0/), [3.0 Germany](https://creativecommons.org/licenses/by-sa/3.0/de/), [4.0](https://creativecommons.org/licenses/by-sa/4.0/) | 182 | Retain attribution. Distribute adaptations under the applicable share-alike terms. |
| [CC0](https://creativecommons.org/publicdomain/zero/1.0/) | 7 | Retain provenance. Check rights outside the dedication. |
| Public domain | 4 | Verify each file page and the applicable jurisdiction before relying on the designation. |

**National Fruit Collection, Brogdale — Crown copyright.** Contains public sector information licensed under the Open Government Licence v2.0 and v3.0 as identified per file above. The [collection’s copyright statement](https://nationalfruitcollection.org.uk/) excludes logos. Check third-party rights and avoid implying endorsement.

[Wikimedia Commons](https://commons.wikimedia.org/wiki/Commons:Reusing_content_outside_Wikimedia) hosts material under multiple terms. Consult each linked file page. For public-domain claims, see [Bing Cherries](https://commons.wikimedia.org/wiki/File:Bing_Cherries_(USDA_ARS).jpg#Licensing), [Ciliegia ferrovia](https://commons.wikimedia.org/wiki/File:Ciliegia_ferrovia.jpg#Licensing), [Diospyros kaki](https://commons.wikimedia.org/wiki/File:Diospyros_kaki_20101123_c.jpg#Licensing), and [Pear La France](https://commons.wikimedia.org/wiki/File:PearLaFrance.jpg#Licensing).

### Attribution and distribution

- The register lists 1,002 JPEG files. Three pairs have identical file contents under separate source records (Telamon, Boiken and Court Pendu Plat). Retain the source-specific OGL versions for both records in each pair.
- The seven INRA DIST photographs credit Jean Weber as photographer. For Rajka and Rebella, retain the Commons credit DesClics and the embedded artist credit Jean DELESTIENNE. Apply the recorded CC BY-SA 4.0 conditions despite the less restrictive EXIF label. For Arkansas Black, retain the Commons author Gphoto and the copyright credit to Gabriel Stiritz.
- A Wikimedia thumbnail URL in the Identity field indicates a resized source rendition. Keep prior notices, license versions and author credits. Record further changes such as cropping or retouching when redistributing.
- Include this notice and the [complete photo register](Catalog/variety-photos.tsv) in an accessible form with any authorized distribution, including an executable. The license review covers the recorded terms and available metadata. It cannot establish the chain of title of every upload.

## Other graphics and maps

| Material | Status |
| --- | --- |
| [Original 73 fruit icons and preview sheet](references/fruit-icons/LICENSE.md) | Generated with ChatGPT for My Orchard. Miha Katnik applies [CC0 1.0 Universal](CC0-1.0.txt) to his rights in these works. This dedication excludes cultivar photographs. |
| `src/Orchard.ico` and embedded visual artwork | The build can render the application icon using [Art.cs](src/Art.cs). Confirm rights in rendered artwork and any inputs separately from the code. |
| Place search | Place names and coordinates © [GeoNames](https://www.geonames.org/) under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). [Source files](https://download.geonames.org/export/dump/) include cities500.zip, SI.zip, countryInfo.txt and admin1CodesASCII.txt. [Preparation script](src/prepare-places.cjs) filters populated places, deduplicates IDs, normalizes names, selects aliases and adds region and country labels. The compressed index in Catalog/places.tsv.gz is bundled with the executable. No GeoNames web service is used. |
| Automatic country selection | [Natural Earth](https://www.naturalearthdata.com/about/terms-of-use/), public domain. [MapRegions.tsv](src/MapRegions.tsv) contains the exterior rings for SVN, AUT and CHE extracted from [1:10m Admin 0 Countries](https://github.com/nvkelso/natural-earth-vector/blob/master/geojson/ne_10m_admin_0_countries.geojson). Used only as a guide to imagery coverage. |
| Austria | [© basemap.at](https://basemap.at/orthofoto/) Orthofoto, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The app scales the imagery and adds markers. Keep the attribution visible. |
| Switzerland | [SWISSIMAGE](https://www.swisstopo.admin.ch/en/orthoimage-swissimage-10), © swisstopo. Follow [source attribution guidelines](https://www.swisstopo.admin.ch/en/source-reference-ogd-swisstopo) and [geoservice usage limits](https://www.swisstopo.admin.ch/en/faq-free-geodata). |
| OpenAerialMap | [Open Imagery Network contributors](https://openaerialmap.org/about/), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Images from the [public tile service](https://global.imagery.hotosm.org/) are scaled, displayed with markers and overlaid on EOX. Black edge padding is treated as transparent. Retain the attribution when sharing. |
| Google Maps | The optional [Google Maps URL](https://developers.google.com/maps/documentation/urls/get-started) opens an external satellite view. No Google imagery or SDK is distributed. |
| Satellite · World and Auto background | EOxCloudless https://cloudless.eox.at by EOX IT Services GmbH (Contains modified Copernicus Sentinel data 2016 & 2017). The [2016 mosaic](https://cloudless.eox.at/license-non-commercial) is licensed under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The app scales images and draws markers locally. Keep attribution visible in screenshots. Tiles load on demand and are cached locally under [EOX fair use guidelines](https://cloudless.eox.at/documentation/faq). No imagery is bundled. Newer mosaics have different terms. |
| GURS CLSS POF RGB | Geodetska uprava Republike Slovenije (GURS), CLSS 2023–2025, POF RGB, 16 cm. [CLSS viewer](https://clss.si/) · [Download instructions, pp. 7–8](https://assets.flycom.si/clss/navodila_pregledovalnik_clss.pdf#page=7) · [GURS terms](https://www.e-prostor.gov.si/dostopi/javni-dostop/) · [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The app locally aligns and scales on-demand sheets and overlays plant markers. Keep the provider, product and period visible when sharing. No sheets are bundled. |
| GURS DOF025 | Geodetska uprava Republike Slovenije, DOF025, current public WMTS layer as accessed on the date shown in the map footer. [GURS terms and service](https://www.e-prostor.gov.si/dostopi/javni-dostop/) · [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Tiles are displayed at the selected scale with local tree markers. Retain the source, dataset and applicable data date when sharing screenshots. The service access date is distinct from the flight date. No imagery is bundled. |
| README badges and Windows symbols | Badges are served by [Shields.io](https://shields.io/). Windows fonts and glyphs are platform resources. No font redistribution rights are granted. |

## Data and publications

**Clearance required before publication.** The [source register](Catalog/sources.tsv) maps IDs in [entries.tsv](Catalog/entries.tsv) to publications. A citation establishes provenance. Permission to republish a compilation, extract, image or text needs a separate basis.

| Source or record | Material and review finding |
| --- | --- |
| `SI22`, `SI26`, [selection.tsv](Catalog/selection.tsv) | Slovenian selections for 1928, 2010, 2014, 2018, 2022 and 2026. Consult the [edition guide](Catalog/Sadni-izbor.md). Verify publisher terms for each edition, including tables, images and substantial extracts. |
| [Humek1923.tsv](Catalog/Humek1923.tsv) | Martin Humek, [Praktični sadjar](https://dlib.si/details/URN%3ANBN%3ASI%3ADOC-USN4KIMJ), NUK/dLib. Verify the work and digitization terms independently, including for the [1928 selection](https://www.dlib.si/details/URN:NBN:SI:DOC-W50FIQGS). |
| `RS25`, `K25` | Slovenian public-sector publications. Verify publication-specific reuse conditions and attribution. |
| `B25`, `BIF`, `KP`, `PO`, `PS`, `BTA`, `BTN` | Bilje, Kozjanski park, Porenta and Battistini sources. No blanket permission established for republication of nursery or regional lists. |
| `NFC` | National Fruit Collection accession information. Apply the source-specific terms above. |
| Image-derived suggestions | Source IDs beginning with IMG_ identify individual image records. Check the accession or original filename against the [register](Catalog/variety-photos.tsv). |
| Kiwiberry, jujube, Japanese quince, autumn olive and Cornelian cherry (0.8.5) | Named cultivars, documented aliases and original short factual summaries cite the relevant extension services, breeders, arboreta, studies and nursery sources in Catalog/sources.tsv. No source photographs or source PDF copies have been added for these five groups. |
| Expanded catalog (0.8.6) | 1,379 named cultivar and selection records with independently worded factual summaries and source links; includes research selections and historical names. No source images or publications are bundled by this addition. Review source-specific reuse terms before redistribution. |
| Other data | Review species names, aliases, summaries, comparison tables and identification citations independently. [Wikidata structured data](https://www.wikidata.org/wiki/Wikidata:Licensing) is CC0. Referenced photographs and external sources have separate terms. |

The [book manifest](references/books.csv) identifies seven optional PDFs. The repository includes compressed copies as separate files. The PDFs remain separate from the executable. The embedded search indexes (`Catalog/pdf-search-*.gz`) contain normalized text and character positions derived from those editions. The same source terms apply to these indexes. The project MIT license does not cover the PDFs. The project owner reports that redistribution of all seven books is permitted. No independent license verification is recorded here. Do not redistribute books or private imagery without permission.

## Software and services

- The Windows application uses Microsoft .NET Framework, WPF, system libraries and the Framework C# compiler. Building uses Windows PowerShell. These are externally installed Microsoft components governed by their own [product terms](https://www.microsoft.com/en-us/useterms/).
- The optional book verification script uses Windows PowerShell. The first build retrieves [Microsoft.Web.WebView2 1.0.4402.50](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4402.50) for CLSS. The portable app includes the WebView2 Core .NET assembly and the x64 loader. Include the following SDK notices with distributions.
- Online map data © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright), under the [Open Database License](https://opendatacommons.org/licenses/odbl/1-0/). Keep attribution visible. Standard raster tiles are loaded on demand from the OpenStreetMap Foundation under its [tile usage policy](https://operations.osmfoundation.org/policies/tiles/). Do not package cached tiles. For higher traffic, arrange a suitable provider before distributing widely.

## Microsoft WebView2 SDK

~~~text
Copyright (C) Microsoft Corporation. All rights reserved.

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions are
met:

   * Redistributions of source code must retain the above copyright
notice, this list of conditions and the following disclaimer.
   * Redistributions in binary form must reproduce the above
copyright notice, this list of conditions and the following disclaimer
in the documentation and/or other materials provided with the
distribution.
   * The name of Microsoft Corporation, or the names of its contributors
may not be used to endorse or promote products derived from this
software without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS
"AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT
LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR
A PARTICULAR PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT
OWNER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT
LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE,
DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY
THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT
(INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
~~~

~~~text
NOTICES AND INFORMATION
Do Not Translate or Localize

This software incorporates material from third parties. Microsoft makes certain
open source code available at https://3rdpartysource.microsoft.com, or you may
send a check or money order for US $5.00, including the product name, the open
source component name, and version number, to:

Source Code Compliance Team
Microsoft Corporation
One Microsoft Way
Redmond, WA 98052
USA

Notwithstanding any other terms, you may reverse engineer this software to the
extent required to debug changes to any libraries licensed under the GNU Lesser
General Public License.

----------------------------------------------------------------

Antlr3.Runtime 3.5.2-rc1 - BSD 3-Clause

[The "BSD license"]
Copyright (c) 2011 The ANTLR Project
All rights reserved.

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions
are met:

 1. Redistributions of source code must retain the above copyright
    notice, this list of conditions and the following disclaimer.
 2. Redistributions in binary form must reproduce the above copyright
    notice, this list of conditions and the following disclaimer in the
    documentation and/or other materials provided with the distribution.
 3. Neither the name of the copyright holder nor the names of its
    contributors may be used to endorse or promote products derived from
    this software without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE AUTHOR ``AS IS'' AND ANY EXPRESS OR
IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES
OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE DISCLAIMED.
IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR ANY DIRECT, INDIRECT,
INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT
NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE,
DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY
THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT
(INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF
THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.

---------------------------------------------------------

---------------------------------------------------------

StringTemplate4 4.0.9-rc1 - BSD 3-Clause

[The "BSD license"]
Copyright (c) 2011 The ANTLR Project
All rights reserved.

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions
are met:

 1. Redistributions of source code must retain the above copyright
    notice, this list of conditions and the following disclaimer.
 2. Redistributions in binary form must reproduce the above copyright
    notice, this list of conditions and the following disclaimer in the
    documentation and/or other materials provided with the distribution.
 3. Neither the name of the copyright holder nor the names of its
    contributors may be used to endorse or promote products derived from
    this software without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE AUTHOR ``AS IS'' AND ANY EXPRESS OR
IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES
OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE DISCLAIMED.
IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR ANY DIRECT, INDIRECT,
INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT
NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE,
DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY
THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT
(INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF
THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.

---------------------------------------------------------
~~~
