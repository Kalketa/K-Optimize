# Safety and recovery

## First run

Use **Dry run** immediately. It needs no startup approval. It reads desktop preferences and briefly samples CPU, RAM and disk activity. It writes local activity logs only. CPU leaders stay in memory and disappear when you clear reports or exit. The two desktop presets never edit startup entries. Check the exact list in the confirmation before applying. Restore any new shadow preference with version 1.6 or later.

## Authority

K-Optimize runs as the invoking user. It requests no elevation and never installs a service, task, startup monitor, hardware driver or security exception. Permissions, policies and platform support are honored. The process identity scanner opens limited query handles for metadata and resource counters. It does not read game memory or inject code. Games are identified by an exact path in the current Windows session.

Other processes, services, tasks, hardware and security components are outside the write surface. This protects Defender, Firewall, UAC, SmartScreen, update and recovery, RPC, WMI, the shell, search, store, licensing, authentication, networking, DNS, Bluetooth, audio, peripherals, chipset and GPU drivers, anti-cheat, VPNs, game launchers and streaming dependencies. The same applies to unrecognized components. No process priority, CPU tuning, service changes, forced memory clearing, cache purges, boot edits or executable changes are supported.

The only application-controlled Windows writes are the listed current-user startup actions, documented desktop preferences and power scheme activation. File cleanup is explicit and separate. The program can request a System Restore point before an optimization. It never enables protection or changes restore-point policy. Microsoft documents that a successful [CreateRestorePoint request](https://learn.microsoft.com/en-us/windows/win32/sr/createrestorepoint-systemrestore) can skip creation under the Windows frequency limit. The result is recorded. Lack of permission or an unavailable provider leaves the app's own journal as the recovery method.

Pausing the dashboard sampler and opting K-Optimize into EcoQoS create local journal entries. A Windows restore point is unnecessary for sessions limited to these two application-only changes. All other profiles request one before their first system change. The gaming and streaming checklists are separate. Earlier animation and power selections migrate to both lists on upgrade. Restore outstanding changes in the same or a newer release, since older releases cannot interpret new effect types.

## Recovery protocol

1. Examine the eligible targets, proposed state and tradeoffs. A dry run performs compatibility and identity checks without changing the optimization targets. Operational logs can still be written.
2. Before applying, the app writes the exact supported original values, intended values, IDs, timestamps, profile and reasons under `%LOCALAPPDATA%\K-Optimize`. It encrypts the record with Windows DPAPI for the current user, flushes it, replaces the journal, reads it back and verifies the contents. A failed backup prevents the associated write.
3. Before each change the app records write intent, rechecks compatibility and current state and then verifies the resulting value. A failure triggers an attempt to reverse any partial change. Other independent targets may proceed. Cancellation takes effect at step boundaries and leaves earlier successful operations available in Restore.
4. Choose **Restore** to undo individual items, a gaming session or all pending changes in reverse order. A value already equal to its original needs no write. A differing third value is preserved as a conflict. For a disabled startup entry, the saved path, command shape and trusted publisher must still match. If the software was removed, do not create a replacement executable to force recovery.
5. On relaunch, a pending gaming session or interrupted write opens Restore and blocks new applications of profiles. Damaged records are isolated. Preserve the journal folder. If DPAPI cannot decrypt it, use the original Windows user profile and intact backup files. Avoid deleting conflict records while investigating them. If recovery is unavailable, inspect the original settings shown in Restore and use Windows or the originating application's settings manually.

If Restore reports a conflict, **Retry restore** rechecks the live value. **Keep current** requires confirmation and only closes that specific rollback when the value still differs from both recorded states. It writes the updated journal and leaves Windows untouched. The entry stays in history, but the retired rollback is no longer available.

The journal covers individual settings. Windows does not provide an atomic transaction covering all these APIs. A setting changed to the identical proposed value by another program cannot be distinguished from an app-applied value. Concurrent changes made between the last check and a Windows API call are possible. Avoid other tuning tools and changing these preferences during a session.

## Manual gaming tools

Quick actions use the same validated journal as other sessions. The optional Windows 11 EcoQoS request applies only to the current K-Optimize process through its own handle. It can start only from a recognized system-managed policy. A per-launch identifier prevents a journal from applying power settings to a subsequent instance. After a crash, an earlier instance has already released its policy. Complete pending recovery from Restore.

The All overlays checklist never edits vendor configuration, closes processes, simulates hotkeys, injects code or disables Windows components. Show app checks the selected client path and current session and requests an existing window. No third-party executable is launched by this control. Settings links are restricted to a fixed list. Windows or vendor changes made by the user must be reversed there. Clear app cache discards unsaved review marks and per-option comparisons.

## Automatic gaming

Each registered path can select a predefined gaming checklist for automatic use. A profile assignment cannot contain commands. It must reference a registered game. If multiple games match, the first listed match decides the profile at activation. The chosen profile is checked again before starting the operation. Later game launches leave the current session unchanged. Adding a protected or monitored executable removes its startup approval. This does not undo a change already applied.

Automatic switching is off initially. It runs only in the open application and checks at roughly two-second intervals when idle. Matching requires a user-selected executable path. The app does not open or run the chosen file. If a candidate process cannot be identified, an existing session waits for an unambiguous exit. A long-running operation, short-lived process or inaccessible protected game can delay or prevent detection. End the session manually in those cases. A manual session without a detected game stays active until explicitly restored or closed.

The selected power scheme can affect the whole machine. AC and battery saver checks apply at activation and during a session. If AC is lost, the power status becomes unavailable or battery saver is enabled, K-Optimize attempts to restore just the temporary power scheme on the next idle check. Any temporary animation change stays in effect until session recovery. If power recovery fails, use Restore. Automatic game-exit recovery skips conflicting entries and changes outside that session.

## Cleanup boundary

Only direct children of the current user's local CrashDumps, Temp and Microsoft Windows WER Temp directories are candidates. The app accepts narrow report names and checks the minidump magic for dumps. It skips new files, links, multiple hard links, special attributes, locked files and uncertain types. It reopens with exclusive access, checks the final path, file ID, volume, last write and size against the reviewed record, and requests deletion by handle. It never recursively sweeps application directories. Other old temporary files and logs are counted separately and left untouched. A file's age alone cannot establish that it is disposable. Keep any reports needed by support.

No scanning of Downloads, Desktop, game saves, browser data, developer projects, virtual environments, AI models or personal media is conducted for cleanup. Windows Storage is an external settings page. Any deletion you choose there follows Windows rules.

## RAM and external cleanup

RAM check is read-only. K-Optimize never flushes the Windows standby list, purges system caches, trims application working sets or forces a garbage collection. Clear app cache removes references to temporary scan and comparison results only. The runtime schedules collection.

The [Windows Disk Cleanup](https://learn.microsoft.com/en-us/windows-server/administration/windows-commands/cleanmgr) button requires confirmation and opens the local Windows system executable without arguments. K-Optimize supplies no category selections and invokes no unattended mode. Review the Windows selections, including defaults. Leave personal files, Downloads, Recycle Bin, drivers, rollback material and shader caches untouched. External cleanup is outside the journal.

## Privacy and validation boundaries

The optional **Settings → Copy report** button replaces the clipboard contents with the displayed summary. Windows clipboard history and sync preferences apply. It includes the application version, Windows build, architecture, scaling, availability of selected counters and the performance plan, and scan status. It omits process names, paths, detailed hardware names and log messages. Review it before sharing.

The application has no analytics, update or network client. It uses local Windows providers and cache-only signature validation. Windows and drivers control their own behavior. Local paths may identify a user. Journals and preferences are protected for that account. The activity log is plain text with bounded rotation. Do not share logs or screenshots without reviewing them. Offline publisher checks can miss legitimate catalog-signed software. A missing publisher never authorizes a change.

See [TEST_REPORT.md](TEST_REPORT.md) for what was exercised and what still requires an isolated Windows machine.
