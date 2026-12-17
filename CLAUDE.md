Set of apps that work with timetable data (lots of it, actually).

In PID the source of data is ASW XML, so we use GtfsProcessor that transforms this data from AswModel to GTFS. We also use TrainsEditor, as ASW does not contain train data. GtfsProcessor then merges them.

In ODIS the JdfToGtfsProcessor is used to transform JDF files to GTFS, again in combination with TrainsEditor.

The repository is public on GitHub (`prazska-integrovana-doprava/gtfs-tools`). See README.md for a description of every project.

## Projects

| Project | Kind | Framework |
|---|---|---|
| AswModel, AswModel.Extended | library – ASW ("PID XML") data model | .NET Framework 4.8 (old-style csproj) |
| CzpttModel | library – CZPTT train XML model | .NET Framework 4.8 (old-style csproj) |
| GtfsModel, JdfModel, CsvSerializer, CommonLibrary, GtfsLogging, ShapeManager | libraries | netstandard2.0 (SDK-style) |
| GtfsProcessor | console app – ASW XML → PID GTFS | .NET Framework 4.8 |
| StopProcessor | console app – stops export (XML/JSON) from GTFS + ASW | .NET Framework 4.8 |
| TrainsEditor | WPF app – CZPTT train editor, trains → GTFS | .NET Framework 4.8 |
| StopTimetableGen | WinForms app – stop timetables to Excel (uses ZJR_*.xlsm templates) | .NET Framework 4.8 |
| JdfToGtfsProcessor | console app – JDF → GTFS (ODIS, POVED) | net8.0 |
| JdfToGtfsConfigEditor | WPF app – config editor for JdfToGtfsProcessor | net8.0-windows |

## Build

Most projects are old-style .NET Framework csproj files (with `packages.config`), so `dotnet build` on the solution does not work. Use MSBuild from Visual Studio 2022:

```
"C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe" GTFS.sln -restore -p:Configuration=Debug -v:minimal
```

The old-style projects output to the shared `bin\Debug` folder in the repository root, the SDK-style ones to their own `<Project>\bin\Debug\<framework>`. A single project can be built the same way by passing its csproj instead of `GTFS.sln`. The SDK-style projects (netstandard2.0, net8.0) can also be built with `dotnet build <project>.csproj`.

## Verification

There are no unit tests on purpose: the real data (tens of thousands of trips) contain far more combinations than hand-written tests could cover. Changes are verified by regression comparison instead:

1. Run the processor (before the change) on a fixed input data set and keep its output as the reference.
2. Run the changed processor on the same input.
3. Compare the outputs (GTFS .txt files, logs) – everything must be identical except what the change is meant to alter, and those differences should be checked to be the intended ones.

When making a change, state which output files and columns are expected to differ, so the comparison can be checked against it. The input data live on internal network shares, so this is usually run by the user; without the data, a successful build is the only check available.

## Running

- `GtfsProcessor.exe <data_folder> <config_file>` – the config file path and all paths inside it are relative to the data folder (see `GtfsProcessor/Configuration.cs`).
- `JdfToGtfsProcessor` reads `appsettings.json`; variants for individual regions are `appsettings.json.ODIS` and `appsettings.json.POVED`.
- `inputy/` contains local input data (stop names, train XMLs, networks for shapes, fares).

## Conventions

- Comments, log messages and console output are written in Czech; keep that when editing code. Domain identifiers often use Czech terms too (e.g. `Spoj` = trip, `Obeh` = vehicle block/run, `Zastavka` = stop, `Linka` = route).
- Commit messages are in English and start with the project name, e.g. `GtfsProcessor: ...`, `TrainsEditor: ...`.

## Do not commit

The `.bat` scripts and `ASWXMLExportGTFS.txt` in the repository root are local production export scripts. They contain internal server paths and FTP credentials, so they must never be committed or copied into tracked files. The same applies to `inputy/` and the `ZJR_*.xlsm` / `*.xlsx` templates unless explicitly requested.
