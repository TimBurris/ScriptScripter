# Open a database's scripts from a shared folder path, and apply to sibling databases

**Status:** Draft
**Date:** 2026-09-22
**Repo:** ScriptScripter

## Problem

Tim's Syndeo project has two databases, SyndeoBroker and SyndeoWaste, whose
`ScriptContainer`s both point at the same folder,
`e:\code\syndeo\database\scripts`. DiffNinja can already launch
`ScriptScripter.DesktopApp.exe -a "<path>"` to pop the Add New Script dialog
for whichever git worktree is open in Visual Studio (spec
`001-worktree-add-script.md`), but there is no equivalent for the far more
common next step: reviewing and applying the scripts that are already
committed. After adding and applying a script to SyndeoBroker from a
worktree, Tim has no way to bring SyndeoWaste up to date against that same
worktree folder without hand-registering a throwaway `ScriptContainer` for
it in the config file — something he'd have to repeat, and clean up, for
every worktree he creates.

## Behavior

### `-o` / `--open <path>`

- `ScriptScripter.DesktopApp` gains a new CLI option, `-o` / `--open <path>`,
  parsed in `IncomingOptions`. When present (and `-a` is not), the app
  resolves `<path>` to a `ScriptContainer` using the exact same rules as
  `-a` today: case-insensitive exact match (trailing separators trimmed)
  against the configured containers first; on zero matches, walk up from
  `<path>` for a git worktree and retry the match against the re-rooted
  main-checkout candidate path.
  - **Zero matches** (not a worktree, or worktree-resolved but still
    unmatched): the same "not found" dialog `-a` shows today, including the
    extended worktree diagnostics (worktree root, resolved main checkout
    root, candidate path searched) when a worktree was detected but nothing
    matched.
  - **One match**: proceed directly with that container.
  - **More than one match** (e.g. SyndeoBroker and SyndeoWaste both
    resolving to the same path): the same picker dialog used by `-a` is
    shown, listing every match; picking one proceeds with it, cancelling
    shows no further dialog.
- Once a container is resolved, `-o` navigates the main window straight to
  the **Database Scripts page** (`DatabaseScriptsViewModel`) for it — the
  same page reached today by clicking a database in the list and choosing
  "Open". If the resolution came from the worktree fallback, the container
  used is a transient, in-memory clone (same as `-a`): same `DatabaseName`
  and `CustomServerConnectionParameters`, `ScriptContainerPath` pointed at
  the original worktree path, `ContainerUid` copied from the configured
  container it was matched from (used later for sibling lookup, see below).
  Nothing is written to the config file.
- `-c` / `--clipboard` has no effect when combined with `-o` (it only
  applies to `-a`'s new-script content).
- **`-a` and `-o` together:** `-a` wins; `-o` is silently ignored. This
  matches how DiffNinja and any future caller would invoke the tool — never
  both at once in practice, but `-a` taking priority means a stray `-o` in a
  saved shortcut can never block the more disruptive add-script flow.

### Worktree visibility on the Database Scripts page

- When `DatabaseScriptsViewModel` is opened against a transient worktree
  container (from `-o`, or indirectly once `MainViewModel` builds one), the
  page shows the same warning-styled banner already used on the Add New
  Script dialog: "git worktree copy: `<worktree folder name>`", with the
  full container path as its tooltip. A normal configured container shows
  no banner, unchanged from today.
- **Add New Script**, when launched from that page's own button, carries the
  worktree name through, so the dialog it opens shows the worktree banner
  and the "(worktree: `<name>`)" title suffix exactly as `-a` produces
  today — the page's button and the `-a` CLI path converge on the same
  dialog state.
- **Apply Scripts**, when launched from that page's button, gets the
  worktree name too: its window title is suffixed "(worktree: `<name>`)".
  A normal configured container's Apply Scripts title is unchanged.

### Apply to sibling databases

- The Apply Scripts dialog (`ApplyScriptsViewModel`), regardless of how it
  was opened — Commit and Apply from the Add New Script dialog, the
  Database Scripts page's Apply Scripts button, or indirectly via `-o` then
  Apply Scripts — looks up **sibling containers**: other configured
  `ScriptContainer`s that resolve to the same script folder as the one just
  applied, excluding the one just used.
  - For a normal (non-worktree) container, a sibling is any other
    configured container whose `ScriptContainerPath` matches (same
    case-insensitive, trimmed comparison used everywhere else in this app).
  - For a transient worktree container, siblings are found by re-running
    the worktree candidate-path resolution against the container's
    (worktree) `ScriptContainerPath` and matching configured containers
    against that candidate path — the same lookup that found the original
    container, minus the one already in use (matched by `ContainerUid`,
    which the transient clone carries from its source container).
- Once a script run **succeeds**, the dialog shows one button per sibling,
  labeled with the sibling's database name and server (matching the
  existing `ServerConnectionParameters.ToString()` format, e.g.
  "SyndeoWaste — (local) (Integrated Security)"), falling back to the
  configured default server when the sibling has no
  `CustomServerConnectionParameters` — the same fallback
  `GetDatabaseConnectionParameters()` already applies for the main
  connection. Siblings are looked up fresh at success time and are **not**
  pre-checked for outstanding scripts — every sibling gets a button
  regardless of whether it turns out to be already up to date.
- Clicking a sibling's button re-targets the same dialog at that database
  (`DatabaseName`, `CustomServerConnectionParameters`, `ContainerUid` swap
  to the sibling's; `ScriptContainerPath` is unchanged, since that's what
  makes them siblings), resets the processing/success state, and reloads
  the outstanding-scripts list for the new target — the user reviews and
  clicks Apply again, same as any other Apply Scripts session.
- A database is removed from the sibling button list once it has been
  successfully applied to during this dialog's lifetime (tracked by
  `ContainerUid`, including the one the dialog was originally opened for),
  so switching from Broker to Waste and back never re-offers Broker.
- If the apply **fails**, no sibling buttons are shown — the existing
  failure UI (error message, retry via re-running Apply) is unchanged.

## Out of scope

- Checking each sibling's outstanding-script count before showing its
  button — buttons always appear; an already-up-to-date sibling just shows
  an empty list after switching to it.
- Any change to `ScriptScripter.Command` or `ScriptScripter.Container.Command`
  — both take `-s`/`-d` explicitly today and never consult the configured
  container list; this spec is `ScriptScripter.DesktopApp` only.
- Single-instance enforcement, or any change to how the app is launched
  besides the new option.
- Persisting the transient worktree container, or exposing it anywhere
  outside the one page/dialog it was opened for (no `DatabaseListViewModel`
  entry, no `FileSystemWatcher`) — same restriction as spec 001.
- Cleaning up orphaned `AppliedRevision` rows from an abandoned worktree
  branch — accepted the same way spec 001 accepted it.
- Any config or database schema change.
- Deduplicating configured containers that share a path — the sibling
  relationship assumes that duplication is legitimate (same scripts, two
  databases), same stance as spec 001.

## Data and schema

None. No changes to `[ScriptScripter].[AppliedRevision]` or the JSON config
file schema.

## Seams

- **New: `ScriptScripter.Processor/Services/Contracts/IContainerResolverService.cs`
  + `ScriptScripter.Processor/Services/ContainerResolverService.cs`.**
  Consolidates the match/worktree-fallback logic that today lives as
  `MainViewModel.ShowAddNewScriptForContainer` /
  `ResolveWorktreeScriptContainer` / `PathsMatch` / `TrimTrailingSeparators`,
  so `-a`, the new `-o`, and the sibling lookup in `ApplyScriptsViewModel`
  share one implementation instead of `-o` duplicating it a second time in
  the ViewModel. Constructed with `Data.Contracts.IScriptContainerRepository`
  and `Services.Contracts.IWorktreeResolverService` (both already registered
  in `Processor.Ninjector`). Exposes:
  - `Dto.ContainerResolutionResult ResolveForPath(string path)` — returns
    the exact matches (0/1/many) or, on zero exact matches, re-runs the
    match against the worktree-resolved candidate path, carrying through
    `IsWorktree`, `WorktreeName`, `WorktreeRoot`, `MainCheckoutRoot`,
    `CandidatePath` for the not-found dialog's diagnostics — the same
    fields `MainViewModel` reads today from `WorktreeResolutionResult`.
  - `Models.ScriptContainer BuildTransientWorktreeContainer(Models.ScriptContainer matchedContainer, string originalPath)`
    — same shape as `MainViewModel`'s current in-memory clone, with
    `ContainerUid` now also copied from `matchedContainer` (currently
    omitted; needed so sibling lookup can exclude "the container already in
    use" uniformly for both normal and worktree containers).
  - `IEnumerable<Models.ScriptContainer> GetSiblings(Models.ScriptContainer container)`
    — direct-path match first (excluding `container.ContainerUid`); if
    empty, treats `container.ScriptContainerPath` as a possible worktree
    path and matches against the resolved candidate path instead.
  - Registered in `Processor.Ninjector.Load()`.
- **New: `ScriptScripter.Processor/Dto/ContainerResolutionResult.cs`** — plain
  DTO per the `Dto/` convention (result shape, not persisted state), fields
  as described above plus `List<Models.ScriptContainer> Matches`.
- **`ScriptScripter.DesktopApp/IncomingOptions.cs`** — add
  `[Option('o', "open", ...)] public string OpenContainerPath { get; set; }`.
- **`ScriptScripter.DesktopApp/App.xaml.cs`, `InitFromInputParams`** — parse
  the new option; if `AddScriptContainerPath` is set, behave exactly as
  today (ignore `OpenContainerPath`); else if `OpenContainerPath` is set,
  call a new `vm.OpenDatabaseScriptsForContainer(openContainerPath)`.
- **`ScriptScripter.DesktopApp/ViewModels/MainViewModel.cs`** — inject the
  new `IContainerResolverService` (replacing direct use of
  `IWorktreeResolverService` and `IScriptContainerRepository` for this
  purpose, though both stay injected for whatever else already needs them
  — confirm at implementation time whether either becomes unused).
  Refactor `ShowAddNewScriptForContainer` to call
  `_containerResolverService.ResolveForPath` instead of its own matching
  logic, keeping the existing 0/1/many handling, picker, and not-found
  dialog. Add `OpenDatabaseScriptsForContainer(string path)` /
  `ShowDatabaseScriptsForContainer(string path)` mirroring
  `AddNewScriptForContainer` / `ShowAddNewScriptForContainer`'s structure
  (including the same deferred-dialog `Task.Delay` pattern... except this
  path navigates rather than opens a dialog, so no delay/dispatcher dance is
  needed beyond what `NavigateTo` already requires — confirm against
  `ReturnHome()`'s existing navigation call at implementation time), ending
  in `_navigator.NavigateTo<DatabaseScriptsViewModel>(vm => vm.Init(scriptContainer, worktreeName))`.
- **`ScriptScripter.DesktopApp/ViewModels/DatabaseScriptsViewModel.cs`** —
  `Init` gains an optional `string worktreeName = null` parameter; add
  bindable `IsWorktreeContainer` / `WorktreeName` properties (same shape as
  `ScriptViewModel`'s); set `ViewTitle` with the "(worktree: `<name>`)"
  suffix when present. `AddNewScript()` passes `worktreeName:
  this.WorktreeName` through to `ScriptViewModel.Init`. `ApplyScripts()`
  passes `worktreeName: this.WorktreeName` through to
  `ApplyScriptsViewModel.Init`.
- **`ScriptScripter.DesktopApp/Views/DatabaseScriptsView.xaml`** — add the
  same banner block `Views/ScriptView.xaml` already has (lines ~35-46:
  `WarningColorBrush`/`WarningDarkColorBrush`, bound to
  `IsWorktreeContainer`/`WorktreeName` via the existing `BoolToVis`
  converter).
- **`ScriptScripter.DesktopApp/ViewModels/ScriptViewModel.cs`,
  `CommitAndApply`** — passes `worktreeName: this.WorktreeName` through to
  `ApplyScriptsViewModel.Init` (currently calls `vm.Init(_scriptContainer)`
  with no worktree info).
- **`ScriptScripter.DesktopApp/ViewModels/ApplyScriptsViewModel.cs`** —
  - Inject `Processor.Services.Contracts.IContainerResolverService`.
  - `Init` gains an optional `string worktreeName = null`; sets `ViewTitle`
    with the title suffix when present.
  - After a successful `ApplyScriptsAsync` run, call
    `_containerResolverService.GetSiblings(_scriptContainer)`, filter out
    any already in an internal `HashSet<Guid> _appliedContainerUids`
    (seeded with `_scriptContainer.ContainerUid` on every success), and
    populate a new bindable `ObservableCollection<SiblingOption>` (or reuse
    `Models.ScriptContainer` directly with a converter for the display
    label — final shape at implementation time) that the view binds a
    button list to.
  - New `ApplySibling(Models.ScriptContainer sibling)` command: swaps
    `_scriptContainer.DatabaseName` / `CustomServerConnectionParameters` /
    `ContainerUid` to the sibling's, updates `DatabaseName` /`ViewTitle`,
    resets `ProcessingSucceeded`/`ProcessingFailed`/`StatusMessage`/
    `LineItems`, and calls `ReloadDataAsync()` to repopulate the outstanding
    scripts for the new target.
- **`ScriptScripter.DesktopApp/Views/ApplyScriptsView.xaml`** — add the
  sibling button list, visible only when `ProcessingSucceeded` is true and
  the sibling collection is non-empty.
- **No changes** to `ScriptFolderRepository`/`ScriptFileRepository`,
  `ScriptingService`, `RevisionRepository`, `DatabaseUpdater`, or the
  console CLIs — this is entirely a DesktopApp + one new Processor service
  change, same boundary spec 001 drew.

## Decisions and assumptions

- `-o` reuses `-a`'s exact-match → worktree-fallback → picker resolution
  rules verbatim, extracted into a shared Processor service — Tim's
  explicit answer, and it also removes the duplication `-o` would otherwise
  create in `MainViewModel`.
- `-o` opens the **Database Scripts page**, not the Apply Scripts dialog
  directly — Tim's explicit answer, so he lands somewhere he can also see
  status and reach Add New Script, not just a one-shot apply popup.
- `-a` wins when both `-a` and `-o` are passed; `-o` is silently ignored
  rather than a parse error — Tim's explicit answer.
- The worktree banner and title suffix extend to the Database Scripts page
  and anything opened from it (Add New Script, Apply Scripts) — Tim's
  explicit answer, for consistency with the existing Add New Script banner.
- The transient worktree container's `ContainerUid` is now copied from its
  backing configured container — **assumption**, needed purely so
  `GetSiblings` can exclude "the container already in use" the same way for
  both normal and worktree containers; `ContainerUid` was previously left
  at `Guid.Empty` for transient containers and is still never persisted.
- The sibling-apply feature lives in `ApplyScriptsViewModel` and fires on
  success regardless of entry point (Commit and Apply, Database Scripts
  page, or via `-o`) — Tim's explicit answer, since it's a natural
  extension of "you just applied one database sharing this folder."
- Siblings are always shown, without checking whether they have outstanding
  scripts first — Tim's explicit answer: no extra round-trip or
  unreachable-server handling needed before the buttons appear; an
  up-to-date sibling just shows an empty list once you switch to it.
- A sibling drops out of the list once successfully applied to in the same
  dialog session — **assumption** (not explicitly stated, but implied by
  "no bouncing back to Broker" in the resolved discussion) to avoid an
  Broker → Waste → Broker loop; tracked in-memory only, reset each time the
  dialog is opened fresh.
- Switching to a sibling mutates the same `ScriptContainer` instance in
  place (`DatabaseName`/`CustomServerConnectionParameters`/`ContainerUid`)
  rather than swapping in a new one — **assumption**, since
  `ScriptContainerPath` never changes between siblings by definition, this
  is simpler than rebuilding a transient clone each time and avoids
  re-deriving the worktree candidate path on every switch.
- No new CLI flag or behavior change for `ScriptScripter.Command` /
  `ScriptScripter.Container.Command` — out of scope per spec 001's same
  reasoning: both take `-s`/`-d` explicitly and never consult the
  configured container list.

## Slices

This is one coherent gate. The resolver-service extraction only pays for
itself once both call sites (`-o`'s new page navigation and the sibling
lookup) exist, and the sibling-apply feature is meaningless to verify
without an `-o`-reachable (or Commit-and-Apply-reachable) Apply Scripts
dialog to test it in — splitting further would mean building throwaway
scaffolding to demonstrate an intermediate state. One slice:

1. **`-o` navigates to Database Scripts with worktree support, and Apply
   Scripts offers sibling databases on success.** Includes: the new
   `IContainerResolverService` (extracted from `MainViewModel`'s existing
   logic, so `-a` keeps working unchanged), the `-o` CLI option and
   `MainViewModel` wiring, the worktree banner on `DatabaseScriptsView`, and
   the sibling-apply buttons in `ApplyScriptsViewModel`/`ApplyScriptsView`.
   Done when: the manual verification walkthrough below passes end-to-end,
   including the SyndeoBroker → SyndeoWaste sibling-apply case and the
   `-o` worktree case, and the existing `-a` manual walkthrough from spec
   001 still passes unchanged (no regression in the flow it refactors).

## Verification plan

**Automated:** Unit test `ContainerResolverService.GetSiblings` and
`ResolveForPath` against `MockFileSystem`-backed fakes, in
`ScriptScripter.ProcessorTests/Services/` (MSTest + FluentAssertions +
Moq `MockBehavior.Strict`, following `WorktreeResolverServiceTests.cs`'s
existing pattern for this area). Cases:
- `GetSiblings` with a normal container returns the other configured
  containers at the same path, excluding the one passed in.
- `GetSiblings` with a normal container that has no siblings returns empty.
- `GetSiblings` with a transient worktree container (its `ScriptContainerPath`
  is a worktree path, `ContainerUid` set to a backing container's) resolves
  the candidate path and returns the other configured containers matching
  it, excluding the backing container by `ContainerUid`.
- `ResolveForPath` with one exact match, several exact matches, zero exact
  matches falling through to a worktree match, and zero matches with no
  worktree detected — mirroring the cases `WorktreeResolverServiceTests`
  already covers for the lower-level resolver, but asserting on
  `ContainerResolutionResult`'s shape instead.

Not proposing tests for the `MainViewModel`/`DatabaseScriptsViewModel`/
`ApplyScriptsViewModel` changes — same reasoning as spec 001: the branching
there is plumbing over an already-tested resolver, and a
`ApplyScriptsViewModel` test would be mock-heavy assertions about which
command ran rather than real logic. Covered by manual verification instead.

**Manual:**
1. From the primary `e:\code\syndeo\database\scripts` checkout (or a
   worktree of it), run `ScriptScripter.DesktopApp.exe -o "<path>"`.
   Confirm the picker appears offering SyndeoBroker and SyndeoWaste, and
   picking SyndeoBroker opens the Database Scripts page titled/showing
   SyndeoBroker.
2. From a Syndeo git worktree, run `-a "<worktree path>" -clipboard` with a
   new script on the clipboard, pick SyndeoBroker in the picker, confirm
   the worktree banner shows on the Add New Script dialog, then Commit and
   Apply. Confirm the script applies successfully to SyndeoBroker and the
   Apply Scripts dialog now shows a "SyndeoWaste" button.
3. Click the SyndeoWaste button from step 2. Confirm the dialog re-targets
   to SyndeoWaste (title, database name update), reloads, and shows the
   same script as outstanding. Click Apply. Confirm it succeeds and query
   `[ScriptScripter].[AppliedRevision]` on both databases to confirm both
   now have the revision.
4. Confirm SyndeoBroker does **not** reappear as a sibling button after
   step 3 succeeds.
5. From the same worktree, run `-o "<worktree path>"`, pick SyndeoWaste.
   Confirm the Database Scripts page shows the worktree banner, and that
   its own Apply Scripts button opens a dialog titled with the worktree
   suffix.
6. Unhappy path: run `-o` with a path that matches no configured container
   and is not inside any worktree. Confirm the same "not found" dialog `-a`
   already shows.
7. Unhappy path: run `-o` with a path inside a worktree whose re-rooted
   candidate path doesn't match any configured container. Confirm the
   "not found" dialog's extended worktree diagnostics appear (worktree
   root, main checkout root, candidate path).
8. Unhappy path: apply scripts to a database with **no** siblings (a
   `ScriptContainer` whose path nothing else shares). Confirm no sibling
   buttons appear after success.
9. Unhappy path: cause the apply to **fail** (e.g. a bad script) on a
   database that does have a sibling. Confirm no sibling buttons appear.

**Regression watch:**
- `-a` alone, with a single exact match (the common case), still opens Add
  New Script directly with no picker — confirms the `ResolveForPath`
  extraction didn't change `MainViewModel`'s existing behavior.
- `-a` and `-o` passed together still behaves exactly like `-a` alone.
- Opening Database Scripts or Apply Scripts for a normal (non-worktree,
  non-sibling) configured container shows no banner and no title suffix —
  unchanged from today.
- `DatabaseListViewModel`'s container list is unaffected by any transient
  worktree container or in-place sibling mutation performed during an
  `-a`/`-o`/Apply Scripts session — no phantom entries, and the original
  configured containers' stored `ScriptContainerPath`/`DatabaseName`/
  `CustomServerConnectionParameters` are never modified (only the transient
  `ScriptContainer` instance the dialog holds is mutated when switching to
  a sibling).
