# K-Optimize 1.3.0

A free, open-source Windows x64 utility for measuring background resource use, reducing optional sign-in activity and trying reversible desktop and power settings. Built with C# and WPF. No installer, external runtime, service, account or permanent monitor is required.

**Start with a scan and a dry run.** K-Optimize makes no FPS promises. It never force-closes processes, adjusts game priorities, clears standby memory, disables security tools or installs drivers.

## Start here

[**Download the Windows x64 portable ZIP**](https://github.com/jradaic-commits/K-Optimize/releases/download/v1.3.0/K-Optimize-1.3.0-win-x64.zip) · [Release notes and checksums](https://github.com/jradaic-commits/K-Optimize/releases/tag/v1.3.0)

This is an unsigned build for testing. The source archives require a build. In PowerShell, compare the result of `Get-FileHash .\K-Optimize-1.3.0-win-x64.zip -Algorithm SHA256` with the matching line in **SHA256SUMS.txt**. The ZIP also includes a separate hash for the EXE. A checksum checks the download against the published file. This release has no publisher signature.

1. On x64 Windows 10 build 19041 or newer or Windows 11, extract the portable ZIP and open **K-Optimize.exe**. If building from source, open **Release/K-Optimize/1.3.0/K-Optimize.exe**. Close other instances first. Releases share one user profile and backup folder. Restore active sessions before switching to an older release. Keep the executable on a trusted local disk. The executable is unsigned. Verify its SHA-256 against the release checksum and follow your Windows security policy. Do not disable security controls to run it.
2. Select **Scan system**. The first page of results lists processes by measured CPU. Choose a row to inspect the path and signature or protect it. The Device and Windows tabs show hardware, power and settings information.
3. In **Startup Manager**, approve individual eligible rows. **Safe optimize** acts only on these approvals. A machine with no eligible entries has nothing to change under Safe.
4. Choose **Optimize → Profiles → Custom** to select any of eight desktop effects and optionally include approved startup changes. Use **Dry run** to review eligibility. Check the confirmation before applying. Leave the workload stable while the before and after samples run.
5. Under **Gaming Mode**, select temporary options, then enable or preview. Gaming and Gaming + Streaming save separate selections. You can pause live dashboard queries without stopping game detection. For automatic switching, add actual game executables and explicitly enable detection. Keep K-Optimize open. Selecting a launcher instead of the game can keep the session active until the launcher exits.
6. **Cleanup** is separate and permanent. Review each file, use Ctrl or Shift to select, then review and confirm deletion. Windows Storage opens the OS page for other categories.
7. Use **Restore** to undo a single item, the latest pending optimization, the latest outstanding gaming session or all changes. Use **Logs** to see skipped work and errors.

Changes to Windows Settings made manually outside this app are outside its backup history. If a game does not expose a path, exit detection cannot be guaranteed. Use End and restore before closing. A crash or forced shutdown can leave a power plan active. On the next launch, review Restore before starting a new session.

## Find an application across processes

After scanning, **Optimize → Apps** groups processes by their full local executable path. Sort by CPU, private working set or read/write rate. A dash means some or all measurements are unavailable. Processes without a usable local path remain in **Processes**. Different executables from the same product appear separately. **Review startup** opens Startup Manager with a path search. Search also matches application names, sources and publishers. **Eligible only** narrows the view to individually reviewable entries. Filtering never grants or revokes approval. Review the full approval list before applying.

Adding a game or protecting an app revokes any matching startup approval. Removing protection later requires fresh approval. Existing backups stay available through Restore.

## Assign automatic gaming profiles

Configure both checklists under **Gaming Mode**. Under **Game detection**, use the profile button next to a game to cycle through **Default**, **Gaming** and **Streaming**. Default follows the active checklist. Streaming uses **Gaming + Streaming**. If several games are already running, the first matching entry in list order determines the automatic profile. The profile stays in effect until all detected games exit or you restore manually. The manual Enable and Dry run buttons use the visible checklist. Automatic detection is optional and disabled by default.

## Compare without changing Windows

Select **Compare** on the dashboard or **Optimize → Compare**. Choose **Measure baseline**, wait for the ten samples, and repeat with **Measure again**. Keep the same workload and foreground application during both samples. A positive change means the second reading was higher. CPU and disk differences use percentage points. An increase or decrease alone does not establish cause. Replacing the baseline drops the previous comparison. The readouts and process lists stay in memory until exit.

Changes use unrounded readings before formatting, so a displayed difference can vary slightly from subtracting the rounded numbers. The three largest contributors are ranked by their measured share of CPU time over usable intervals. An interval needs the same foreground process at both endpoints. A process needs matching creation times and process IDs for an interval to contribute. Work from inaccessible or short-lived processes may be missing. Only positive contributions are listed. No application is closed.

## Data and measurement

- Preferences and timestamped journals live in `%LOCALAPPDATA%\K-Optimize` and use CurrentUser DPAPI. Keep that folder and your Windows profile until all changes are restored. To remove the app, restore pending changes, close it and delete the portable files. Retain the data directory if you need history.
- Logs are local plain text. The runtime can extract bundled native libraries to the Windows temporary directory. The regular executable ignores unsupported arguments. The diagnostic switch `--verify` loads WPF and lays out all pages offscreen without loading saved settings or executing optimizations, returning exit code 0 on success.
- Dashboard CPU uses system times. RAM is physical memory minus available memory. Cache and standby counters can overlap. Pressure uses the Windows low-memory notification. GPU indicates the busiest measured engine. Disk estimates active time from the total physical-disk idle counter. Missing values appear as a dash.
- Each process scan sample spans roughly three seconds. Working set includes shared pages. Private working set uses per-process Windows memory statistics with a performance-counter fallback. Process read/write throughput can include network and other device I/O. CPU is normalized across logical processors. Identity and busy status are descriptive, never permission to close a process.
- Manual optimizations take ten samples about one second apart on each side. Background CPU estimates accessible processes outside the stable foreground process and K-Optimize. Process count is the final snapshot. Startup counts are estimates of enabled or registered Run, folder and packaged entries, excluding one-time launches and tasks. A sign-in trace is needed for startup cost. Automatic sessions skip paired sampling. Cleanup reports verified logical file sizes and volume free space, which can also change for unrelated reasons.
- **Gaming Mode → Compare CSVs** reads local [PresentMon console captures](https://github.com/GameTechDev/PresentMon/blob/main/README-ConsoleApplication.md). Supply one application, process and swap chain per CSV with Application and MsBetweenPresents or FrameTime in milliseconds. Use at least 300 frames and 10 seconds, with durations within 5%. Keep the build, hardware, driver, scene, resolution, settings, overlays and frame cap constant. The tool can only check the recorded identifiers, metric and duration. Mean FPS is 1000 divided by mean frame interval. The 1% low uses the mean of the slowest 1% of intervals, rounded up to whole frames. Consistency uses population standard deviation. Spikes are intervals over 50 ms per minute. Presentation cadence can differ from displayed frames. No capture is started and no FPS gain is inferred.

## Build and test

Use the .NET 10 SDK for Windows x64. From the source root in PowerShell, run `.\Build.ps1`. The script builds and executes the isolated test runner and publishes a self-contained win-x64 executable. Add `-ReadOnlyChecks` to include native inventory, counters, ten-second sampling and offscreen WPF checks. These require a normal Windows user profile. The script supports `-Sdk <path-to-dotnet.exe>` and `-OfflineFeed <NuGet-directory>`.

Source is in **App** and **Tests**. Run `.\Package.ps1` after a successful build to generate the source and portable ZIP files and verify the archived executable against its SHA-256 checksum. See [SAFETY.md](SAFETY.md), [OPTIMIZATIONS.md](OPTIMIZATIONS.md), [TEST_REPORT.md](TEST_REPORT.md) and [CHANGELOG.md](CHANGELOG.md).

## License and contributions

K-Optimize is distributed under the [MIT license](LICENSE). The portable distribution includes the [.NET runtime license](DOTNET-LICENSE.txt) and [third-party notices](THIRD-PARTY-NOTICES.txt). Review [CONTRIBUTING.md](CONTRIBUTING.md) and [SECURITY.md](SECURITY.md) before submitting code or reporting issues. Never publish your local logs, backup records, process lists or configuration files.
