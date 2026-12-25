# Innana

[![Build](https://github.com/Wortex17/innana.net/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/Wortex17/innana.net/actions/workflows/ci.yml)
[![Coverage](https://img.shields.io/badge/dynamic/json?url=https%3A%2F%2Fwortex17.github.io%2Finnana.net%2FSummary.json&query=%24.summary.linecoverage&suffix=%25&label=coverage&color=blue)](https://wortex17.github.io/innana.net/)
[![Latest release](https://img.shields.io/github/v/release/Wortex17/innana.net)](https://github.com/Wortex17/innana.net/releases/latest)
[![NuGet](https://img.shields.io/nuget/v/Infrablack.Innana.Core)](https://www.nuget.org/packages/Infrablack.Innana.Core)
[![License](https://img.shields.io/github/license/Wortex17/innana.net)](https://github.com/Wortex17/innana.net/blob/main/LICENSE)

Innana is a metadata cache, store and query tool.
It builds long-lived local stores from exports, dumps and the occasional live query, so metadata can be queried and perused without burdening the hosts it comes from.
Its main use is feeding metadata augmenters, eg. of media servers like Plex and Jellyfin, or of download managers.


## Principles

* Users rarely need the most current metadata. Most of the time, a cached copy is good enough.
* Innana centralizes, accumulates, caches and queries data. Acquiring it is left to the modules.
* Innana is not a scraper. Modules respect the resources and rate limits of their providers, and would rather be slow than overwhelm them.


## Concepts

* Data comes from **Live sources** (authoritative, but every query is expensive) and **Bulk sources** (offline dumps and exports).
* Bulk sources are ingested into searchable **Bulk stores**. Newer generations are pushed onto a **BulkStoreStack**, where either the upper layer wins or reads are passed through.
* Live lookups are kept in a **LiveRecordCache** (per record, long-lived) and a **LiveQueryCache** (per query, short-lived).
* Each record held by a store is a **DataShard**. A **Composer** merges the DataShards describing the same thing into composite records, leaving the DataShards untouched.
  DataShards stay queryable on their own.
* **Modules** add providers, along with their DataShards and composites. (Multiple modules could add different DataHShards based on the same provider)


## Structure

* `Innana.Core`: core services, modules and hosting, built on [Shebrat](https://github.com/Wortex17/shebrat.net)
* `Innana.Core.Tests`: tests of the core

Planned are an Avalonia desktop GUI for Windows and Linux, and a sample module reading movies and books from CSV files.


## Building

Requires the .NET 11 SDK.

```
dotnet build Innana.slnx
dotnet test --solution Innana.slnx
```


## Status

Early. Expect things to move around.


## AI Usage

Seeing as the practical use of AI coding assistants and coding agents is explicitly asked for in the job market, I started using them more deliberately in selected projects and labeling those projects accordingly. For every project, I define up front a category for how AI is to be used in it:

- **AI-free / handcrafted**
- **Assisted**
- **Heavily assisted**
- **Agent-driven**

This project is in the **assisted** category, with code production split roughly 50/50 between human and AI coding assistants.

- **Contains AI-generated code.** AI-assisted commits are marked with bylines.
- **Reviewed by humans.** Generated code is reviewed by a human.
- **Reviewed by AI.** Handwritten code is (sometimes) reviewed by AI assistants.
- **Human-driven design.** Architecture and design are heavily human-driven, as letting coding agents decide on architecture has proven insufficient and consistently falls short of my expectations.
- **Hosted on GitHub.** Assisted and AI-generated projects are hosted on GitHub, where I have fewer qualms about them being scraped. Handcrafted projects are hosted on my other repository platforms, including Codeberg.
- **This is a hobby project.** It is not only an exercise in AI-assisted coding, so bouts of fully handcrafted commits are to be expected. The learning experience (and TBH fun) is as much a goal as the end product.


## License

MIT, see [LICENSE](LICENSE).


## Trivia

### Name

The name goes back to Inanna, the Sumerian goddess who brought the knowledge of the heavens down to human civilization.