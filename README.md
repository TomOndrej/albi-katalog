# Albi talking pen book catalog

**English** | [Čeština](README.cs.md)

A machine-readable list of the audio files (`.bnl`) for books used with the Albi talking pen ("Albi tužka"), built from Albi's public websites. There is a separate catalog for each website.

> Unofficial project, not affiliated with Albi. The repository contains only metadata and links. The `.bnl` files and images stay on Albi's servers.

## Catalogs

| Catalog | Website | Edition | URL |
|---|---|---|---|
| `cz` | [kouzelnecteni.cz](https://www.kouzelnecteni.cz) | Kouzelné čtení (Czech) and Tolki | `https://raw.githubusercontent.com/TomOndrej/albi-katalog/main/catalogs/cz.json` |
| `pl` | [czytajzalbikiem.pl](https://www.czytajzalbikiem.pl) | Czytaj z Albikiem (Polish) | `https://raw.githubusercontent.com/TomOndrej/albi-katalog/main/catalogs/pl.json` |
| `eu` | [albi.eu](https://www.albi.eu) | Tolki (English, international) | `https://raw.githubusercontent.com/TomOndrej/albi-katalog/main/catalogs/eu.json` |

`catalog.json` in the repository root is deprecated and no longer updated. Use `catalogs/cz.json` instead.

The Slovak website [kuzelnecitanie.sk](https://www.kuzelnecitanie.sk) is not included: its `robots.txt` disallows the book pages for crawlers.

## Usage

The format is described by [`catalog.schema.json`](catalog.schema.json). Each book has:
- title and number,
- link to its page and images,
- list of files with their size and three checksums:
  - `sha256`: the whole file. Use it to verify a file after downloading it or copying it to the pen.
  - `prefixSha256`: the first 64 KiB. Together with the size, use it to quickly recognize a file that is already on the pen, even under a different name (reading 64 KiB from the pen takes ~13 ms per file).
  - `headSha256`: the first 1 MiB. Older alternative to `prefixSha256`.

The same file can belong to several books (e.g. the "Na farmě" expansions). They share the same `sha256`.

## How the catalog is updated

Each catalog has its own GitHub Action ([`catalog-cz.yml`](.github/workflows/catalog-cz.yml), [`catalog-pl.yml`](.github/workflows/catalog-pl.yml), [`catalog-eu.yml`](.github/workflows/catalog-eu.yml)). They share [`_update-catalog.yml`](.github/workflows/_update-catalog.yml) and run daily at different times:
- It reads `sitemap.xml` and fetches only the pages whose `lastmod` has changed. On Sundays it fetches all pages.
- It checks the size of every file (HEAD). Checksums are computed only for new files or files whose size changed: they are streamed and never stored. The server sends no ETag and its `Last-Modified` does not reflect file changes, so size is the only change signal.
- Every successful run updates `checkedAt`. `generatedAt` changes only when the content changes, so a run without changes commits only the new `checkedAt`.
- It has safeguards: if the number of books drops by more than 20 % or pages fail to load, the catalog is not overwritten and the run fails.

## Running locally

```
dotnet run -c Release --project src/AlbiKatalog.Scraper -- --site <cz|pl|eu> --out catalogs/<site>.json [--full] [--local-cache <folder with .bnl files>]
```

`--site` defaults to `cz`. The run fails if the existing catalog at `--out` comes from a different website.

With `--local-cache`, checksums are computed from already downloaded files when their size matches. To build without the .NET 11 SDK, target .NET 10 by setting the environment variable `ALBI_TFM=net10.0`.

## License

[MIT](LICENSE)
