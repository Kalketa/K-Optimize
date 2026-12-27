# K-Optimize roadmap

## What we are building

K-Optimize aims to be a free, open-source Windows PC optimizer for everyday use, work, gaming and streaming. People should be able to find out why a PC feels slow, fix what they understand, measure the difference and undo supported changes. Gaming is one part of that toolkit.

The official project will keep its complete feature set, source, builds, backups and recovery tools free. No paid unlocks, subscriptions, advertisements, data sales or mandatory account. MIT permits independent redistribution and commercial use. Anyone can inspect and build the code. AI can help contributors write code and tests. Every change still needs human review, technical evidence and a recovery plan.

## Available in the 1.6 test build

| Need | What you can do today |
|---|---|
| Sluggish desktop | Preview desktop transitions and redraw options. Measure CPU, RAM, disk activity and available GPU counters. Group process usage by executable. Compare two runs. |
| Slow sign-in | Inspect registrations, protect apps and reversibly exclude individually approved, recognized startup entries. |
| Low memory or little disk space | Check memory pressure, compare private working sets and review old diagnostics for separate deletion. |
| Gaming and streaming | Test temporary power and utility settings, review overlays one at a time and compare frame timing from PresentMon captures. |
| Recovery | Preview, confirm and inspect recorded changes. Undo individual settings, sessions or all supported changes. |

## Next priorities

These are proposals. They are separate from the features shipping today.

1. **Verify more PCs first.** Test Windows 10 and 11, different languages, screen readers and high DPI. Include Intel and AMD CPUs, integrated and discrete graphics, low-memory systems and battery-powered laptops. Publish the tested combinations and unresolved issues. Use disposable installations to test real rollback, forced restarts and blocked permissions.
2. **Make startup improvements measurable.** Compare sign-in times across several boots where Windows provides suitable local events. Add eligible publisher and command patterns only with positive and negative fixtures. Keep updaters, drivers and unknown entries untouched.
3. **Explain background work.** Show sustained activity separately from a brief spike. Add per-app disk and GPU attribution where Windows exposes reliable counters. Include local benchmarks for K-Optimize's own CPU, memory and wakeups.
4. **Help people recover storage.** Add a read-only space breakdown, size changes over time and opt-in review for verified disposable files. Never infer that a personal file, developer environment or cache can be deleted from size or age alone.
5. **Support laptops and workstations.** Compare AC and battery workloads separately. Add power and thermal readings only from supported providers. Protect video calls, hardware encoding, capture, development tools and local AI jobs.
6. **Improve gaming evidence.** Support repeated benchmark pairs, show variation and compare frame-time distributions. Add direct overlay switches only if a vendor provides a supported way to read, change, verify and restore the exact setting.
7. **Make public builds easier to trust.** Publish reproducible build instructions, compatibility reports, dependency notices and checksums. Pursue publisher signing and independent review. Keep offline operation available.

## How a feature earns its place

- Start with a specific slowdown, the affected workload and a measurement that can reveal improvement or regression. Include a way to report no change.
- Explain the cost, affected scope, evidence, compatibility, original value and rollback. Make a separate confirmation mandatory for permanent cleanup.
- Keep scans read-only. A missing metric stays unavailable. Never convert item counts into a fabricated health score or estimate an FPS increase from CPU load.
- Use supported APIs and least privilege. Retain the option to provide a guided manual control when automation would be unreliable.
- Exclude registry cleaners, forced memory purges, security reductions, mass service changes, forced process termination and invasive game modifications. A competing product offering a switch is insufficient evidence of benefit.

## Help set priorities

[Send a public test report](https://github.com/Kalketa/K-Optimize/issues/new?template=test-report.yml) in English or Croatian, or [suggest a feature](https://github.com/Kalketa/K-Optimize/issues/new). Describe the problem, how you would measure success and what must keep working. Omit private paths, raw logs, backups and process lists. See [Contributing](CONTRIBUTING.md) and [Security](SECURITY.md).
