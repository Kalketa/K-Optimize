# Validation report · K-Optimize 1.6.1

## Result

**143 passed, 0 failed.** The Release build produced 0 compiler warnings and 0 errors. The self-contained executable also completed a separate `--verify` startup check with exit code 0.

The build ran on x64 Windows 11 with Microsoft .NET SDK 10.0.405 and 10.0.16 runtime packs. No Windows optimization, startup write, power-plan change, cleanup deletion, restore point or application termination was performed during development.

## Test method

- A separate run passed **117 isolated checks**. Running `.\Build.ps1 -ReadOnlyChecks` includes **26 additional read-only checks** for a total of 143. The public screenshots show the 1.6.0 interface.
- Version 1.6.1 adds three tests for CPU bursts and repeated activity at equal average usage, foreground and process identity changes, and missing intervals. The read-only run also exercises the updated Dry run and Compare views.
- Version 1.6.0 checks two successive clicks on the actual home Dry run control with no prior inventory and no startup approvals. Both returned background readings, left the observed desktop flags unchanged and produced no optimization journal. A separate test activated Preview light, opened Custom effects and returned to the Desktop category. These tests invoke WPF events offscreen. They do not simulate mouse input or test live keyboard focus.
- The host already had all nine visual effects disabled. Isolated fixtures exercised the cases with effects on, unavailable or pending restore, partial failure, cancellation, preview without writes, simulated Light desktop rollback, enum compatibility and quiet-session polling with and without a monitored game or power plan.
- Tests use deterministic in-memory setting adapters for mutation and recovery, a scratch directory inside the workspace for real DPAPI and file interoperability checks, generated timing fixtures for CSV analysis and actual Windows providers for inspection. The tests never call Windows setting setters, a real System Restore request or the cleanup deletion path.
- Published binary size was 140,129,298 bytes. SHA-256 was `C458706D20D39FF78BBF932AF30535653C6992B47D2B61AE7D6A26F9F52FE09E`. Rebuilding with other tooling or runtime packs can change the checksum.
- Version 1.5.0 covers catalog uniqueness, fixed Settings links, matching publisher and path, process policy validation and simulated rollback, stale launch recovery, frame deltas, native client identity, manual preset dry runs, GPU measurements and offscreen layout for all 18 items. Direct changes to process power settings and real game captures were not tested. Opening the Settings window for desktop inspection yielded no accessible target. Vendor interfaces and actual Settings navigation require interactive validation.
- Version 1.4.0 adds two live ten-second RAM checks including commit, page inputs, the low-memory signal and exact-path comparisons, offscreen RAM rendering and report discard. Isolated checks cover missing counters, commit arithmetic, polling schedules, startup command constraints, policy failures, encrypted preference storage and simulated browser rollback. The operating system cleanup tool was never launched. New browser rules require real-world validation on eligible PCs.
- Version 1.3.1 adds processor identification fallback, multi-adapter selection, absent WMI and denied provider simulations, missing counter display, report privacy checks, a live display enumeration and WPF rendering with unavailable optional metrics. The three public images use real offscreen WPF views with generalized device and power labels. The dashboard graph contains 32 actual two-second samples. Only one physical PC was used.
- Version 1.3 adds exact-path grouping, incomplete readings, startup search and protection, previous approval revocation, per-game profile selection and priority, encrypted profile persistence, invalid assignments, invalid intervals, reset I/O counters and offscreen rendering of grouped measurements.
- Added checks for all eight effect getters, simulated per-setting reversals, legacy preference migration, profile separation, in-process pause and resume, nine startup registration patterns, protected roles, startup activity aggregation, WER filenames and an actual eligible startup dry run.
- The eight pages, grouped Apps view and Compare view rendered offscreen at 794 × 568 content pixels. Tests used live read-only scan results and two successive ten-sample measurements. They cover layout creation and bindings without approving changes.
- Version 1.1 checks include conflict retirement, a failed journal save, restoration scope during exit, temporary plan recovery after simulated AC loss, multiple game paths, foreground changes, measured CPU contributions, missing values and replacing the baseline.

## Coverage

| Area | Evidence |
|---|---|
| Identity and protection | Unknown, filename-only, signed background, active-window, security, service, game, hardware and user-protected classifications. Rejected arbitrary arguments, unsupported registry names and unsafe paths. |
| Restore safety | Original startup string preserved, absent value kept absent, power GUID round trip, encrypted journal integrity, invalid records, interrupted write and restore, permission failure and retry, partial failure, cancellation, nested operation, repeated run, idempotency, duplicate targets and user conflicts. |
| Gaming | Disabled by default, activation edge, uncertain process identity, last exit, manual suppression, protected streaming action set and current-executable path detection. |
| Cleanup and measurements | Locked scratch-file open rejected, nested and personal paths excluded, PID reuse rejected, matched timing arithmetic and mixed swap chain rejection, real step totals. |
| Live Windows | Inventory, counters, available schemes, current process matching, animation state reads, dry-run planning, ten-second sampling and WPF rendering. |

The read-only inventory returned process, service and scheduled startup data without reported warnings. CPU, GPU, physical disk and standby counters returned data. Measurements depend on hardware, permissions and workload. No FPS, responsiveness or memory improvement was established.

## Findings addressed during validation

The constrained sandbox lacked a usable DPAPI user profile. Real encryption and recovery were rerun under the normal user context and passed. WMI enumeration initially returned incomplete service and process memory lists. Service enumeration now uses the read-only Service Control Manager interface. Memory readings use per-process Windows counters with a performance-counter fallback and reject ambiguous or inconsistent results. Missing data remains unavailable. The final script also passed after correcting PowerShell argument quoting for MSBuild.

## Remaining validation

Before broad deployment, use disposable Windows 10 and Windows 11 installations for real startup disable/restore, System Restore provider behavior, animation preference propagation, power-plan switching, mid-write crashes, recovery across reboot, different permissions and deletion of seeded throwaway reports. Also check interactive navigation and assistive technologies, multiple monitors and high DPI, sign-in impact, long-running resource cost, battery transitions, Modern Standby, actual game/launcher exits, anti-cheat compatibility, OBS capture and real PresentMon exports. These tests were intentionally outside the read-only development run. No production certification, compatibility guarantee, malware scan or code-signing claim is made.
