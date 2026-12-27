# Available changes

No Windows changes are selected on a fresh install. Review each proposed value before applying it. No option requires a reboot. The effects below are desktop preferences. None promises higher game FPS.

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
| Gaming profiles, dashboard | Running → Paused | Avoid periodic K-Optimize dashboard sampling | Low. Charts become unavailable. Exit and AC detection remain active. | Resume on restore or process restart. |
| Gaming or Gaming + Streaming, power plan | A different existing scheme → built-in High performance GUID if available on AC without battery saver | Some workloads may respond differently under load | Moderate. Higher heat, fan noise and power use are possible. A plan may have been customized outside the app. | Restore the original GUID only while the applied scheme is still current and both exist. |
| Cleanup only | Selected, rechecked local crash dumps and recognized WER diagnostics older than 30 days → permanently removed | Reclaims the size of disposable files, subject to filesystem allocation | Moderate. Dumps can be important for troubleshooting. | No rollback. A separate deletion confirmation is mandatory. |

## Eligibility and exclusions

Per-game profile assignment selects one of the two existing checklists for automatic sessions. It adds no new Windows write targets. Use the button next to the game to return to Default, or turn off automatic detection. A wrong assignment may select higher power consumption for the wrong workload. Review both checklists and end a running session through Restore.

The Apps view and Startup Manager filters operate on the scan snapshot. They do not change Windows. Resource totals do not determine startup eligibility. Filtering the list leaves all approvals in scope.

The eight effects use documented SystemParametersInfo calls. **Custom** persists only the selected effects and can exclude previously approved startup entries. **Gaming Mode** and **Gaming + Streaming** store separate choices and use nonpersistent effect changes. Either mode skips effects already off or unavailable. Some applications ignore these system preferences. Automatic activation is off by default. Windows permissions and effective policy always take precedence.

The editable protection list and game list exclude paths from startup actions. Accepted current-user Run registrations are Spotify, Zoom, Opera Stable, Opera Browser Assistant, Opera GX Stable, Opera GX Browser Assistant, Telegram Desktop, Viber and Signal. Each requires explicit approval, an exact name, the quoted expected local path, an approved argument combination and an embedded trusted matching publisher. Application versions and installation locations vary. A rule is not a guarantee of eligibility. The catalog is in [App/Optimizations.cs](App/Optimizations.cs). The browser helper and browser launch are independent. Neither targets updater tasks. Messenger notifications or calls may wait until you open the app.

Unsupported names, types, commands, links and unidentified publishers are kept. This means many systems will have **no eligible startup actions**. Machine entries, RunOnce, startup folders, package registrations and non-Microsoft scheduled logon or boot triggers are inventory only. StartupApproved and package states are read-only hints. Windows is the authority for effective state. Disabled entries removed by K-Optimize are shown with their saved originals. The startup table shows observed CPU and private memory for exact-path matches during a scan. These are not measurements of boot impact.

Game Mode, capture, GPU scheduling, windowed optimization, refresh rate, graphics preferences, permissions, transparency, visual effects and interruption controls can be reviewed through Windows Settings. Use **Refresh readings** to check changes in readable values after a manual adjustment. Some values are inferred from local hints, and others require inspection in Windows. Windows may redirect an unavailable page. The app does not write those undocumented values. Graphics settings require testing against actual drivers and game builds. Microsoft's [FocusSessionManager start API](https://learn.microsoft.com/en-us/uwp/api/windows.ui.shell.focussessionmanager.trystartfocussession) requires limited-access authorization. Review the gaming rule in Windows notification settings instead.

The two gaming profiles intentionally share the same actions. Neither closes applications. No reliable general API proves the absence of unsaved work, uploads, downloads, recordings or voice calls. No reopen action is needed. The protection also covers all overlays and development environments.

The power plan is checked while a temporary session is active, including manually started sessions with automatic detection disabled. Loss of AC or battery saver activation requests plan recovery. Automatic exit recovery targets only applied entries from the active gaming session. A pending conflict requires manual review.

**Compare** provides read-only measurements and an in-memory ranking of measured background CPU contributions. It makes no system changes. A high-ranked process can be essential to the current workload. See the [Windows process enumeration](https://learn.microsoft.com/en-us/windows/win32/api/psapi/nf-psapi-enumprocesses) and [window enumeration](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-enumwindows) APIs used for the dashboard and scan.

Relevant API references include Microsoft's [Run and RunOnce documentation](https://learn.microsoft.com/windows/win32/setupapi/run-and-runonce-registry-keys), [desktop preferences](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-systemparametersinfow), [active power schemes](https://learn.microsoft.com/en-us/windows/desktop/api/powersetting/nf-powersetting-powersetactivescheme) and [Windows Settings URIs](https://learn.microsoft.com/windows/apps/develop/launch/launch-settings-app).
