# Available changes

The first screen offers two fixed, manual desktop presets. **Quick desktop** checks control, minimize/restore, menu and drop-down animations. **Light desktop** checks full-window dragging, smooth list scrolling and classic drop shadows. Neither preset inherits startup approvals or changes the saved profile. Both skip settings already off, unavailable or tracked by an active backup. Review each proposed value before applying it. No option requires a reboot. The effects below are desktop preferences. None promises higher game FPS.

| Profile and scope | Required state and proposed change | Plausible benefit | Tradeoff and risk | Recovery |
|---|---|---|---|---|
| Safe or Custom, individual startup entry | An approved, supported current-user Run string exists → omit it at sign-in | Less sign-in and background work if the app remains unopened | Low. Notifications and automatic launch can be missed. The installed app may recreate its own registration. | Write the exact original REG_SZ back only when still absent and the trusted identity still matches. Effective at the next sign-in. |
| Desktop controls | Animations On → Off | Less motion in supporting controls | Low. Fewer visual cues. | Restore previous flag. |
| Window transitions | Minimize and restore animations On → Off | Show final state immediately | Low. Less context while switching windows. | Restore prior ANIMATIONINFO value. |
| Menus | Animation On → Off | Open without slide or fade | Low. Abrupt transitions. | Restore prior flag. |
| Selection feedback | Selection fade On → Off | Shorten the trailing menu effect | Low. Some feedback disappears. | Restore prior flag. |
| Combo boxes | Slide-open On → Off | Display drop-down choices immediately | Low. Less motion feedback. | Restore prior flag. |
| Lists | Smooth scrolling On → Off | Skip intermediate list frames | Low. Scrolling can feel less fluid. | Restore prior flag. |
| Tooltips | Animation On → Off | Remove tooltip transitions | Low. More abrupt hints. | Restore prior flag. |
| Window dragging | Show content while dragging On → Off | Limit redraws in compatible windows | Low. An outline replaces live contents during drag. | Restore full-window dragging. |
| Classic drop shadows | On → Off | Skip drawing shadows on supported popups | Low. Less depth on compatible windows. Modern windows may ignore this preference. | Restore the previous [SystemParametersInfo flag](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-systemparametersinfow) via Restore. |
| Gaming profiles, dashboard | Running → Paused | Avoid periodic K-Optimize dashboard sampling | Low. Charts become unavailable. Exit and AC detection remain active. | Resume on restore or process restart. |
| Gaming or Gaming + Streaming, power plan | A different existing scheme → built-in High performance GUID if available on AC without battery saver | Some workloads may respond differently under load | Moderate. Higher heat, fan noise and power use are possible. A plan may have been customized outside the app. | Restore the original GUID only while the applied scheme is still current and both exist. |
| Cleanup only | Selected, rechecked local crash dumps and recognized WER diagnostics older than 30 days → permanently removed | Reclaims the size of disposable files, subject to filesystem allocation | Moderate. Dumps can be important for troubleshooting. | No rollback. A separate deletion confirmation is mandatory. |
| Reduce dashboard polling | Live dashboard every 2 seconds → every 6 seconds | Fewer dashboard queries and redraws | Low. Brief usage peaks can be missed. | Uncheck in Settings. Does not change game detection or Windows. |
| Clear app cache | Discard current inventory, memory checks, benchmark comparison and cleanup candidate lists | Releases references to temporary K-Optimize data | Low. Previous temporary results are lost. No guarantee of immediate RAM recovery. | Rescan or repeat measurements. Saved preferences and journals are retained. |
| Open Windows Disk Cleanup | Launch the system utility with no cleanup flags | Review additional Windows-managed temporary data | No deletion on launch. Confirming deletion in Windows can permanently discard data. | Cancel before deleting. External deletions have no K-Optimize rollback. |

## Gaming Mode controls

These controls are independent of saved profiles and automatic game detection. A system scan or a dry run never changes overlays. **Review all** starts a guided checklist and read-only inventory. **Reviewed** records a local checkmark and advances. **Show app** only attempts to bring an existing verified client window forward. A visible process cannot prove that its overlay is active. The CPU and private memory labels refer to matching processes at the last scan. They can include other work done by that client.

| Manual quick action | What changes | Benefit and cost | Undo |
|---|---|---|---|
| Quiet utility | Pause K-Optimize charts and request EcoQoS for K-Optimize on an eligible Windows 11 installation | Low risk. May reduce monitoring and scheduling overhead. The utility may react more slowly. Hidden charts already stop polling. | End and restore, individual Restore, or process exit. |
| AC performance | Select the existing High performance scheme on AC if eligible | Moderate risk. Compare responsiveness under load against higher power use, heat and noise. | Restore saved scheme. AC loss requests plan recovery. |
| Quiet + AC | Combine the two actions, skipping unsupported settings | Moderate risk. Costs of both actions apply. Preview first. | Restore the session or individual settings. |

These actions require confirmation and no restart. K-Optimize reads and verifies the supported [process power policy](https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-setprocessinformation) and skips unrecognized masks. An EcoQoS request can affect how Windows schedules the utility. No timer resolution, CPU affinity or priority class is set. The goal is to keep background work modest. The benefit can be negligible.

### Guided checks

Record each original setting. Change and restore it in its own application. External controls are outside the K-Optimize journal. Relaunch the game where required by the vendor. Never interrupt a recording to perform a test.

| Check | When to test | What may be lost |
|---|---|---|
| Windows background clips | Check continuous recording first if you already record elsewhere. | Recent clips. |
| Xbox Game Bar | Unpin unused widgets. The controller shortcut is a separate setting. | On-screen stats or chat. |
| NVIDIA Instant Replay | Test a second recording buffer separately. Save clips first. | Unsaved replay history. |
| NVIDIA filters | Compare active post-processing in a GPU-limited scene. | Color or HDR effects. |
| NVIDIA overlay | Check HUD and monitoring after reviewing capture needs. | Overlay shortcuts and recording controls. |
| Steam | Test per title. | Purchases, invites or other game-specific features. |
| Discord | Try the game overlay switch while preserving voice. | On-screen chat and voice indicators. |
| Ubisoft Connect | Keep enabled when multiplayer depends on it. | Social features and invites. |
| AMD Radeon | Review metrics and replay separately. | Metrics or replay history. |
| OBS capture | Test third-party overlay inclusion in the source preview off-air. | Viewers may see different elements. The source setting does not disable overlays globally. |

The five Windows shortcuts address Game Mode, notification rules, per-game graphics, display refresh and background permissions. They open [documented Windows Settings pages](https://learn.microsoft.com/en-us/windows/apps/develop/launch/launch-settings). Effective options vary by build, device and policy. Registry hints marked with an asterisk are read-only and can disagree with the effective state. Avoid disabling a required capture, voice or sync feature.

Vendor references include [Steam](https://help.steampowered.com/en/faqs/view/3978-072C-18DF-FBF9), [Discord](https://support.discord.com/hc/en-us/articles/217659737-Game-Overlay-101), [NVIDIA](https://www.nvidia.com/en-us/geforce/news/nvidia-app-download-and-features/), [Ubisoft](https://www.ubisoft.com/en-us/help/article/000103536), [AMD](https://www.amd.com/en/resources/support-articles/faqs/dh-026.html) and [OBS](https://obsproject.com/kb/game-capture-source). No vendor files or third-party registry scripts are installed.

### Measuring a single change

Use the same scene, game build, foreground window, cap, graphics settings, drivers, power source and stream load. Change only the selected variable. The two ten-second runs show system and estimated background CPU, mean busiest GPU engine, disk activity and available RAM. Usage differences are percentage points. Missing readings stay blank or dashed. These short desktop measurements do not measure frame rate. A temporary session can persist readings in its journal. Clearing item results removes only the in-memory comparison.

Import two comparable [PresentMon](https://github.com/GameTechDev/PresentMon/blob/main/README-ConsoleApplication.md) CSVs for frame results. The difference is 100 × (after − before) / before. Negative values are possible. The app cannot verify which control changed or establish causality. Repeat several times and keep a change only if the result consistently exceeds natural run-to-run variation.

## Browser background startup

Separate current-user rules recognize GoogleChromeAutoLaunch_, MicrosoftEdgeAutoLaunch_ or BraveBrowserAutoLaunch_ followed by exactly 32 hexadecimal characters. Only the exact quoted Program Files executable for Chrome or Brave or Program Files (x86) executable for Edge can match. The only approved arguments are --no-startup-window with or without /prefetch:5. A matching trusted publisher is required. The corresponding browser policy key in machine or user Software/Policies, or an error checking it, blocks the operation. Cloud policy cannot be fully detected. Leave managed devices unchanged.

Risk is low for an explicitly reviewed optional entry. The browser may start more slowly and background alerts or extensions may wait for manual launch. A browser can recreate the entry. No running browser, updater, WebView runtime, browser profile or cache is targeted. Restore writes the exact original string only after identity and policy revalidation. If a browser policy is introduced later, restoration can remain pending. Consult the administrator before making further changes.

## Measurements

RAM check uses [Windows performance information](https://learn.microsoft.com/en-us/windows/win32/api/psapi/ns-psapi-performance_information) and a low-memory notification. Mean and minimum available RAM, low-memory observations and mean page inputs cover the sample window. The other counters and app totals are endpoint snapshots. Incomplete private working sets are excluded. Compare under similar workloads and do not add overlapping counters together.

## Eligibility and exclusions

Per-game profile assignment selects one of the two existing checklists for automatic sessions. It adds no new Windows write targets. Use the button next to the game to return to Default, or turn off automatic detection. A wrong assignment may select higher power consumption for the wrong workload. Review both checklists and end a running session through Restore.

The Apps view and Startup Manager filters operate on the scan snapshot. They do not change Windows. Resource totals do not determine startup eligibility. Filtering the list leaves all approvals in scope.

The nine effects use documented SystemParametersInfo calls. **Custom** persists only the selected effects and can exclude previously approved startup entries. **Gaming Mode** and **Gaming + Streaming** store separate choices and use nonpersistent effect changes. Either mode skips effects already off or unavailable. Some applications ignore these system preferences. Automatic activation is off by default. Windows permissions and effective policy always take precedence.

The editable protection list and game list exclude paths from startup actions. Accepted current-user Run registrations are Spotify, Zoom, Opera Stable, Opera Browser Assistant, Opera GX Stable, Opera GX Browser Assistant, Telegram Desktop, Viber and Signal. Each requires explicit approval, an exact name, the quoted expected local path, an approved argument combination and an embedded trusted matching publisher. Application versions and installation locations vary. A rule is not a guarantee of eligibility. The catalog is in [App/Optimizations.cs](App/Optimizations.cs). The browser helper and browser launch are independent. Neither targets updater tasks. Messenger notifications or calls may wait until you open the app.

Unsupported names, types, commands, links and unidentified publishers are kept. This means many systems will have **no eligible startup actions**. Machine entries, RunOnce, startup folders, package registrations and non-Microsoft scheduled logon or boot triggers are inventory only. StartupApproved and package states are read-only hints. Windows is the authority for effective state. Disabled entries removed by K-Optimize are shown with their saved originals. The startup table shows observed CPU and private memory for exact-path matches during a scan. These are not measurements of boot impact.

Game Mode, capture, GPU scheduling, windowed optimization, refresh rate, graphics preferences, permissions, transparency, visual effects and interruption controls can be reviewed through Windows Settings. Use **Refresh readings** to check changes in readable values after a manual adjustment. Some values are inferred from local hints, and others require inspection in Windows. Windows may redirect an unavailable page. The app does not write those undocumented values. Graphics settings require testing against actual drivers and game builds. Microsoft's [FocusSessionManager start API](https://learn.microsoft.com/en-us/uwp/api/windows.ui.shell.focussessionmanager.trystartfocussession) requires limited-access authorization. Review the gaming rule in Windows notification settings instead.

The two gaming profiles intentionally share the same actions. Neither closes applications. No reliable general API proves the absence of unsaved work, uploads, downloads, recordings or voice calls. No reopen action is needed. The protection also covers all overlays and development environments.

The power plan is checked while a temporary session is active, including manually started sessions with automatic detection disabled. Loss of AC or battery saver activation requests plan recovery. Automatic exit recovery targets only applied entries from the active gaming session. A pending conflict requires manual review.

**Compare** provides read-only measurements and an in-memory ranking of measured background CPU contributions. It makes no system changes. A high-ranked process can be essential to the current workload. See the [Windows process enumeration](https://learn.microsoft.com/en-us/windows/win32/api/psapi/nf-psapi-enumprocesses) and [window enumeration](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-enumwindows) APIs used for the dashboard and scan.

Relevant API references include Microsoft's [Run and RunOnce documentation](https://learn.microsoft.com/windows/win32/setupapi/run-and-runonce-registry-keys), [desktop preferences](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-systemparametersinfow), [active power schemes](https://learn.microsoft.com/en-us/windows/desktop/api/powersetting/nf-powersetting-powersetactivescheme) and [Windows Settings URIs](https://learn.microsoft.com/windows/apps/develop/launch/launch-settings-app).
