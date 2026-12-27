# Contributing to K-Optimize

Build on Windows x64 with the .NET 10 SDK. Run `.\Build.ps1` for the isolated suite and self-contained publish. Add `-ReadOnlyChecks` to validate Windows providers and WPF rendering. Hardware and WMI access can vary between machines.

Keep changes focused. Explain the affected Windows versions, the expected benefit, the tradeoff, and how someone can reproduce the result. Attach only sanitized test output. Do not include process lists, local account names, log files or backups.

## Adding an optimization

- Use a documented interface and a narrow, typed setting. Do not accept arbitrary commands, registry paths or binaries.
- Treat missing evidence, unsupported settings, inaccessible identities and dependencies as reasons to skip.
- Include the original state, proposed state, safety checks, dry run, verified backup, verification and rollback. Preserve newer user changes.
- Add tests for cancellation, permission errors, duplicate execution and interrupted recovery. Keep setting writes behind test doubles.
- Keep existing journal enum values stable. Add new values at the end and check old records.
- Update the user-facing tradeoff, restoration instructions, changelog and test report.

Do not benchmark by changing a contributor's workstation. Use an isolated disposable environment for live mutation tests. Performance claims require comparable measurements. Contributions to this project are under the MIT license.
