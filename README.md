![K-Optimize for Windows x64, open test build](docs/banner.svg)

<p align="center">
  <strong><a href="https://github.com/Kalketa/K-Optimize/releases/download/v1.6.0/K-Optimize-1.6.0-win-x64.zip">Download 1.6.0 for Windows x64</a></strong>
  &nbsp; · &nbsp; <a href="https://github.com/Kalketa/K-Optimize/releases/tag/v1.6.0">Checksums &amp; release notes</a>
  &nbsp; · &nbsp; <strong><a href="https://github.com/Kalketa/K-Optimize/issues/new?template=test-report.yml">Send test feedback</a></strong>
</p>

**A free, open-source optimizer for your Windows PC.** Find what slows down everyday work, sign-in, gaming or streaming. See what each change affects, compare real measurements and restore supported settings.

Portable · MIT license · No paid features, ads, account, telemetry or background service

[Project vision and roadmap](ROADMAP.md) · [Available optimizations](OPTIMIZATIONS.md) · [Safety and recovery](SAFETY.md)

## Testers wanted

Can you spare a few minutes on a Windows 10 or 11 PC? We especially want reports from laptops, Intel and AMD systems, integrated graphics, multiple GPUs and high-DPI displays. **A successful scan is useful feedback too.** This is an unsigned test build. Keep your Windows protections enabled.

1. Extract the [portable ZIP](https://github.com/Kalketa/K-Optimize/releases/download/v1.6.0/K-Optimize-1.6.0-win-x64.zip), verify its checksum and open **K-Optimize.exe**.
2. Press **Dry run** on the first screen. No scan or Startup approval is needed. Open **Details** to review effects and a three-second sample of background activity. You can finish the test without applying changes or deleting files.
3. In **Settings**, review **Compatibility report**. Copy it if you want to share it, then [tell us what worked or broke](https://github.com/Kalketa/K-Optimize/issues/new?template=test-report.yml). Issues are public. Keep personal details, file paths, raw logs and process lists private.

**Hrvatski** · Klikni **Dry run** na početnom ekranu. Startup je opcionalan. Ako su efekti već ugašeni, u **Details** možeš pregledati potrošnju u pozadini. [Javi kako je prošlo](https://github.com/Kalketa/K-Optimize/issues/new?template=test-report.yml) na hrvatskom ili engleskom. Ne moraš primijeniti nijednu promjenu.

<p align="center"><img src="docs/profiles.png" width="794" alt="K-Optimize home with Dry run, Optimize and five expandable categories"></p>

| Monitor CPU, memory, GPU and disk | Choose a profile for each game |
|:---:|:---:|
| [![Dashboard](docs/dashboard.png)](docs/dashboard.png) | [![Gaming and streaming settings](docs/gaming.png)](docs/gaming.png) |

*WPF views from 1.6.0. Graphs show 32 live samples from one test session. Hardware and power plan labels are generalized for privacy. These readings do not establish a performance gain.*

## Gaming controls

**Gaming → All overlays** puts ten checks in one place. Start with recording, replay buffers and filters you actually use. The checklist explains what each option does and which features you may lose. **Reviewed** tracks your progress only. A verified client process cannot prove an overlay is active. Windows and each vendor control their own switches.

**Windows** opens relevant settings pages. **Quick actions** offers three temporary presets you can preview and start separately. These actions stay out of automatic profiles. Use **End and restore** or **Restore** to undo a session. External changes must be reversed in the original app.

Each item has its own before and after results. Measure one change at a time, keeping workload and foreground application consistent. Use two comparable PresentMon CSVs for FPS, 1% lows, frame-time variation and spikes. The percentage is the observed difference between runs. Repeat to check ordinary variability. Scanning alone gives no FPS estimate.

![Manual quick actions in K-Optimize 1.6.0](docs/quick-actions.png)

## Compatibility

| Environment | What to expect |
|---|---|
| Windows 11 x64 | Built and checked on one Windows 11 machine. [See the validation report](TEST_REPORT.md). |
| Windows 10 x64, build 19041 or newer | Targeted. More physical test systems are needed. |
| AMD, Intel, NVIDIA or multiple adapters | Detection uses Windows providers. The fallback queries active adapters through [EnumDisplayDevicesW](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-enumdisplaydevicesw). Missing readings show a dash. |
| Battery power or missing High performance scheme | Unsupported power changes are skipped. The app never creates a plan. |
| Windows on ARM, 32-bit Windows, macOS or Linux | No native build is provided. |

K-Optimize never force-closes processes, adjusts game priorities, clears standby memory, disables security tools or installs drivers. No FPS improvement is promised. Review [Safety and recovery](SAFETY.md) before applying changes.

## Start here

The source archives require a build. In PowerShell, compare the result of `Get-FileHash .\K-Optimize-1.6.0-win-x64.zip -Algorithm SHA256` with the matching line in **SHA256SUMS.txt** on the release page. The ZIP also includes a separate hash for the EXE. A checksum checks the download against the published file. This release has no publisher signature.


1. On x64 Windows 10 build 19041 or newer or Windows 11, extract the portable ZIP and open **K-Optimize.exe**. If building from source, open **Release/K-Optimize/1.6.0/K-Optimize.exe**. Close other instances first. Releases share one user profile and backup folder. Restore active sessions before switching to an older release. Keep the executable on a trusted local disk. The executable is unsigned. Verify its SHA-256 against the release checksum and follow your Windows security policy. Do not disable security controls to run it.
2. Press **Dry run**. It checks four desktop animation flags and measures background activity. **Details** explains skipped settings and shows up to three measurable CPU contributors. A short sample can catch a spike. These readings never authorize changing an app.
3. **Optimize** asks for confirmation before reducing eligible animations. It leaves startup, games and power plans alone. If all four are already off, no settings change. Try **Desktop → Preview light** for window dragging, list scrolling and classic drop shadows. **Custom effects** offers all nine individually.
4. Open one category at a time. **Scan system** opens process details. **System insights** includes Apps, Device and Compare. **Startup → Manage startup** is optional. Only approve entries you understand. **Disable approved** applies that list separately.
5. Under **Gaming**, preview **Quiet utility** or open **My session** for your own Gaming and Gaming + Streaming preferences. To use game detection, add game executables and explicitly enable monitoring. Keep K-Optimize open. Selecting a launcher can keep the session active until the launcher exits.
6. **Cleanup → Review storage → Scan files** is separate. Deleting selected files is permanent. Review each file, use Ctrl or Shift to select, then review and confirm deletion.
7. Use **Restore** to undo a single item, the latest pending optimization, the latest outstanding gaming session or all supported changes. **Settings → Logs** shows skipped work and errors.

Changes to Windows Settings made manually outside this app are outside its backup history. If a game does not expose a path, exit detection cannot be guaranteed. Use End and restore before closing. A crash or forced shutdown can leave a power plan active. On the next launch, review Restore before starting a new session.

## Check RAM before changing anything

1. Open **Cleanup → RAM check** and take a ten-second baseline. Look for actual low-memory signals, minimum available RAM and the largest private working sets.
2. Select an app and choose **Review startup** to look for matching registrations. This runs an inventory if needed. Only approved eligible sign-in changes can be applied. Existing processes stay open.
3. Save your work and close unused tabs or apps yourself. Use **Measure again** to compare mean available memory and per-executable private memory. A missing measurement or a path absent from the baseline has no delta. Process counts and workloads can change between runs.
4. If browser tabs dominate, consider [Chrome Memory Saver](https://support.google.com/chrome/answer/12929150) or sleeping tabs in Edge. Keep streaming tools, calls and unsaved sites active. Settings changed in those apps are outside K-Optimize recovery.

Windows can [reuse standby pages on demand](https://learn.microsoft.com/en-us/windows-hardware/test/assessments/results-for-the-memory-footprint-assessment). Standby overlaps available RAM. Commit measures virtual memory obligations. Page inputs include mapped-file reads. A single counter or a large cache alone cannot establish memory pressure.

**Cleanup → Review storage → Clear app cache** discards temporary K-Optimize reports. Windows manages the physical memory. **Review in Windows** opens the standard interactive Disk Cleanup tool if available. Review every selection. Deletions are permanent. **Settings → Reduce dashboard polling** changes live refresh from two to six seconds. Hidden dashboards release their counter handles and idle polling stops when no gaming checks are required.

![Cleanup and RAM review in K-Optimize 1.6.0](docs/cleanup.png)

## Find an application across processes

After scanning, **System insights → Apps** groups processes by their full local executable path. Sort by CPU, private working set or read/write rate. A dash means some or all measurements are unavailable. Processes without a usable local path remain in **Processes**. Different executables from the same product appear separately. **Review startup** opens Startup Manager with a path search. Search also matches application names, sources and publishers. **Eligible only** narrows the view to individually reviewable entries. Filtering never grants or revokes approval. Review the full approval list before applying.

Adding a game or protecting an app revokes any matching startup approval. Removing protection later requires fresh approval. Existing backups stay available through Restore.

## Assign automatic gaming profiles

Configure both checklists under **Gaming → My session**. Under **Game detection**, use the profile button next to a game to cycle through **Default**, **Gaming** and **Streaming**. Default follows the active checklist. Streaming uses **Gaming + Streaming**. If several games are already running, the first matching entry in list order determines the automatic profile. The profile stays in effect until all detected games exit or you restore manually. The manual Enable and Dry run buttons use the visible checklist. Automatic detection is optional and disabled by default.

## Compare without changing Windows

Select **Compare** on the dashboard or **System insights → Compare**. Choose **Measure baseline**, wait for the ten samples, and repeat with **Measure again**. Keep the same workload and foreground application during both samples. A positive change means the second reading was higher. CPU and disk differences use percentage points. An increase or decrease alone does not establish cause. Replacing the baseline drops the previous comparison. The readouts and process lists stay in memory until you clear app cache or exit.

Changes use unrounded readings before formatting, so a displayed difference can vary slightly from subtracting the rounded numbers. The three largest contributors are ranked by their measured share of CPU time over usable intervals. An interval needs the same foreground process at both endpoints. A process needs matching creation times and process IDs for an interval to contribute. Work from inaccessible or short-lived processes may be missing. Only positive contributions are listed. No application is closed.

## Data and measurement

- Preferences and timestamped journals live in `%LOCALAPPDATA%\K-Optimize` and use CurrentUser DPAPI. Keep that folder and your Windows profile until all changes are restored. To remove the app, restore pending changes, close it and delete the portable files. Retain the data directory if you need history.
- Logs are local plain text. The runtime can extract bundled native libraries to the Windows temporary directory. The regular executable ignores unsupported arguments. The diagnostic switch `--verify` loads WPF and lays out all pages offscreen without loading saved settings or executing optimizations, returning exit code 0 on success.
- Dashboard CPU uses system times. RAM is physical memory minus available memory. Cache and standby counters can overlap. Pressure uses the Windows low-memory notification. GPU indicates the busiest measured engine. Disk estimates active time from the total physical-disk idle counter. Missing values appear as a dash.
- Each process scan sample spans roughly three seconds. Working set includes shared pages. Private working set uses per-process Windows memory statistics with a performance-counter fallback. Process read/write throughput can include network and other device I/O. CPU is normalized across logical processors. Identity and busy status are descriptive, never permission to close a process.
- Manual optimizations take ten samples about one second apart on each side. Background CPU estimates accessible processes outside the stable foreground process and K-Optimize. Process count is the final snapshot. Startup counts are estimates of enabled or registered Run, folder and packaged entries, excluding one-time launches and tasks. A sign-in trace is needed for startup cost. Automatic sessions skip paired sampling. Cleanup reports verified logical file sizes and volume free space, which can also change for unrelated reasons.
- **Gaming → My session → Compare CSVs** reads local [PresentMon console captures](https://github.com/GameTechDev/PresentMon/blob/main/README-ConsoleApplication.md). Supply one application, process and swap chain per CSV with Application and MsBetweenPresents or FrameTime in milliseconds. Use at least 300 frames and 10 seconds, with durations within 5%. Keep the build, hardware, driver, scene, resolution, settings, overlays and frame cap constant. The tool can only check the recorded identifiers, metric and duration. Mean FPS is 1000 divided by mean frame interval. The 1% low uses the mean of the slowest 1% of intervals, rounded up to whole frames. Consistency uses population standard deviation. Spikes are intervals over 50 ms per minute. Presentation cadence can differ from displayed frames. No capture is started and no FPS gain is inferred.

## Build and test

Use the .NET 10 SDK for Windows x64. From the source root in PowerShell, run `.\Build.ps1`. The script builds and executes the isolated test runner and publishes a self-contained win-x64 executable. Add `-ReadOnlyChecks` to include native inventory, counters, ten-second sampling and offscreen WPF checks. These require a normal Windows user profile. The optional -Screenshots switch also captures three WPF views with generalized labels and adds about 64 seconds of live measurement. Review all captures before sharing. Other test images can contain private information. The script supports `-Sdk <path-to-dotnet.exe>` and `-OfflineFeed <NuGet-directory>`.

Source is in **App** and **Tests**. Run `.\Package.ps1` after a successful build to generate the source and portable ZIP files and verify the archived executable against its SHA-256 checksum. See [SAFETY.md](SAFETY.md), [OPTIMIZATIONS.md](OPTIMIZATIONS.md), [TEST_REPORT.md](TEST_REPORT.md) and [CHANGELOG.md](CHANGELOG.md).

## License and contributions

K-Optimize is distributed under the [MIT license](LICENSE). The portable distribution includes the [.NET runtime license](DOTNET-LICENSE.txt) and [third-party notices](THIRD-PARTY-NOTICES.txt). Review [CONTRIBUTING.md](CONTRIBUTING.md) and [SECURITY.md](SECURITY.md) before submitting code or reporting issues. Never publish your local logs, backup records, process lists or configuration files.
