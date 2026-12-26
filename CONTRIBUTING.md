# Contributing to My Garden Planner

Home growers, pomologists, photographers and developers are welcome. A well-sourced correction to a regional name can make it possible for another grower to identify a tree.

## Start with a small, verifiable change

Check existing issues and the [roadmap](ROADMAP.md). Use the bug form for incorrect behavior or catalog errors, and the feature form for proposals. Discuss large imports and changes to storage or backup formats before investing time in implementation. Follow [SECURITY.md](SECURITY.md) for private reports.

### Cultivars and rootstocks

1. Give the fruit species, exact spelling, region, and the record you propose to change. Check [existing entries](Catalog/entries.tsv) and [selection records](Catalog/selection.tsv) first.
2. Provide the publication, edition, printed page and PDF page where available, or a stable accession URL. Link the relevant [source ID](Catalog/sources.tsv).
3. Cite explicit evidence for synonyms. Keep sports, homonyms and uncertain matches separate. Preserve conflicting edition-specific observations.
4. Summarize documented traits in your own words. Keep historical observations distinct from modern recommendations. Do not infer rootstock compatibility from a suggestion.
5. Preserve UTF-8 TSV headers, delimiters and foreign keys. Check the resulting suggestion under the correct species, by alias and without diacritics.

### Photographs and reference material

Start with a source link. Include a confirmed cultivar identification, creator, stable source, license and version, evidence of reuse rights, and details of changes. Follow the [photo register](Catalog/variety-photos.tsv) and [third-party notices](THIRD_PARTY_NOTICES.md). Remove private location metadata before submission while preserving required credits. Avoid uploading entire books, private orchards, or unverified downloads.

## Code and documentation

1. Create a topic branch from `main`. Follow the [build instructions](README.md#installation) in a writable, isolated checkout. PDFs are optional.
2. Keep the desktop application usable offline. Follow existing C# and WPF conventions and the compiler used by [build.ps1](src/build.ps1). Avoid unrelated generated files.
3. For code or data changes run the following from the project root.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\src\build.ps1 -Test
git diff --check
git status --short --untracked-files=all
```

The test harness uses temporary records and can generate a synthetic map. For changes to persistence, verify save, restart and backup recovery with fictional data. For documentation changes, check links and examples. State what you tested and any checks you could not run.

4. Review the [path allow-list](.gitignore). Add only the paths needed for your change. Check the staged diff and commit email for sensitive information before sharing.
5. Open a focused pull request describing the problem, solution, evidence, testing and any rights implications. Use synthetic examples in screenshots.

By contributing original code you agree to offer it under the [project MIT license](LICENSE). Only submit work you have the right to share. Identify separate terms for data, imagery, text and dependencies. Keep secrets, location files, personal records, ZIPs, PDFs and executables out of contributions.
