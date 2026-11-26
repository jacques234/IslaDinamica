# Notificaciones en la isla — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Flash Windows toast notifications in the Dynamic Island for a few seconds, with per-app enable/disable and a minimal settings UI.

**Architecture:** A `NotificationListenerService` reads toasts via `UserNotificationListener` (event if available; otherwise poll `GetNotificationsAsync`). New toasts are filtered by `NotificationPreferencesStore` (JSON). `IslandWindow` gains a temporary “notification” presentation mode that auto-collapses after ~4s and yields back to media/clock. A small WPF settings window toggles apps and shows permission status.

**Tech Stack:** WPF, .NET 11 / C# 15, `Windows.UI.Notifications.Management.UserNotificationListener`, local JSON preferences.

**Spec:** [docs/superpowers/specs/2026-11-26-notificaciones-design.md](../specs/2026-11-26-notificaciones-design.md)

## Global Constraints

- Keep existing media overlay behavior unless a notification flash is active.
- Do not require MSIX for the first cut; support unpackaged via polling fallback when `NotificationChanged` fails.
- Default for newly seen apps: **enabled**.
- Flash duration: **4 seconds**.
- No notification history UI in this cut.

## Review Focus

- Permission denied → island never crashes; media still works.
- Burst of many toasts → show newest; do not stack endless expansions.
- App filter off → toast ignored even if listener sees it.
- Hover during flash → do not yank-collapse under the cursor.
- Unpackaged `NotificationChanged` COM failure → fall back to polling without user-visible error spam.

---

### Task 1: Model + preferences store

**Files:**
- Create: `src/IslaDinamica/Services/IslandNotification.cs`
- Create: `src/IslaDinamica/Services/NotificationPreferencesStore.cs`
- Create: `src/IslaDinamica/Services/NotificationPreferences.cs`
- Test: `tests/IslaDinamica.Tests/NotificationPreferencesStoreTests.cs`

**Interfaces:**
- Produces:
  - `record IslandNotification(string AppId, string AppName, string Title, string Body, DateTimeOffset CreatedAt, uint NativeId)`
  - `NotificationPreferencesStore` with `bool IsEnabled(string appId)`, `void SetEnabled(string appId, string appName, bool enabled)`, `IReadOnlyList<AppPreference> List()`, `void RememberApp(string appId, string appName)`
  - Persistence under `%LocalAppData%\IslaDinamica\notification-preferences.json`

- [ ] **Step 1: Add test project** `tests/IslaDinamica.Tests` (xUnit) referencing the WPF project or a small shared logic approach — prefer testing `NotificationPreferencesStore` in isolation (file path injectable).

- [ ] **Step 2: Write failing tests** for default-enabled new apps, persist round-trip, and `IsEnabled` after disable.

- [ ] **Step 3: Implement store + models**

- [ ] **Step 4: Run tests — expect PASS**

- [ ] **Step 5: Commit** `feat(notifications): add preferences store for per-app toggles`

---

### Task 2: Notification listener service

**Files:**
- Create: `src/IslaDinamica/Services/NotificationListenerService.cs`
- Modify: `src/IslaDinamica/App.xaml.cs` (construct + dispose)
- Test: `tests/IslaDinamica.Tests/NotificationListenerServiceTests.cs` (filter logic unit-tested via extracted helper if WinRT hard to mock)

**Interfaces:**
- Consumes: `NotificationPreferencesStore`
- Produces:
  - `event EventHandler<IslandNotification>? Received`
  - `Task StartAsync()` → `RequestAccessAsync`, then subscribe **or** start 1s poll
  - `Task<UserNotificationListenerAccessStatus> GetAccessStatusAsync()` / `RequestAccessAsync()`
  - Only raise `Received` when `store.IsEnabled(appId)` is true; always `RememberApp` when a toast is seen

**Approach:**
1. Call `UserNotificationListener.Current.RequestAccessAsync()`.
2. Try `NotificationChanged += ...`. On `COMException` / failure, start `DispatcherTimer` 1s polling `GetNotificationsAsync(NotificationKinds.Toast)` and diff by `Id`.
3. Map toast XML / `Notification.Visual` text elements to `Title`/`Body` (first two text nodes is enough).

- [ ] **Step 1: Implement mapper + filter helper with unit tests** (`TryMap`, “disabled app does not emit”)

- [ ] **Step 2: Implement `NotificationListenerService` with event/poll dual path**

- [ ] **Step 3: Wire into `App` lifetime (create, `StartAsync` after window shown or from window loaded)**

- [ ] **Step 4: Manual smoke: grant permission, send a Windows toast (or use another app), confirm service raises (temporary Debug log ok)**

- [ ] **Step 5: Commit** `feat(notifications): listen for Windows toasts with poll fallback`

---

### Task 3: Island flash presentation

**Files:**
- Modify: `src/IslaDinamica/Overlay/IslandWindow.xaml`
- Modify: `src/IslaDinamica/Overlay/IslandWindow.xaml.cs`

**Interfaces:**
- Consumes: `NotificationListenerService.Received`, existing expand/collapse
- Behavior:
  - On `Received`: switch UI to notification content, `Expand()`, start 4s `DispatcherTimer`
  - On timer tick: if not pinned and not hovering → `Collapse()` and restore media/clock labels
  - While flash active, media updates may refresh backing state but must not steal the visible flash
  - Burst: restart the 4s timer with the newest notification

- [ ] **Step 1: Add notification content panel in XAML** (app name + title + body; collapsed label can show truncated title during flash)

- [ ] **Step 2: Wire `Received` → flash state machine in code-behind**

- [ ] **Step 3: Manual verify: toast → expand ~4s → collapse to media/clock; hover during flash does not force-collapse**

- [ ] **Step 4: Commit** `feat(notifications): flash island for incoming toasts`

---

### Task 4: Settings window (per-app toggles + permission)

**Files:**
- Create: `src/IslaDinamica/Settings/NotificationSettingsWindow.xaml`
- Create: `src/IslaDinamica/Settings/NotificationSettingsWindow.xaml.cs`
- Modify: `src/IslaDinamica/Overlay/IslandWindow.xaml(.cs)` — context menu “Ajustes de notificaciones…”
- Modify: `BACKLOG.md` — mark notification items done / note history still pending

**Interfaces:**
- Shows access status (`Allowed` / `Denied` / `Unspecified`)
- Button “Pedir permiso” → `RequestAccessAsync` or open `ms-settings:privacy-notifications` when Denied
- `ListBox`/`ItemsControl` of apps with `ToggleButton` bound to store
- Refresh list when window opens

- [ ] **Step 1: Build settings window UI + load from store**

- [ ] **Step 2: Context menu on pill opens settings (show activated OK for this window)**

- [ ] **Step 3: Manual verify: disable an app → its toasts no longer flash; enable again → flash returns**

- [ ] **Step 4: Update `BACKLOG.md`**

- [ ] **Step 5: Commit** `feat(notifications): add per-app notification settings`

---

## Manual test plan (end-to-end)

1. Launch isla → grant notification access when prompted.
2. Trigger toast from an allowed app → island expands with text → collapses after ~4s.
3. Open settings → disable that app → new toast ignored.
4. With Spotify/browser playing → toast interrupts briefly → media returns.
5. Deny permission in Windows Settings → isla keeps running; no crash.
