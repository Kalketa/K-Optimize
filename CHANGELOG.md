# Changelog

## 1.6.1

- Dry run and Compare show peak CPU and the number of active samples for the top three measured background processes. Missing samples are excluded from the activity fraction.
- The project home now highlights downloads, screenshots, current test coverage and goals. Detailed usage and build instructions moved to [the guide](GUIDE.md).

## 1.6.0

- Fixed the first-run dead end. Dry run checks four desktop preferences with zero startup approvals. The result also includes a three-second background check. Details lists measured CPU contributors.
- Replaced the profile and gaming tab bars with five expandable categories. The sidebar has four destinations. Advanced views have a back button.
- Added Quick desktop and Light desktop. Both require confirmation and save changes for Restore. Classic drop shadows are available separately in Custom effects.
- Quiet utility sessions stop the idle timer when there is no game or power plan to watch. Game detection and power recovery retain their checks.
- Startup approvals remain separate. Existing preferences are preserved. Fresh Custom profiles start with startup integration off.

## 1.5.0

- Published a [roadmap](ROADMAP.md) for a free, open-source PC optimizer across everyday work, gaming, streaming and development.
- Added a guided review for ten overlay and capture features, five Windows settings and three opt-in temporary actions. No app or game is force-closed.
- Added a Windows 11 EcoQoS request scoped to this instance of K-Optimize. It is never applied to a game, launcher or background app.
- Compare resource readings by item. Import matched PresentMon captures to see observed FPS and 1% low differences, frame-time deviation and spikes.
- Extended read-only Windows checks and recovery tests. Results from other PCs and disposable Windows environments are welcome.

## 1.4.0

- Added ten-second RAM checks, before-and-after app memory totals, Windows low-memory signals, committed bytes and page inputs. Review startup entries directly from a selected memory result.
- Added strict background-only startup rules for supported Chrome, Edge and Brave registrations. Known browser policy keys block the action.
- Added a way to discard temporary app reports, an interactive Windows Disk Cleanup shortcut and a lower-frequency dashboard option. Idle monitoring stops when it has no work.
- Extended tests for RAM sampling, unavailable readings, memory comparisons, polling, policy checks, command rejection and browser startup rollback.

## 1.3.1

- Fall back to active Windows display adapters when WMI provides no GPU names. Keep available hardware readings when a registry field or storage volume cannot be inspected.
- Show missing measurements after a failed counter collection instead of reusing old numbers.
- Added a local compatibility report in Settings. Copying is explicit and the app never submits it.
- Added an optional screenshot capture for maintainers, a tester guide and a GitHub feedback form.

## 1.3.0

- Grouped measured CPU, private working set and I/O by local executable path under Optimize → Apps. Missing readings stay unavailable.
- Added searchable startup registrations, an eligibility filter and a shortcut from each matching app. Protection and game registration revoke matching startup approvals.
- Added per-game automatic profile selection with deterministic handling of overlapping games. Manual profile selection is independent.
- Rejected invalid sample intervals and backwards I/O counters. Unavailable Windows memory pressure signals have a separate status.
- Added a checksum manifest for both downloadable archives and the portable executable.

## 1.2.0

- Expanded validated current-user startup support to nine registration patterns. Added observed CPU and private memory by exact executable path.
- Added six desktop controls to the two existing effects. All eight support Custom preferences and session-only gaming use. Custom can omit approved startup items.
- Added independent gaming and streaming selections and optional dashboard sampler suspension. Game and AC monitoring remain active.
- Added Windows startup shortcuts and a settings refresh with observed differences. Expanded crash report recognition and tightened WER filename validation.
- Prepared an MIT-licensed source distribution and included runtime notices.

## 1.1.0

- Added read-only comparisons of two ten-sample runs, signed differences and top measured background CPU contributors.
- Added **Keep current** for confirmed recovery conflicts. It retires one pending rollback without changing Windows.
- Recover the temporary power plan when AC is lost or battery saver starts, while retaining any other gaming options.
- Limit unattended recovery to applied items in the active gaming session. Remove duplicate exit confirmation and guard against changes while a confirmation is open.
- Use a reusable native process-ID buffer for dashboard counts, one process enumeration for multiple game names and one window enumeration per detailed snapshot.
- Publish in a versioned folder to keep previous builds available.

## 1.0.0

- Initial native Windows x64 WPF release with eight pages and opt-in profiles.
- Added read-only hardware, service, startup and process inventory, native performance counters, timing comparisons and PresentMon CSV import.
- Added protected path and game selection, explicit startup approvals, desktop animation options and temporary power-plan selection.
- Added per-user encrypted session records, dry runs, cancellation, conflict-aware recovery and isolated tests.
- Added separately confirmed diagnostic file cleanup with handle and identity checks.
- Excluded automatic process closure and unsupported hardware or registry tweaks.
