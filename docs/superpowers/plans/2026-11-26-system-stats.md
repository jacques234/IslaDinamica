# System Stats on Expanded Pill Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task.

**Goal:** Always show CPU, RAM, and system-disk usage when the island is expanded (including during media), with per-metric text colors and a pill border that escalate at high load.

**Architecture:** A `SystemStatsService` samples Windows counters every ~1.5s and publishes a `SystemStatsSnapshot`. Pure threshold helpers map percentages to Normal / Elevated / Critical. `IslandWindow` binds labels + border brushes from the snapshot.

**Tech Stack:** C# / WPF, P/Invoke `GetSystemTimes` + `GlobalMemoryStatusEx`, `DriveInfo` for system drive.

**Spec:** Approved design — always under media; &lt;70 normal, 70–89 amber, ≥90 red; pill border amber/red from worst metric.

## Tasks

### Task 1: Threshold helpers + tests
- [ ] `SystemLoadLevel` + `SystemStatsThresholds.FromPercent`
- [ ] Unit tests for boundaries 69/70/89/90

### Task 2: Snapshot + sampling service
- [ ] `SystemStatsSnapshot` with CPU%, RAM used/total, disk used%
- [ ] `SystemStatsService` timer + event `Changed`

### Task 3: Island UI wiring
- [ ] Stats row in expanded `DockPanel`; taller expand animation
- [ ] Wire service in `App` / `IslandWindow`; color texts + border
- [ ] Update `BACKLOG.md`
