# Developer notes

Technical notes for people building, testing or changing the planner. The user guide is the
[README](../README.md); `AGENTS.md` has architecture and working conventions (also for AI coding
agents).

Desktop app (Avalonia / .NET 8 / MVVM) that imports eFootball player data (CSV, XLS, XLSX or ODS),
allocates progression points by **role (methodology)** using the game's **training categories**,
scores each build, and ranks, filters, shortlists and exports players, including a First 23 squad
builder.

## Requirements

- .NET 8 SDK
- Windows, Linux or macOS (Avalonia)

## Build, run and test

From the project folder (the one containing `eFootballProgressionPlanner.sln`):

```bash
dotnet build eFootballProgressionPlanner.sln -c Release
dotnet run --project eFootballProgressionPlanner.csproj
dotnet test eFootballProgressionPlanner.sln -c Release
```

On Windows, `Run Planner.bat` (repo root) builds in Release if needed and starts the app;
`Create Desktop Shortcut.bat` puts a shortcut to it on the desktop.

The full test suite takes about 9–12 minutes. `RoleSnapshotTests` (about 3 minutes) is the
behaviour guard: it allocates and scores every card of the invented test squad
(`Fixtures/players_invented.csv`, made by `python3 -I Tools/make_test_squad.py`; all test data is
fictional) under every role and compares the result with
`eFootballProgressionPlanner.Tests/Fixtures/role_snapshot.golden.txt`. After a
deliberate behaviour change, run it with `UPDATE_ROLE_SNAPSHOT=1` and review the golden diff
before committing. A few headless UI tests (`First23BoxBuildUiTests` and other `Category=TimingUi` tests) can
time out under full-suite load; rerun them on their own before treating a failure as real.

## Data folder resolution

The app looks for `Imports/` and `Exports/` by searching up from its own folder: the nearest folder
named `efp`, or else the folder holding `eFootballProgressionPlanner.sln` (a source checkout, whatever
the clone is called).
**Released builds** ship a `portable.txt` marker next to the exe;
when `AppContext.BaseDirectory` contains it, the exe's own folder is the data folder
(`CsvPlayerLoader.PortableRootFor` / `IsPortableBuild`, checked first in `AutoResolveEfpRoot`). The
source tree never contains the marker, so dev runs resolve as above. An explicit data folder
(Settings / `location.json`) still wins over both. Users can also pick the folder in **Settings → Data folder**. A
data folder that is itself an `Imports` folder resolves to its parent.

```
(data folder)/
├── Imports/       player files: CSV/XLS/XLSX/ODS (the newest is loaded on startup)
├── Exports/       rank exports, allocation logs, threat checks, debug/ dumps
├── Settings/      First 23 profiles and slots, manual levels, forced targets
└── PlannerData/   the app's own files (settings, user roles/body profiles, logs)
```

From a source checkout the data folder is the checkout itself (these four folders are git-ignored).

`Services/DataPaths.cs` owns the PlannerData paths. The only file kept elsewhere is the pointer
`%APPDATA%\eFootballProgressionPlanner\location.json` (`{ "DataFolder": … }`), because the app needs
the data folder before it can find `settings.json`. Changing the data folder in Settings updates it
and copies `settings.json`, `roles.user.json` and `body_profiles.user.json` into the new folder's
`PlannerData`. First run of the PlannerData version copies settings, custom roles and logs from the
old locations (`%APPDATA%` / `%LOCALAPPDATA%\eFootballProgressionPlanner\`) and keeps
the originals as a backup; if `PlannerData` can't be created or written, the old locations are used.
Tests redirect every path via overrides + `TestDataFolder`.

`settings.json` is written deterministically and only when its content changed (quiet in git).
Parsing is lenient (trailing commas, comments, any-case names); out-of-range numbers are clamped on
load (`LogRetentionDays` 1–365, `ManagerBoost` 0–10, `StartupManagerBoost` 0–10); an unreadable file is copied to `settings.broken-<date-time>.json` before defaults are used
and a notice is shown. Broken `roles.user.json` / `body_profiles.user.json` are moved aside as
`<name>.bad-<date-time>`.

## Player files

`CsvPlayerLoader.Load` reads `.csv` directly; `.xls`/`.xlsx` (ExcelDataReader) and `.ods` (own reader,
`Services/SpreadsheetReader.cs`) are converted from their **first sheet** (row 1 = headers) to CSV
text and go through the same column mapping, so every format maps identically. Whole numbers are
written as plain digits, so a 15-digit `player_id` stored as a number never becomes `5.5E+13`.

`FindNewestPlayerFile` picks the newest file (by modified time) among `CsvPlayerLoader.ImportFileTypes`
(Settings → Data folder; default all four) and skips Excel/LibreOffice lock files (`~$…`,
`.~lock.…#`) and copies of the shipped template (any name starting with `Player template`).
Specs: `PlayerFileImportTests`, `PlayerFileTemplateTests`.

Excel and long player IDs: when Excel saves a **CSV** it writes each cell as displayed, so a 14–15
digit `player_id` in a narrow "General" column can be saved as `5.50714E+13` and lose digits for
good; XLSX/ODS keep the real value, and a **Text** column is safest (Excel keeps only 15 significant
digits in number cells).

### The template

`Templates/Player template.xlsx` and `Templates/Player template.csv` are generated by
`Templates/make_player_template.py` (needs `openpyxl`: `pip install openpyxl`, then
`python3 -I Templates/make_player_template.py`). The column list, fake sample cards, the "Columns"
documentation sheet and the "Read me" sheet all live in that script; regenerate and commit both
outputs after changing it. Both files are copied to the build output (`Templates/`), and the Welcome
panel copies the xlsx into Imports as `My players.xlsx` (`MainViewModel.CreatePlayerFileFromTemplate`).
`PlayerFileTemplateTests` checks both load, that `player_id` cells are text, and that every column
(and every field the planner reads) is documented.

### Card boosters

Optional single `booster` column (several names in one cell allowed, separated by `, ; / +` or
` & `), matched loosely against the 29 boosters in `BoosterService` / `info/boosters.csv`; unknown
names are logged. Base attributes in the file are never changed. Each booster adds
`BoosterService.BonusPerAttribute` (**+1**, owner-confirmed; earlier notes said +2) to its four
attributes in-match, **after** the manager boost and the 99 cap (so 99 → 100):
`ProgressionEngine.InMatchValue`. Allocation lowers the trained target for boosted attributes
(`TrainedTargetFor`); scoring uses in-match values.

Boosters tab (recommender): for the selected card and role, every eligible booster is re-planned
(`BoosterService.Replan` = full `Allocate` on the untrained card with that booster, same points and
manager boost), so freed training points go to other stats. Candidates replace the card's own
booster, which is ranked alongside them ("current"). Pairs: all are estimated with
`EvaluateBoostedFit`, then the top `PairsReplanned` (10) are re-planned and reordered. Results are
cached per player / role / manager boost / scoring model (`ClearCache` on role-registry change) and
computed off the UI thread (`RebuildBoosterRankings`). "Points freed" = `PointsToCloseFloors`
(Allocate with `stopAfterFloors`) without vs with. Specs: `BoosterTests`.

## Settings internals

Gear → **Settings…** (`SettingsWindow` + `ViewModels/SettingsViewModel.cs`); values live in
`Services/AppSettings.cs` and are applied by `MainViewModel.ApplyRuntimeSettings` or at startup
(data folder → `CsvPlayerLoader.DataFolder`, startup defaults).

## Accessibility

Guarded by `AccessibilityTests` (run with the rest of the suite):

- **Screen readers.** Every visible control a user can act on (main window with the sample players and
  a row selected, Settings, Role editor) must have a spoken name from Avalonia's UI Automation layer:
  not empty, and not a type name like "Avalonia.Controls.StackPanel" (what an icon-only button
  announces without a name). Text buttons are named by their text; everything else gets
  `AutomationProperties.Name` (inputs use their visible label, repeated rows bind it, e.g.
  "One level more of {0}"). `App.axaml` passes a `NumericUpDown`'s / `AutoCompleteBox`'s name to its
  inner text box. Add a name whenever you add an icon-only button or an input without a text label.
- **Keyboard.** Tab reaches the search box, the table and the Overview's controls (Calculate, the
  level buttons); the arrow keys select rows. Focus never gets stuck.
- **Contrast.** Theme text colours (`TextPrimary`, `TextMuted`, `TextFaint`, accent, info, red, green)
  are at least 4.5:1 (WCAG AA) on every background, and no `TextBlock` is dimmed below
  `Opacity="0.55"` (TextPrimary at 0.55 on the panel colour is 5.0:1; 0.5 would be 4.3:1).

**Not verified:** a real screen reader (Narrator/NVDA, VoiceOver, Orca) on each system, and how
visible the keyboard focus outline is in every control. The checks above use the same automation data
those readers use, but please report anything that doesn't read well in practice.

## Attribute rules

`Services/AttributeRules.cs`, saved as `AppSettings.AttributeRules`. Card-value rules (height, body,
weak foot/form, has-skill) run in `MatchesSearchFilters`; trained-attribute rules need the role, so
they run in `MatchesShortlistBuildFilters` and per grid row via `MatchesRoleAttributeRules(p, role,
result)` against `ProgressionResult.FinalAttributes` (trained values: no manager boost or booster).
Weak foot usage / accuracy, form and injury resistance use 1-based scales (usage 1 Almost Never ·
2 Rarely · 3 Occasionally · 4 Regularly; accuracy 1 Low · 2 Medium · 3 High · 4 Very High; form
1 Inconsistent · 2 Standard · 3 Unwavering; injury resistance 1 Low · 2 Medium · 3 High).

## How allocation works

- Points buy **category levels**, not single attributes. One level raises every attribute in
  the category by +1. Categories: Shooting, Passing, Dribbling, Dexterity, LBS, Aerial,
  Defending, GK1–GK3.
- Tier cost per level: `1 + floor(levelsGained / 4)`.
- Caps: soft cap 95 and hard cap 99 (in-match). With a manager boost of +N (it applies to stats
  of 83 and above), the trained caps drop by N.
- Card boosters (+1 per boosted attribute, added after the 99 cap) lower the trained target for
  those attributes by 1.
- Each role has floors in three bands, **S → A → B**. Allocation runs:
  1. **Effective floors**: role floors, adjusted by Super-Sub (−1 on every floor) and the
     skill and body-metric cuts defined for that role.
  2. **Profile stage**: close S floors first, then A, then B. The gate is strict floor
     closure; family % targets are for display and score only.
  3. **Residual**: spend leftovers on the role's residual sinks, up to the soft cap.
  4. **Polish**: any remaining points, up to the hard cap.
- **Forced targets** (opt-in) run after the floors are worked out and before the profile stage;
  see below. **Manual level locks** (Overview → Levels) are applied before the profile stage too and
  win over forced targets.
- The allocation log for each build records every step, including effective floors, band
  completion and each purchase.

### Forced targets

A forced target (`Domain/Roles/ForcedTarget.cs`: attribute + in-match target 40–100) says "raise
this attribute to N before anything else". Sources, in order of precedence:

1. **Manual level locks** for the card + role: forced targets are skipped and the log says
   `--- Forced targets (…) skipped: manual level locks are set for this card ---`.
2. **Card override**: `Services/ForcedTargetStore.cs`, `<data folder>/Settings/forced_targets.json`
   (`{version:1, entries:[{playerId, methodology, targets:[{attribute,target}]}]}`, lenient JSON,
   atomic write, an unreadable file is moved to `.bad-<date>` and reported at startup). An
   override *replaces* the role list; an empty list means "none for this card". `TryGet` returns
   null when there is no override.
3. **Role list**: `RoleDefinition.ForcedTargets` (omitted from JSON when null, so existing role
   files and the golden snapshot are unchanged). Edited in the Role editor; linted by `RoleLint`.

`ProgressionEngine.Allocate(…, forcedTargets)`: pass the card override (or null to use the role's
list). `ApplyForcedTargets` runs after the baseline clone and before `ApplyLockedLevels` /
`AllocateTowardProfile`. For each target in order it computes the trained target
(`TrainedTargetFor`, so the manager boost and boosters count, max 99), then buys the cheapest
category containing the attribute (`CategoryDisplayOrder`; jumping is in Aerial and GK1) level by
level, raising members up to **HardCap** (the user asked for it explicitly). It stops when the target
is met, the points run out, a non-stamina member of the category is at HardCap, or stamina reaches its
cap. Each target logs one line, e.g. `  speed: 76 → 92 in-match (LBS +13, 28 pts; pts left=40)` or
`(target 100: stopped: LBS has an attribute at HardCap; …)`. `ProgressionResult.ForcedTargetsSource`
is `"role"`, `"card"` or null (`UsedForcedTargets`).

UI: Overview `OverviewForcedTargets` box (`ViewModels/MainViewModel.ForcedTargets.cs`; saving
clears that card's allocation cache and re-plans it), the role-column **F** chip
(`PlayerRow.UsedForcedTargets`), and the Role editor `ForcedTargetsSection` (`ForcedTargetEditRow`).
`BoosterService.Replan` passes the card override, and its cache key includes the effective list.
The attribute pickers (Overview and all Role editor attribute combos) keep the internal keys
(`speed`, `ball_control`) as their items and show friendly names through
`Converters/AttributeDisplayNameConverter` (`AttributeRules.DisplayName`) in their `ItemTemplate`.
Specs: `ForcedTargetTests`, `ForcedTargetUiTests`.

## Roles

All built-in role data (floors, required and core skills, skill/body rules, sub flag, residual
sinks, stage targets) lives in `Data/roles.builtin.json`. Edit role data there; don't add role-name
checks to the engine. There are 84 built-in roles, 42 starters and their `-Sub` variants:

| Family | Roles (each also has a `-Sub` variant) |
|---|---|
| GK | GK |
| Defence | CB, LB-Def, RB-Def, LMF-Def, RMF-Def, DMF, DMF-Def, DMF-Pivot, DMF-Launch |
| Midfield | CMF, CMF-Pass |
| Attack | LB-Off, RB-Off, LMF-Drib, RMF-Drib, LMF-Pass, RMF-Pass, AMF, AMF-Pass, AMF-Drib, AMF-Speed, AMF-Touch, SS, SS-Touch, LWF-Cut, RWF-Cut, LWF-Touch, RWF-Touch, LWF-Drib, RWF-Drib, LWF-Pass, RWF-Pass, LWF-Inside, RWF-Inside, LWF-Cross, RWF-Cross, CF-Pace, CF-Touch, CF-Trgt, CF-Drib, CF-Bal |

Defenders and LWF/RWF-Inside are tuned for a Long Ball Counter team style
(`Docs/TEAM_PLAYSTYLES.md`). The five Touch roles (+Subs) and the six Drib roles (+Subs) set `ScoreWeakFootTouch`
(`ProgressionEngine.WeakFootTouchPenalty`). The Pass roles (AMF/CMF/LMF/RMF/LWF/RWF-Pass + Subs) set
`ScoreWeakFootPass` (`WeakFootPassPenalty`: `WeakFootPassShare` 0.5 × `WeakFootPassLoss` 15/11/7/3 off scored Low
Pass only). Through Passing gives no Low Pass relief in any role (2026-11-29, SOURCES_LEDGER K12); the old
`ThroughPassingPasser` opt-out is retired (`SkillRuleCatalog.Retired`), like `AerialFort`. Specs: `PassingRolesTests`. **Scored, not trained:** `RoleDefinition.RatedStats` lists attributes
that count in the score but are never trained for (not floors, not sinks). Curve: weight `CurveTierWeight["A"]`
in `GetCurveWeights`, value = `GameValue` point for point via the `RatedBand` pseudo-band in `ScoreDetailed`
(`IsRatedOnly`; a floor attribute keeps its band). Legacy: they share the 7% residual mass. Allocation never reads
them. The Drib roles rate `physical_contact` (2026-11-26). Editor: Advanced → "Scored, not trained". Specs:
`ScoringCurveTests` (`Scored_Not_Trained_*`), `LongBallCounterRolesTests` (`Drib_Roles_*`). User role overrides and custom roles: `PlannerData/roles.user.json`.

**Bulk target rules and the threshold check** (Role editor → Change targets across roles). A `TargetRule`
(`Domain/Roles/TargetRule.cs`: attribute, match Equals/Below/Above/Any against `From`, new value `To`,
optional band move, scope by families / explicit role names / starters only, `Enabled`) changes targets a
role already has; it never adds one. `RoleRegistry.SetTargetRules` applies the rules, in order, **after**
built-ins and user overrides are merged (`Store`), so they survive built-in updates. `GetWithoutRules`
returns the pre-rule definition: the role editor edits and saves that, so saving a role never freezes a
rule's value into `roles.user.json`; `RuleChangesFor` feeds the editor's "Bulk rules change this role's
targets" note and `ApplyRules` scores editor previews as the role will play. Rules persist in
`PlannerData/target_rules.json` (`Services/TargetRulesStore.cs`; loaded in `App` after user roles; a broken
file is moved aside; `CopySettingsTo` carries it to a new data folder). The threshold check reads
`Data/thresholds.builtin.json` (embedded; `Domain/Roles/GameThresholds.cs`): only thresholds
`Docs/SOURCES_LEDGER.md` has adopted, as in-match values. `Breakpoint` flags targets up to `ShortWindow`
below the value and, with `FlagAbove`, above it; `Step` flags only just-short targets; the nearest
threshold wins. The editor shows findings for the open role (`ThresholdNotes`, advice, not warnings) and
grouped for all roles in the panel (`ViewModels/BulkTargetsViewModel.cs`), where **Use** fills the form.
**Check impact on my cards** (`Services/RuleImpact.cs`) ranks the loaded cards by First 23 Fit in each
affected role before and after via registry previews, off the UI thread. Tests set
`TargetRulesStore.PathOverride` and clear rules afterwards. Specs: `TargetRuleTests`.

**First 23 editor role lists** (`MainViewModel.RefreshAutoBestRoleOptions`): every starter role except GK, built-in
and custom, grouped by position into DEF (Centre-backs, Full-backs, DMF), MID (Central, Wide) and ATT
(Central, Wing); archived roles go to an "Archived" section at the bottom of their box. Refreshed on role-registry
changes and archive/restore; ticks are kept. The original 17 roles start ticked, every other role unticked
(`AutoBestDefaultAllowed`). The box builder sorts roles by `RoleDefinition.Position` (`F23Position`; name prefix
only for unknown names), so custom roles fill their family. Bench padding still names roles (Cut-winger sub pad,
CF fill).

**Bench rules** (`First23SlotsStore.BenchRuleDto`, saved in each profile's `AutoBest.BenchRules`; null = never
saved → `DefaultBenchRules()`, the original fast-subs rule). `MainViewModel.ApplyBenchRules` runs after the XI and
bench are picked: per rule (in order) and role, the cards within `FitWindow` of the best Fit are sorted by the total of
`Stats` (in-match on the role's trained build, `InMatchStat`), and the highest fill the bench (`BestTo` "Sub") or
the XI ("Starter") first. A role in an earlier rule is skipped; one card per player is kept. Editor:
`BenchRuleViewModel`. Specs: `First23BenchRulesUiTests`.

### Body profiles

A role's body cut profile lowers some floors when the card's body measurements help (e.g. a CB with
jumping height ≥ 265 needs less Jumping); its body fit profile adds a First 23 Fit bonus for a
suitable frame. Built-in profiles live in `Data/body_profiles.builtin.json` (embedded) and reproduce
the original hard-coded rules exactly (guarded by `RoleSnapshotTests` and `BodyProfileTests`); user
overrides and new profiles live in `PlannerData/body_profiles.user.json`. Roles reference profiles by
name (old enum names/numbers still load); an unknown name is linted and treated as `None`.

### Positions

The planned replacement for picking roles: each position (GK, CB, LB, RB, DMF, LMF, RMF, CMF, AMF, SS,
LWF, RWF, CF) says what its players should be good at, in plain words and in ranked order, and the
planner turns that into targets. Design agreed with the owner on 30 Nov 2026; built in three steps.

- **Step 1 (done): data only.**
  - `Data/abilities.builtin.json`: plain-language abilities (e.g. "Reads the play"). Each trains one
    attribute, lists its related skills and the lines (GK / DEF / MID / ATT) that offer it. Levels name
    a target value (Elite 95, Very strong 90, Strong 88, Good 85, Fair below).
  - `Data/positions.builtin.json`: each position's builds (up to 3). A build has up to 3 ranks of
    picks (1st, 2nd, 3rd → S, A, B; several picks in a rank are joint), the skills it looks for, body
    bonus / allowance profiles, playstyle and weak-foot preferences, and a Bench tab (same as the
    starter with `Changes`, or its own `Ranks`; `PreferSuperSub` puts Super-Sub first and keeps four
    skills). `Preset` names the role whose engine settings the build uses (band weights, spare-point
    sinks, skill rules, core skills). RB, RMF and RWF use `SameAs` (the "same both sides" tick).
  - `Domain/Roles/PositionSetups.cs`: loader, validation (plain-English errors) and
    `PositionSetups.Generate`, which turns each build into a starter and sub `RoleDefinition`.
    `AlsoWants` lists a build's skills that no picked ability brings.
  - Every built-in build echoes today's role byte for byte (`PositionSetupTests`); the engine still
    reads `Data/roles.builtin.json`.
- **Step 2 (done, then merged into the Roles window on 30 Nov 2026).** There is no separate Positions
  screen: the Role editor became the **Roles window** (`RoleEditorWindow`, `RoleEditorViewModel`).
  - The list folds by position (heading rows `RoleListItem.IsHeader` with "n of m in squad"; only the open
    role's position starts unfolded; `ToggleGroup`, `ToggleSubs`, `RevealRole`; the filter unfolds every
    match), each starter followed by its subs behind a ▸ (subs are edited like any role;
    **Copy from starter** fills a sub from its starter). Short role names are the only names: build names
    ("Screen") were removed from `positions.builtin.json` and the layout (`LayoutBuild.Name` = role).
  - **Squad** tick per starter (`RoleListItem.IsSquad`) = the role is one of its position's builds in
    `positions.user.json`; `Squad.SetSquad` keeps 0–3 per position and refuses with a reason otherwise.
  - **Priority and At most**: list order in the layout is the priority (`Squad.PriorityOf`, `Squad.Move`;
    the list badge is `RoleListItem.SquadRank`); `LayoutBuild.MaxInXi` (null = no limit, `Squad.SetMax`)
    caps a role in the XI. Both are refused on a copying right-hand side and mirrored from the left.
  - **Same as LB / LMF / LWF** on right-hand roles (`Squad.SetCopy`): pairs squad roles by name
    (LB-Def → RB-Def; `Squad.RightNameFor`, `Overlap` → `RB-Overlap`), makes a missing partner from the
    left role and its sub (`EnsurePartner`), copies starter and sub via `FromRoles` / `BuildRoles`, and re-copies whenever a
    left-hand role is saved (`Squad.CopyMirrorsOf`); a copied role shows an error instead of saving.
  - **Show as: Plain words | Attributes** (`RoleEditorViewModel.ShowAs`, remembered as
    `AppSettings.RolesShowAs`): both views render the same `FloorRow`s, which carry `Ability`, `Level`,
    `AttributesText` and `SkillsText`, so the views can't drift apart.
  - Specs: `RolesWindowUiTests`; the domain (`PositionsApply`, `FromRoles`) keeps `PositionsApplyTests`.
- **Step 3 (done): First 23 uses positions.** First 23 editor → **Pick from my squad roles**
  (`MainViewModel.AutoBestUsePositions`, saved per profile as `AutoBestConfigDto.UsePositions`; null = on).
  - On: the box lists are the squad roles (`PositionBuildRoles`, shown by role name). In both modes the
    keeper and centre-backs come from the allowed GK / CB-position roles (every-role mode: every GK role,
    and the CB roles ticked Allow), never from role names.
  - No role names in the First 23 builder: shapes, diagnostics, the bench (`BuildAutoBestSubRoles`), the
    pitch grid (`BuildAutoBestFormationSnapshot`) and `DefaultSubFor` all go by `RoleDefinition.Position`
    (`F23Position`). Spec: `First23NoRoleNamesTests`. Name lists that remain are starting defaults only
    (`AutoBestDefaultAllowed`, the shipped Fast subs rule, the legacy fixed-slot `First23Slots`); a
    missing role is skipped.
  - Priority order: each position's roles must equal `Squad.Fill(order, seats)` (down the list, skipping
    roles at `MaxInXi`, round again; null when the limits leave too few seats, which
    `DiagnoseAutoBestShape` reports). DMF-Def, DMF-Launch: 1 seat = DMF-Def, 3 seats = Def, Launch, Def.
    The bench pad pool is sorted by the same priority. A wing group of 1 can be either side.
  - Subs come from the starters via `SubVariantOf`; the bench keeps one keeper (the starting keeper's
    sub, else any GK sub) and at least one winger sub.
  - Each mode keeps its own ticks (`_autoBestOptionCache`); positions-mode ticks are saved as
    `AutoBestConfigDto.Positions` (`NotAllowedRoles`, so new builds start allowed; `ForcedXiRoles`;
    `FillRoles`, null = CF builds). Every-role mode is unchanged.
  - Bench rules still name roles; the default Fast subs rule names roles that may not be builds.
  - Specs: `First23PositionsShapeTests`, `First23PositionsUiTests`; every-role tests turn the switch off.

## Scores

- **After**: score of the trained build. The scoring model is **Curve** (default) or Legacy,
  chosen with the toolbar "Score" switch (`Docs/SCORING_CURVE_PROTOTYPE.md`).
- **AllSk**: After, assuming the role's required skills are owned.
- **Fit / FitSk**: role fit, combining band completion, body-metric bonus and After. Can exceed
  100.
- Height doesn't change After; it only affects Fit through the body bonus.
- The exported score breakdown satisfies
  `Score_Base + Score_FrameModifier + Score_SkillBonus + Synergy_* + Score_PlaystyleBonus ≈ Score_TotalFinal`
  (to within rounding). `Score_Penalties` and `Score_DiminishingDeduction` are diagnostics that
  are already included in `Score_Base`, so don't add them again.

## Project layout

```
Data/            roles.builtin.json, body_profiles.builtin.json, abilities.builtin.json,
                 positions.builtin.json (embedded)
Domain/Roles/    RoleRegistry, RoleDefinition, SkillRuleCatalog, BodyProfiles, RoleLint, PositionSetups
Models/          Player, ProgressionResult, ScoreBreakdown, skill panel/recommendation models
Services/        ProgressionEngine (allocation + scoring), CsvPlayerLoader, SpreadsheetReader,
                 BoosterService, AttributeRules, ThreatCheck, AppSettings,
                 DataPaths, First23SlotsStore, UserRolesStore, BodyProfilesStore, …
ViewModels/      MainViewModel (filters, grid, shortlist, First 23, export, Welcome panel),
                 RoleEditorViewModel, BodyProfileEditorViewModel, SettingsViewModel
MainWindow.axaml / RoleEditorWindow.axaml / SettingsWindow.axaml   UI
Templates/       blank player file (xlsx + csv) and its generator script
Docs/            rules reference, game-knowledge decisions, design notes
eFootballProgressionPlanner.Tests/          xUnit + Avalonia headless UI tests
```

## Further reading

- `AGENTS.md`: architecture and working conventions (also for AI coding agents).
- `Docs/HOW_IT_WORKS.md`: the plain-English explanation for players (keep it in step when rules,
  targets or scoring change).
- `Docs/PROGRESSION_RULES_REFERENCE.md`: verified rules and known issues.
- `Docs/GAME_KNOWLEDGE_VALIDATION.md` §7: tested skill effects and thresholds (specs in
  `GameKnowledgeRulesTests`).
- `Docs/SOURCES_LEDGER.md`: where the game rules come from, and open questions.
- `Docs/PROGRESSION_RULES_GENERATED.md`: generated rule tables
  (`dotnet fsi Docs/tools/dump_rules.fsx`).

## README screenshots

The pictures in the README (`Docs/images/*.png`) are made from **fictional** cards only; never use
real player data or anything taken from the game for them. To regenerate them after a UI change:

1. `python3 -I Tools/make_screenshot_data.py` rebuilds `Docs/screenshots-data/sample_players.csv`
   (about 60 invented cards, ids `9100…`, fixed seed, standard library only). Only needed if the
   template columns change.
2. Capture the raw frames with the opt-in headless test (it does nothing unless
   `README_SCREENSHOTS=1`; optional features off, all paths redirected to a temp folder):

   ```bash
   README_SCREENSHOTS=1 README_SCREENSHOTS_OUT=/tmp/readme_shots dotnet test eFootballProgressionPlanner.Tests -c Release --filter "FullyQualifiedName~ReadmeScreenshots"
   ```

3. `python3 Tools/crop_readme_screenshots.py /tmp/readme_shots` (needs Pillow) crops each frame and
   saves a 256-colour PNG into `Docs/images/` (about 0.3 MB in total; keep it well under 4 MB).
   Crop boxes are in the script; adjust them if a layout moves. The Settings crop shows only the file
   types and Startup defaults, so no machine paths appear.

`ReadmeScreenshots.cs` is tagged `Category=TimingUi`, so CI skips it, and it returns at once in a
normal test run. The CI badge at the top of the README points at
`SommelieYah/player-point-allocation-assistant/actions/workflows/ci.yml`; change that URL if the project moves to another
repository.

## Releasing

- **Version:** bump `<Version>` (and `AssemblyVersion`/`FileVersion`/`InformationalVersion`) in
  `eFootballProgressionPlanner.csproj`. `AppInfo.Version` shows it in the title bar, the gear menu
  and crash logs ("(dev)" when not running from a release).
- **Build a download locally:** double-click `Publish Release.bat` (repo root), or run
  `pwsh -File Tools/publish-release.ps1` (Windows PowerShell 5.1 or PowerShell 7). Options:
  `-Runtime linux-x64 | osx-arm64 | osx-x64`, `-NoZip` (stage only), `-ReadyToRun` (faster start,
  about +11 MB; off by default), `-OutDir <folder>`. Windows downloads are `.zip`; Mac and Linux
  downloads are `.tar.gz` and must be built on Mac/Linux, so the app keeps its executable permission
  (and on a Mac the SDK ad-hoc signs it, which Apple silicon requires). Each download gets a `.sha256`
  file. Output: `dist/ProgressionPlanner-<version>-<runtime>.zip|.tar.gz` (about 39 MB) containing `ProgressionPlanner/` with the single-file self-contained exe (native
  libraries embedded and self-extracted at runtime, trimming off for Avalonia), `Templates/`,
  `README.md` with its screenshots in `Docs/images/` (so the guide's pictures show offline),
  `Docs/HOW_IT_WORKS.md` with the two pages it cites (`SOURCES_LEDGER.md`, `TEAM_PLAYSTYLES.md`),
  `HOW TO START.txt`, `Imports/`, `LICENSE.txt` and the `portable.txt` marker. `Templates/` includes `Sample players.csv`, the invented squad
  behind the Welcome screen's **Try it with sample players** (same file as the test fixture).
- **Publish on GitHub:** commit the version bump, then push a tag `vX.Y.Z` matching it
  (`git tag v1.0.0`, `git push origin v1.0.0`). `.github/workflows/release.yml` (repo root) checks
  the tag matches `<Version>`, builds, runs the full test suite (one automatic retry for the
  timing-sensitive UI tests) on Windows, then runs the same publish script for every download:
  Windows on Windows, Linux on Ubuntu and both Macs on a macOS runner. A final job collects them,
  writes release notes (one row per computer, first-run help, SHA-256 checksums) and creates the
  GitHub Release. "Run workflow" on the Actions tab builds every download as artifacts without a
  release.
  `.github/workflows/ci.yml` builds and tests on every push/PR that touches the app.

## Release checklist

1. Build Release and run the full test suite (all green, including `RoleSnapshotTests`).
2. Load a player file → **Build All Shortlists**.
3. Export allocation logs and spot-check a few players: effective floors, profile stages
   S → A → B, the "Stage gate: strict floor closure" line, and band summaries.
4. Confirm shortlists include **DMF-Def** / **DMF-Launch**.
5. Rank exports include the score breakdown and profile % columns.
6. Window/taskbar icon: `Assets/app.ico`.
7. `Templates/` is in the build output and the Welcome panel's "Create my player file" works.
