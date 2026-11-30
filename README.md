# Daymark Wallpaper

Daymark is a small Windows app that turns the current date into a minimalist
calendar wallpaper. It sets the wallpaper, then exits. It is free of runtime
network access and does not run in the background.

The calendar shows all twelve months without month-name labels, with correctly
aligned weekdays and leap days. Past days are filled, today is highlighted, and
future days are outlined. The date card's accent border fills as the year
progresses. Daily background and accent colors avoid green hues.

## Get the app

Download `Daymark-wallpaper-win-x64.zip` from the repository's
[Releases](https://github.com/kulkarnip150/Daymark-wallpaper/releases) page and
extract it somewhere permanent, such as
`%LOCALAPPDATA%\Programs\Daymark-wallpaper`. The ZIP contains the app and the
optional refresh-task script.

The published app includes its .NET runtime and Windows graphics components, so
you do not need to install .NET to use it.

## Set your wallpaper

Double-click `Daymark-wallpaper.exe` to create and set today's wallpaper. The app
runs silently and exits when finished.

Optional commands from PowerShell in the folder containing the app:

```powershell
# Re-create and apply today's wallpaper.
.\Daymark-wallpaper.exe --regenerate

# Preview today's wallpaper without changing the desktop.
.\Daymark-wallpaper.exe --preview

# Preview a specific date or year without changing the desktop.
.\Daymark-wallpaper.exe --preview --date 2028-02-29
.\Daymark-wallpaper.exe --preview --year 2028
```

Previews open in your default PNG image viewer.

`--date` uses `yyyy-MM-dd`; `--year` accepts years 1–9999. You can also use
`--date` or `--year` without `--preview` to render an image without applying it.
The app does not change your computer's date.

## Refresh automatically

By default, Daymark updates the wallpaper whenever you run it. To refresh at
local midnight and after signing in or waking Windows, keep
`Install-RefreshTask.ps1` beside the app and run it from PowerShell as the
Windows user whose wallpaper should change. Open PowerShell in the folder
containing the app and script:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ".\Install-RefreshTask.ps1"
```

Run the app once afterward to set the initial wallpaper. Windows Task Scheduler
then starts the app when needed; the app exits after each refresh. No Daymark
process or service stays running. The task runs only in your interactive user
session, does not wake the computer, and uses the current date after missed runs.

If the app is in another folder, pass its full path:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ".\Install-RefreshTask.ps1" `
  -ExecutablePath "$env:LOCALAPPDATA\Programs\Daymark-wallpaper\Daymark-wallpaper.exe"
```

To stop automatic refresh, run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ".\Install-RefreshTask.ps1" -Remove
```

The execution-policy option applies to that command only. Task Scheduler
registration may be restricted on managed computers; follow your organization's
policy.

## Display and files

Daymark is designed for the primary display, with 16:9 or 16:10 proportions, up
to 4K. It sets Windows wallpaper positioning to **Fit** so the image keeps its
proportions. This changes the current user's wallpaper positioning preference;
other aspect ratios may show unused bands.

The current wallpaper, preview, cache metadata, and diagnostic log are stored in:

```text
%LOCALAPPDATA%\Daymark-wallpaper\
```

The app keeps one current wallpaper rather than an archive of daily images. It
reuses a valid same-day image and replaces it when the date or display size
changes.

## Troubleshooting

- **The wallpaper did not change:** run the app again and check
  `%LOCALAPPDATA%\Daymark-wallpaper\app.log`. If that log is unavailable, also
  check `%TEMP%\Daymark-wallpaper\app.log`.
- **Automatic refresh did not run:** open Task Scheduler and check the
  `Daymark-wallpaper-<your Windows SID>` task and its last run result. A computer
  that was off or signed out cannot update the desktop until it is available;
  sign-in triggers another refresh.
- **A preview did not change the desktop:** that is expected. `--preview`,
  `--date`, and `--year` render previews without applying a wallpaper.
- **Wallpaper changes are blocked:** your organization or another Windows
  policy may prevent wallpaper changes. Daymark does not bypass those policies.

## Build and test

For development, install the .NET 10 SDK. From the repository root, build and run
the test suite with:

```powershell
dotnet build .\Daymark-wallpaper\Daymark-wallpaper.csproj -c Release
dotnet test .\Daymark-wallpaper.Tests\Daymark-wallpaper.Tests.csproj
```

To publish a self-contained Windows x64 app:

```powershell
dotnet publish .\Daymark-wallpaper\Daymark-wallpaper.csproj `
  -c Release -r win-x64 --self-contained true
```

## Publish a release

Releases are created only when you start the **Windows build** workflow:

1. Open the repository's **Actions** tab and select **Windows build**.
2. Select **Run workflow**. Optionally enter a release tag such as `v1.2.0`;
   if left empty, the tag is `vYYYY.MM.DD.RUN` (UTC date and run number).
3. The workflow runs the tests, publishes the Windows app, checks the refresh
   task, and then creates a GitHub Release with `Daymark-wallpaper-win-x64.zip`.

If any step fails, no release is created. A tag that already exists is rejected
before the build starts. The same files are also kept as a run artifact for 14
days.
