# SpaceSaver for Windows

**Reclaim disk space on your Windows PC — free, open-source, no BS.**

A Windows port of the macOS [SpaceSaver](https://github.com/chairpants/SpaceSaver) disk-cleanup
utility, rebuilt as a native **WPF (.NET 9)** app using the same MVVM architecture. All the
original features are reimplemented against Windows equivalents (Recycle Bin, the uninstall
registry, Startup entries, drive letters, and Windows cache locations).

> ⚠️ Deletions are sent to the **Recycle Bin**, not permanently removed, so you can undo them.

## ✨ Features

| Feature | What it does |
|---|---|
| 📊 **Dashboard** | Disk-usage gauge, storage breakdown by category, and a list of every drive. Includes a **drive selector**. |
| 📁 **Large Files** | Find the biggest files in any **location or drive** (browse to a folder too). Sort, select, recycle. |
| 📋 **Duplicate Finder** | Content-based duplicate detection (SHA-256). Pick a folder/drive, keep one copy per group, recycle the rest. |
| 🧹 **Cache Cleaner** | One-click cleaning of Windows caches — Temp, Windows Update, thumbnails, browser caches (Edge/Chrome/Firefox), **DirectX shader cache, Microsoft Store cache, Xbox app cache, Teams cache, Delivery Optimization, Prefetch**, crash dumps, and dev caches. "More Info" drill-down shows what's inside. |
| 📥 **Downloads** | Filter the Downloads folder by age (30/60/90/180/365 days) or size, then clean. |
| 🗑️ **Recycle Bin** | Visual gauge of Recycle Bin size with one-click empty. |
| 📦 **Uninstall Apps** | Lists **desktop programs** (uninstall registry) **and Microsoft Store / Xbox apps** (Appx). Store/Xbox apps remove instantly; desktop apps open their own uninstaller. Optional leftover-file cleanup. |
| 🔐 **Startup Items** | View and toggle programs that run at login (registry `Run` keys + Startup folders). |

## 🛠️ Requirements

- **Windows 10/11**
- **.NET 9 SDK** (to build) — the app targets `net9.0-windows`

## ▶️ Build & Run

```powershell
# From the repository root
dotnet build
dotnet run --project SpaceSaver
```

Or open `SpaceSaver.sln` in Visual Studio 2022+ and press **F5**.

To produce a **self-contained, single-file** executable (one `SpaceSaver.exe`, no .NET install
needed to run it):

```powershell
./publish.ps1
# → publish\win-x64\SpaceSaver.exe
```

`publish.ps1` uses the `win-x64` publish profile (`SpaceSaver/Properties/PublishProfiles/win-x64.pubxml`).
Equivalent one-liner:

```powershell
dotnet publish SpaceSaver/SpaceSaver.csproj -p:PublishProfile=win-x64
```

## 🔒 Permissions & notes

- Runs as the current user (`asInvoker`). Most cleanup targets are per-user.
- A few locations need **administrator rights** (Windows Update cache, Delivery Optimization,
  Prefetch, all-users Startup entries). Without elevation those are simply skipped or reported,
  never forced.
- Files removed by SpaceSaver go to the **Recycle Bin** via the Windows shell, so they can be restored.

## 🧱 Architecture

Mirrors the original MVVM layout:

```
SpaceSaver/
  Models/        DiskInfo, ScanResult, DuplicateGroup, CacheCategory, AppInfo, LoginItem
  Utilities/     DiskUsage, FileScanner, CacheLocator, ScanCache, Shell (Recycle Bin interop),
                 AppRegistry, AppxPackages, StartupItems, KnownFolders, SafeIO, MVVM base classes
  ViewModels/    One per feature + MainViewModel (navigation shell)
  Views/         One WPF UserControl per feature
  Controls/      ProgressRing (custom circular gauge)
  Converters/    Value converters for bindings
  Theme.xaml     Dark theme + control styles
```

## 📄 License

MIT — same as the upstream project.
