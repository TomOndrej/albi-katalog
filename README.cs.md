# Katalog knížek pro Albi tužku

[English](README.md) | **Čeština**

Strojově čitelný seznam zvukových souborů (`.bnl`) ke knížkám pro Albi tužku, sestavený z veřejných stránek Albi. Pro každý web je samostatný katalog.

> Neoficiální projekt, nemá nic společného se společností Albi. Repozitář obsahuje jen údaje a odkazy. Soubory `.bnl` i obrázky zůstávají na serverech Albi.

## Katalogy

| Katalog | Web | Edice | URL |
|---|---|---|---|
| `cz` | [kouzelnecteni.cz](https://www.kouzelnecteni.cz) | Kouzelné čtení (česky) a Tolki | `https://raw.githubusercontent.com/TomOndrej/albi-katalog/main/catalogs/cz.json` |
| `pl` | [czytajzalbikiem.pl](https://www.czytajzalbikiem.pl) | Czytaj z Albikiem (polsky) | `https://raw.githubusercontent.com/TomOndrej/albi-katalog/main/catalogs/pl.json` |
| `eu` | [albi.eu](https://www.albi.eu) | Tolki (anglicky, mezinárodní) | `https://raw.githubusercontent.com/TomOndrej/albi-katalog/main/catalogs/eu.json` |

`catalog.json` v kořeni repozitáře je zastaralý a už se neaktualizuje. Místo něj použijte `catalogs/cz.json`.

Slovenský web [kuzelnecitanie.sk](https://www.kuzelnecitanie.sk) zahrnutý není: jeho `robots.txt` stránky s knížkami robotům zakazuje.

## Použití

Formát popisuje [`catalog.schema.json`](catalog.schema.json). U každé knížky je:
- název a číslo,
- odkaz na stránku a obrázky,
- seznam souborů s velikostí a třemi kontrolními součty:
  - `sha256`: celý soubor. Slouží ke kontrole po stažení nebo nahrání do tužky.
  - `prefixSha256`: prvních 64 KiB. Spolu s velikostí slouží k rychlému rozpoznání souboru, který už v tužce je, i pod jiným jménem (přečíst 64 KiB z tužky trvá asi 13 ms na soubor).
  - `headSha256`: první 1 MiB. Starší alternativa k `prefixSha256`.

Stejný soubor může patřit k více knížkám (např. rozšíření „Na farmě“). Poznáte ho podle stejného `sha256`.

## Jak se katalog obnovuje

Každý katalog má vlastní GitHub Action ([`catalog-cz.yml`](.github/workflows/catalog-cz.yml), [`catalog-pl.yml`](.github/workflows/catalog-pl.yml), [`catalog-eu.yml`](.github/workflows/catalog-eu.yml)). Sdílejí [`_update-catalog.yml`](.github/workflows/_update-catalog.yml) a běží denně, každá v jiný čas:
- Načte `sitemap.xml` a stáhne jen stránky, které se podle `lastmod` změnily. V neděli projde všechny stránky.
- U všech souborů ověří velikost (HEAD). Kontrolní součty počítá jen u nových souborů nebo u souborů se změněnou velikostí: stáhne je proudově a nikam je neukládá. Server neposílá ETag a jeho `Last-Modified` neodpovídá změně souboru, proto se změna pozná jen podle velikosti.
- Každý úspěšný běh zapíše nové `checkedAt`. `generatedAt` se mění jen při změně obsahu, takže běh beze změn commitne jen nové `checkedAt`.
- Má pojistky: když knížek ubude o víc než 20 % nebo se nepodaří načíst stránky, katalog se nepřepíše a běh selže.

## Lokální spuštění

```
dotnet run -c Release --project src/AlbiKatalog.Scraper -- --site <cz|pl|eu> --out catalogs/<site>.json [--full] [--local-cache <složka s .bnl>]
```

`--site` je výchozí `cz`. Běh selže, pokud stávající katalog v `--out` pochází z jiného webu.

S `--local-cache` se součty počítají z již stažených souborů, pokud sedí velikost. Bez .NET 11 SDK lze přeložit pro .NET 10: nastavte proměnnou prostředí `ALBI_TFM=net10.0`.

## Licence

[MIT](LICENSE)
