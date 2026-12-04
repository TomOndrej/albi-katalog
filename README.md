# Albi Kouzelné čtení book catalog

**English** | [Čeština](README.cs.md)

A machine-readable list of the audio files (`.bnl`) for books used with the Albi talking pen ("Albi tužka"), built from the public website [kouzelnecteni.cz](https://www.kouzelnecteni.cz).

> Unofficial project, not affiliated with Albi. The repository contains only metadata and links. The `.bnl` files and images stay on Albi's servers.

## Usage

```
https://raw.githubusercontent.com/TomOndrej/albi-katalog/main/catalog.json
```

The format is described by [`catalog.schema.json`](catalog.schema.json). Each book has:
- title and number,
- link to its page and images,
- list of files with their size and three checksums:
  - `sha256`: the whole file. Use it to verify a file after downloading it or copying it to the pen.
  - `prefixSha256`: the first 64 KiB. Together with the size, use it to quickly recognize a file that is already on the pen, even under a different name (reading 64 KiB from the pen takes ~13 ms per file).
  - `headSha256`: the first 1 MiB. Older alternative to `prefixSha256`.

The same file can belong to several books (e.g. the "Na farmě" expansions). They share the same `sha256`.

## How the catalog is updated

The GitHub Action [`update-catalog.yml`](.github/workflows/update-catalog.yml) runs daily:
- It reads `sitemap.xml` and fetches only the pages whose `lastmod` has changed. On Sundays it fetches all pages.
- It checks the size of every file (HEAD). Checksums are computed only for new files or files whose size changed: they are streamed and never stored. The server sends no ETag and its `Last-Modified` does not reflect file changes, so size is the only change signal.
- Every successful run updates `checkedAt`. `generatedAt` changes only when the content changes, so a run without changes commits only the new `checkedAt`.
- It has safeguards: if the number of books drops by more than 20 % or pages fail to load, the catalog is not overwritten and the run fails.

## Running locally

```
dotnet run -c Release --project src/AlbiKatalog.Scraper -- --out catalog.json [--full] [--local-cache <folder with .bnl files>]
```

With `--local-cache`, checksums are computed from already downloaded files when their size matches. To build without the .NET 11 SDK, target .NET 10 by setting the environment variable `ALBI_TFM=net10.0`.

## License

[MIT](LICENSE)
