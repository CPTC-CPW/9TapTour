# 9-Tap Tour
This app is the 9-Tap Tour Replacement Application, that keeps track of 
the 9 Tap Tour. This information includes member data, tournament 
information, games, monies earned, player stats, etc. The app will 
replace the current program being used by the client to run future 9-Tap 
tournaments.

## Getting Started With 9TapTour Step-By-Step Instructions

### Prerequisites
The current build is being built on Windows machines through Visual Studio 2026 and .NET 11.

* [Download Visual Studio 2026](https://visualstudio.microsoft.com/downloads/)
* [.NET 11 SDK](https://dotnet.microsoft.com/download/visual-studio-sdks) - Comes with VS2026
* SQL Server Express LocalDB (the `MSSQLLocalDB` instance) - the **SQL Server Express LocalDB** component in the
  Visual Studio Installer. If it's missing, the apps offer to install it when they open.

Excel files are read and written with ClosedXML, so Microsoft Office isn't needed to build or run either app. The
only exception is the member import app's one-time **Convert .xls to .xlsx** button, which uses Excel on the PC it
runs on.

### Steps

1. Clone the project, open `NineTapTour/NineTapTour.sln` in Visual Studio and build it

2. Run `Update-Database` in the Package Manager Console

3. Run the member import program to import data (must have sample files from client)

### Running Tests

```bash
dotnet test NineTapTour/NineTapTour.sln
```

`NineTapTourTests` has the unit tests. `NineTapTour.IntegrationTests` needs LocalDB running
(`sqllocaldb start MSSQLLocalDB`): each run creates its own uniquely named database, migrates and seeds it, and drops
it at the end, so it never touches your development data. CI runs both on every push and pull request to `main`.

## Architecture

The solution is split so that all business logic is headless and reusable (for example by a future website):

| Project | Role |
| --- | --- |
| `NineTapTour.Core` (`net11.0`) | Everything headless: EF Core entities + `NineTapDb` + migrations (`Data/`), repositories (`Repositories/`), business services (`Services/` — finalize math, winners/payouts, score entry, doubles pairing, stats, session state, DB maintenance), Excel import (`Import/`) and export (`Export/`), print content (`Printing/`), pure calculations (`Calculations/`), and the `IMessageService`/`IFileDialogService` UI abstractions (`Abstractions/`). Core never references WinForms — a unit test enforces this. |
| `NineTapTour` (WinExe) | The WinForms shell. `Program.cs` is the DI composition root (configuration from `appsettings.json`, `ServiceCollection`, migrations run at startup). Forms are resolved from the container (`IFormNavigator` for MDI singletons, `IFormFactory` for dialogs) and receive repositories/services via constructor injection. Code-behind keeps only control wiring, grid read/write, dialogs, and GDI+ drawing. |
| `MemberImportTest` (WinExe) | Thin shell over the shared Core import services. |
| `NineTapTourTests` | Unit tests (MSTest): Core services, calculations, characterization golden masters. |
| `NineTapTour.IntegrationTests` | Real LocalDB tests: a unique catalog is created, migrated, and seeded per run, then dropped. Includes golden masters for the standings SQL and a backup/restore round trip. |

Conventions:
* New business logic goes in `NineTapTour.Core` services, injected into forms via constructor parameters (registered in `CoreServiceConfiguration.AddNineTapTourCore` / `ServiceConfiguration.AddNineTapTourServices`).
* Data access goes through the repository interfaces; repositories take `IDbContextFactory<NineTapDb>` and create short-lived contexts.
* The connection string lives in `appsettings.json` (`ConnectionStrings:NineTapDb`).
* `dotnet ef` commands target `NineTapTour.Core` (a design-time factory supplies the connection string).

## Installing and Updates

The client's two apps, **9-Tap Tour** (`NineTapTour`) and **9-Tap Member Import** (`MemberImportTest`), install
with [Velopack](https://velopack.io) from this repository's [GitHub releases](https://github.com/CPTC-CPW/9TapTour/releases/latest).
Download `NineTapTour-Setup.exe` or `NineTapMemberImport-Setup.exe` once; it installs for the current Windows user
(no administrator password needed). After that, each time an app opens it downloads any newer release in the
background, and the update installs the next time it opens (9-Tap Tour also offers to restart right away from the
menu bar).

The apps need SQL Server Express LocalDB. When the connection string points at `(localdb)` and LocalDB isn't
installed, they offer to download and install SQL Server 2019 Express LocalDB from Microsoft before opening.

The deployment code is in `NineTapTour/Deployment/` and is shared by both apps.

### Releases

Run the **Release** workflow from the repository's Actions tab, on `main`. Choose whether the release has bug fixes,
new features or breaking changes, and it picks the next version from the latest release tag (tags are bare versions
such as `3.2.3`), or type a version to use instead. The optional summary goes in the release title, such as
`3.3.1 - Birthdate fixes`. It builds both apps and publishes a GitHub release with their packages, which installed
copies update from.

To build the packages locally, from the repository root in Git Bash with `vpk` installed
(`dotnet tool install -g vpk --version 1.2.161`):

```bash
VERSION=3.3.0 bash packaging/package.sh
```

Setting `NINETAP_UPDATE_SOURCE` to the resulting `dist` folder makes an installed app update from it instead of
GitHub, to try out a release before publishing it.

## Coding Style Requirements
Reference the [code style requirements](CodingStyle.md) for more information.

## Authors 
Reference the list of [contributors](https://github.com/CPTC-CPW/9TapTour/graphs/contributors) who participated in this project.