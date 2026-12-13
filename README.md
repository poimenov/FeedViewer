# FeedViewer

![Screenshot of the UI](/img/screen.jpg)

## Description

FeedViewer is a lightweight RSS/Atom feed reader built using [Photino](https://www.tryphotino.io/), [Fluent UI Blazor](https://www.fluentui-blazor.net/) and [Fun.Blazor](https://slaveoftime.github.io/Fun.Blazor.Docs/). It allows you to subscribe to and read news feeds in a fast, clean, and user-friendly desktop application for Windows, macOS and Linux.

## Features
- 📡 Subscribe to RSS/Atom Feeds
- 📖 Read News Articles
- 🔄 Automatic Feed Updates
- 🔍 Search and Filter Articles
- 🌙 Dark/Light Themes
- 📑 Unread and Starred Filters
- 🗂️ Organize Feeds into Folders
- 📥📤 OPML Import/Export
- 🌐 Language Switcher (English and Russian)
- 🎨 Accent Color Customization

### Prerequisites

[.NET 10.0 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (or newer)

### Installation

Clone the repo:
```bash
git clone https://github.com/poimenov/FeedViewer.git
cd FeedViewer
```
### Building & Publishing

Use the `build.fsx` script (requires **.NET 10 SDK**) to build `Release` packages:

```bash
dotnet fsi build.fsx <project-path> [output-path] [runtime-identifiers]
```

**Arguments:**
* `<project-path>` — Path to `.fsproj` (required).
* `[output-path]` — Output directory (default: `./artifacts`).
* `[runtime-identifiers]` — Comma-separated target RIDs (default: `win-x64,linux-x64`).

**Examples:**
```bash
# Default build (win-x64, linux-x64 -> ./artifacts)
dotnet fsi build.fsx ./src/FeedViewer/FeedViewer.fsproj

# Custom output and platforms
dotnet fsi build.fsx ./src/FeedViewer/FeedViewer.fsproj ./dist "linux-x64,osx-x64"
```

Generates both **framework-dependent** and **self-contained** archives (`.zip` / `.tar.gz`) for each specified platform.
