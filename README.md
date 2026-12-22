# eFootball Progression Planner


**Stop guessing where your progression points should go.** For every card in your collection and
every role it can play, the planner works out a training plan, scores the result, and helps you pick
the best cards for each role and a full First 23 squad.

You fill in one spreadsheet with your cards. The planner tries every card in every role it can play,
spends its points the way a careful player would, and shows you the answer in a sortable table, with
the training plan for each card one click away.

> [!NOTE]
> **Unofficial, fan-made tool.** Not affiliated with, endorsed by or connected to Konami.
> eFootball is a trademark of Konami. The planner contains no game data: **you supply your own
> player data** in a spreadsheet. All players in the screenshots below are made up.

> [!IMPORTANT]
> **A personal hobby project.** This is just me having a go at a tool I wanted for my own squad,
> shared in case it's useful to someone else. It's tested, but mostly on one Windows PC and one
> collection, so **it may not work for you**, and its role targets are my opinions, not facts. Use it
> at your own risk, keep a copy of your player file, and feel free to open an issue if something's
> wrong. I'll reply and fix things when I have time.

![The main window: a role ranking on the left, the selected card's training plan on the right](Docs/images/main-window.png)

## Features

- **A training plan for every card in every role**: points buy category levels, using the game's
  costs and caps, aiming at the targets that matter for that role.
- **84 ready-made roles** (42 roles plus a Super-Sub version of each), from CB and DMF-Launch to
  LWF-Cut and CF-Pace. Change any of them, or make your own, in the Roles window.
- **Scores you can sort by**: how good the card is after training (**After**), with all the role's
  skills (**AllSk**), and how well it suits the role overall (**Fit / FitSk**).
- **Shortlists and a First 23 builder** that picks a full squad in the shape you choose, from the roles
  you tick **Squad**, in your priority order (with "at most N in the XI" limits).
- **Manager boost and card boosters** are counted, so the planner never trains what they already give.
- **Boosters tab** ranks which booster would help a card most in a role.
- **Forced targets**: "get Speed to 92 first, then plan as usual", for a role or a single card.
- **Filters and attribute rules** such as `Speed ≥ 88` or `Height ≤ 180`.
- **Exports**: rankings, the current view, allocation logs and a defensive threat check.
- **Display settings**: text size, row height and font, with a live preview; columns fit their content.
- **Private and offline**: reads your file, writes only to its own folders, no internet needed.

## Contents

- [Getting started](#getting-started)
- [How it works](#how-it-works)
- [Using the planner](#using-the-planner)
- [Your player file](#your-player-file)
- [Settings and where files live](#settings-and-where-files-live)
- [Customising roles and body profiles](#customising-roles-and-body-profiles)
- [Troubleshooting](#troubleshooting)
- [FAQ](#faq)
- [Contributing](#contributing)
- [Credits and licence](#credits-and-licence)

Technical and developer notes: [Docs/DEVELOPERS.md](Docs/DEVELOPERS.md).

---

## Getting started

### Download and build it yourself

The planner comes as source code: you download its files and your computer builds the app from them.
You don't need to know any programming, and it takes about ten minutes the first time. It runs on
**Windows 10 or 11** and on **Linux (x64)**. Macs aren't supported at the moment.

#### On Windows

1. **Install .NET 8.** Open the [.NET 8 download page](https://dotnet.microsoft.com/download/dotnet/8.0)
   and, under **SDK** (not *Runtime*), choose the **x64** installer for Windows. Run it and follow the
   steps. It's free, it comes from Microsoft, and it installs alongside any other .NET you already have.
2. **Download the planner.** On this repository's main page, select the green **Code** button, then
   **Download ZIP**.
3. **Unblock the zip**, so Windows lets its start-up files run: right-click the downloaded zip, choose
   **Properties**, tick **Unblock** at the bottom, then **OK**. If there's no Unblock box, skip this step.
4. **Extract it.** Right-click the zip, choose **Extract All…**, pick a folder of its own (for example
   `Documents\ProgressionPlanner`) and select **Extract**.
5. **Start the planner.** Open the extracted folder (the one containing **Run Planner.bat**) and
   double-click **Run Planner.bat**. A black window shows the build: a minute or two the first time,
   a few seconds after that. Then the planner opens.
   If a blue *"Windows protected your PC"* box appears, select **More info**, then **Run anyway**. The
   files aren't code-signed (signing costs a yearly fee that a free fan project doesn't pay); it
   doesn't mean a virus was found.
6. **Optional:** double-click **Create Desktop Shortcut.bat** once to put a planner shortcut on your
   desktop.

#### On Linux (x64)

1. **Install the .NET 8 SDK.** Microsoft's guide,
   [Install .NET on Linux](https://learn.microsoft.com/dotnet/core/install/linux), gives the command
   for each distribution. Install the **SDK** (`dotnet-sdk-8.0`), not just the runtime.
2. **Download the planner:** select the green **Code** button, then **Download ZIP**, and unzip it into
   a folder of its own. (Or `git clone` this repository.)
3. **Start it:** open a terminal in that folder (the one containing `eFootballProgressionPlanner.sln`)
   and run:

   ```bash
   dotnet run -c Release
   ```

   The first build takes a minute or two. The planner needs a desktop session (X11, or Wayland with
   XWayland); if it won't start, install `libice6 libsm6 libfontconfig1`.

#### Your files, and updating

The planner keeps everything in the folder you extracted: `Imports`, `Exports`, `Settings` and
`PlannerData` sit next to **Run Planner.bat**. To back it up, copy the whole folder. To update, download
the ZIP again, extract it to a new folder, and copy your `Imports`, `Settings` and `PlannerData`
folders from the old folder into the new one. The version number is shown in the title bar and at the
bottom of the gear menu (⚙).

**Want a standalone copy?** On Windows, double-click **Publish Release.bat**. It builds a
ready-to-run `ProgressionPlanner.exe` (no .NET needed to run it) and puts it in a zip in the `dist`
folder. Unzip that anywhere, even on a USB stick: it keeps its files in its own folder.

### First run

With no player file yet, the planner opens on a **Welcome** screen:

![The Welcome screen with buttons to create, open or load a player file](Docs/images/welcome-panel.png)

**Want to look around first?** Click **Try it with sample players**. It loads a squad of 177 invented
players so you can explore every view, click rows to see their training plans and build a First 23,
without typing anything. A blue banner reminds you they aren't your cards. **Close samples** (or
restarting the planner) takes you back here, and nothing about them is kept as your own file.

When you're ready for your own cards:

1. Click **Create my player file from the template**. It puts a copy called `My players.xlsx` in
   your **Imports** folder and opens it.
2. Fill it in: one row per card (see [Your player file](#your-player-file)), then save and close it.
3. Click **Reload**. From then on the planner opens the newest player file in Imports by itself.

**Getting started** in the gear menu (⚙) shows these steps again at any time.

**Not sure what a role is?** Hover any role in the list on the left (CB, LWF-Cut, CF-Trgt…) for a
one-line description, and hover a column header (After, Fit, Δ#1…) to see what that number means.

---

## How it works

```mermaid
flowchart LR
    A["Your player file<br/>(xlsx · ods · xls · csv)"] --> B["Load cards<br/>base stats, positions,<br/>skills, booster"]
    B --> C["Every card ×<br/>every role it can play"]
    C --> D["Plan the training<br/>forced targets → S → A → B<br/>→ leftovers"]
    D --> E["Score the build<br/>After · AllSk · Fit · FitSk"]
    E --> F["Rank, filter,<br/>shortlist, First 23"]
    F --> G["Exports<br/>rankings · logs · checks"]
```

### Points buy category levels, not single stats

In eFootball you don't train one attribute at a time. You buy levels in a **training category**, and
each level adds +1 to every attribute in it. The planner works the same way:

| Category | Attributes it raises |
|---|---|
| Shooting | Finishing, Set Piece Taking, Curl |
| Passing | Low Pass, Lofted Pass |
| Dribbling | Ball Control, Dribbling, Tight Possession |
| Dexterity | Acceleration, Balance, Offensive Awareness |
| Lower Body Strength (LBS) | Speed, Kicking Power, Stamina |
| Aerial | Heading, Physical Contact, Jumping |
| Defending | Tackling, Aggression, Defensive Awareness, Defensive Engagement |
| GK1 / GK2 / GK3 | Goalkeeping attributes (GK1 also raises Jumping) |

Levels get dearer the more you buy in the same category: the first four cost 1 point each, the next
four 2 each, then 3 each, and so on. So 13 levels of Shooting cost 4×1 + 4×2 + 4×3 + 1×4 = **28
points**. That's why spreading points well matters.

The planner also respects the game's caps (it stops spending normally at **95** and never goes past
**99** in matches) and two things that raise a stat for free:

- **Manager boost**: your manager adds +N to every stat that is already **83 or above**. The planner
  counts it, so it trains less where the boost gets a stat to its target anyway.
- **Card boosters**: +1 to each of the booster's attributes in matches, even above 99. The planner
  adds it on top and doesn't train what the booster already gives.

### Every role has targets in three bands

A role (for example **LWF-Cut**, a winger who cuts inside) says which attributes matter and how
high they should be, in three bands: **S** (the core of the role), **A** (key stats) and **B**
(useful extras). The planner then spends a card's points in this order:

1. **Work out the real targets** for this card: a Super-Sub role lowers every target by 1, and some
   skills or a suitable physique make certain targets cheaper.
2. **Forced targets** (only if you set any): get those stats to their numbers first.
3. **Close the S targets, then A, then B**, buying category levels until each target is reached.
4. **Leftovers** go into the attributes the role likes most, up to the soft cap of 95.
5. **Polish**: anything still left is spread out, up to 99.

The allocation log (Export menu) records every step for every card, if you want to see exactly why.

### The scores

- **After**: how good the card is in this role once its points are spent.
- **AllSk**: the same, if the card had all the skills the role wants.
- **Fit / FitSk**: how well the card suits the role overall: targets met, physique and After. Fit can
  go above 100.

### A worked example (made-up card)

*Riley Example* is a winger with **Speed 84** and 40 progression points. Your manager gives **+3**.
You want Speed **92 in matches** before anything else, so you add a forced target *Speed 92*.

- Speed is in **Lower Body Strength**. Because of the manager boost (it applies once a stat is 83 or
  above), Speed only needs to reach **89** in training to show 92 in matches.
- That's 5 LBS levels: four at 1 point plus one at 2 = **6 points**. Speed goes 84 → 89 (92 in
  matches). Kicking Power and Stamina go up by 5 too, because they're in the same category.
- The other **34 points** go to the winger plan: S targets first, then A, then B, then leftovers.

The screenshot at the top shows a plan for another made-up card: 64 points split into Shooting 13,
Dribbling 13, Dexterity 4 and LBS 4 (28 + 28 + 4 + 4 = 64), with the forced target *Speed 92*
listed in the Overview (already met by the card's base Speed) and an **F** next to the role in the
table.

**Want the reasoning?** [How the planner thinks](Docs/HOW_IT_WORKS.md) explains every step in plain
English: why categories cost what they do, how targets are adjusted for skills and physique, how the
scores are worked out, and where each number comes from (and how sure we are of it).

Internals (exact formulas, file formats, tests): [Docs/DEVELOPERS.md](Docs/DEVELOPERS.md).

---

## Using the planner

### Views and the table

**Views (left side):** pick a role (e.g. CB, LWF-Cut, CF-Pace) to see every card's best build for it,
ranked. **All** shows every card in every role it can play; **Shortlist** the best cards per role;
**First 23** a full squad.

- **Keyboard:** after clicking a pill, **↑ / ↓** move to the previous / next one and open it, and
  **← / →** collapse / expand a group. **Tab** moves the arrow keys to the player list, where **↑ / ↓**
  move between players without popping up the card. **Shift+Tab** goes back to the menu.
- **Archived:** right-click a role you don't use → **Move to Archived**. It leaves its group (and
  Pools) for an **Archived** group at the bottom of the menu, and still opens from there.
  Right-click it there → **Restore from Archived** to put it back. The list is saved with your settings.

**Scores in the table**

- **After**: how good the card is in this role once its progression points are spent.
- **AllSk**: the same, if the card had all the skills the role wants.
- **Fit / FitSk**: how well the card suits the role overall (targets met, physique, After). Fit can go
  above 100.
- Click a column header to sort: highest first, then lowest first, then back to normal.

### The Overview panel

<img src="Docs/images/overview-panel.png" alt="The Overview panel: before/after scores, forced targets and training levels" width="340" align="right">

Click a row to see, on the right:

- the **training plan** (levels to buy per category; − / + then **Calculate** to pin levels yourself),
- **key attributes** before and after,
- the card's **positions** (green = natural, blue = trainable, lime outline = the position you're
  viewing, ★ = the card's own position),
- its **booster**,
- its **forced targets** for this role.

The **Boosters** tab ranks boosters for that card and role, and **Compare** puts two cards side by
side.

<br clear="right">

### Boosters tab

<img src="Docs/images/boosters-tab.png" alt="The Boosters tab ranking boosters for the selected card" width="340" align="right">

For the selected card and role, the **Boosters** tab re-plans the card with each booster in turn and
ranks them by how much they help, including how many points they free up. The card's current booster
is marked, so you can see at a glance whether a different one would suit this role better.

<br clear="right">

### Shortlist and First 23

**Build All Shortlists** picks the best cards for every role and then builds the First 23. Set the
squad shape (how many defenders, midfielders, wingers…) in the First 23 editor.

**Pick from my squad roles** (on by default) builds the squad from the roles ticked **Squad** in the
[Roles window](#the-roles-window). The DEF, MID and ATT boxes list them; untick **Allow** on any you don't
want for this profile. Seats at a position go down its squad roles in your priority order, skipping any
role at its **At most** limit, and round again: two DMF seats get one DMF-Def and one DMF-Launch, a third
gets DMF-Def again, and one DMF seat gets DMF-Def only. The bench subs follow the same order. With one winger, the better of the left and right winger plays. The keeper and centre-backs
come from their squad roles too, and the bench uses each role's sub.

Untick **Pick from my squad roles** to pick from every role as before: the boxes then list every role,
including your own custom roles, grouped by position (for example ATT → Central and Wing). Tick
**Allow** for the roles it may use, centre-backs included (a custom CB role such as `CB-RB` can start
too); the keeper comes from your GK roles. Roles you've archived in the position menu sit in an **Archived**
section at the bottom of each box. Each profile remembers the choice and the ticks for both ways.

**If the boxes can't make a team**, a red note says exactly what's wrong and what to change (for example
"DEF wing is 2, so it needs one left and one right full-back, but no right-side role is ticked Allow — tick
Allow on RB-Def or RB-Off"). The box with the problem gets a red outline, rows whose ticks cause it are tinted
red, and rows you could tick to fix it are tinted amber.

**While it builds**, a blue bar above the player list shows how far along it is (for example "Building
shortlists: 38 of 74 roles", then each First 23 profile). You can keep browsing, sorting and searching. If
you change a filter, load another player file, edit roles, or change the manager boost or scoring, the
planner finishes the current build and then runs one more pass with your changes ("Your latest changes will
be applied next"). The First 23 **Save** and **Auto Best** buttons and the threat check are greyed out until
the build finishes, because they would write the same squads.

**Bench rules** (in the same editor) decide which of your near-best cards start and which sit on the
bench. A rule picks roles and stats, and sends the highest totals to the bench or the First XI. Each
profile starts with **Fast subs**: the quickest CF-Pace and Cut / Inside wingers go to the bench, to
come on against tired defenders. Add your own, for example Stamina for midfielders with the highest
to the First XI.

**The First 23 list** shows the First XI from GK to CF (tinted blue), then a line, then the bench in the
same position order (tinted grey). Click the Role header to pair each starter with its subs instead (GK,
GK-Sub, CB, CB-Sub …). New cards get an amber stripe on the left edge and Trainable cards a blue one.

![The First 23 editor: squad shape boxes and a preview of the picked squad](Docs/images/first23-editor.png)

### Filters and attribute rules

The toolbar narrows the list (Natural / Trainable, New, points, style). **Filters ▾** has more,
including **attribute rules** like `Speed ≥ 88` or `Height ≤ 180`:

![The Filters menu with an attribute rule Speed ≥ 85](Docs/images/filters-rules.png)

- Attribute rules check the value **after training for that role**, so the same card can pass as a
  winger and fail as a centre-back.
- Height, body, weak foot, form and skills use the card's own values.
- Weak foot usage, weak foot accuracy, form and injury resistance use 1-based scales:
  - weak foot usage: 1 Almost Never · 2 Rarely · 3 Occasionally · 4 Regularly
  - weak foot accuracy: 1 Low · 2 Medium · 3 High · 4 Very High
  - form: 1 Inconsistent · 2 Standard · 3 Unwavering
  - injury resistance: 1 Low · 2 Medium · 3 High

### Manager boost

The **Mgr** box in the toolbar is your manager's boost (+N to every stat of 83 and above). The planner
trains less where the boost already gets a stat there.

### Forced targets (optional)

Sometimes you want one stat at a set number first, for example a winger at Speed 92 whatever else
happens, and only then spend the rest on the role's usual plan. A forced target does exactly that:

- The planner trains the category that holds the attribute (Speed is in *Lower Body Strength*)
  until the attribute reaches the target **in matches** (manager boost and booster included), or as
  close as it can. Then the leftover points go to the normal plan.
- With several targets, they are trained **in order**, top first. Training one category raises all
  its attributes, so a later target in the same category may already be met.
- If a target can't be reached, the planner stops at the closest value and says why in the
  allocation log: not enough points, an attribute in that category at the 99 cap, or a value above
  99 that only a booster can give.
- **For a whole role:** Roles window → **Forced targets (optional)**. Every card planned for that
  role uses them.
- **For one card:** Overview panel → **Forced targets** → **Customise for this card**, then add,
  reorder (↑ ↓) or remove targets. This card's list replaces the role's (an empty list means no
  forced targets for this card). **Use role's targets** removes it again. These are saved in
  `Settings/forced_targets.json`.
- Cards planned with forced targets show a small **F** next to the role in the table.
- Nothing changes unless you set targets. Levels you pin by hand in the Overview (**Levels**) take
  priority: forced targets are skipped for that card while pins are set.

![Forced targets in the Roles window: Speed 90 is trained before the S, A and B targets](Docs/images/role-editor-forced.png)

### Exports

The Export menu saves rankings, the current view, allocation logs and a defensive threat check to the
**Exports** folder.

---

## Your player file

The planner reads `.xlsx`, `.ods`, `.xls` or `.csv` files from the **Imports** folder and loads the
**newest** one when it starts. Use any file name except `Player template` (copies of the template are
ignored so its sample rows never load by mistake).

The template (`Templates/Player template.xlsx`, also as `.csv`) has three sheets:

- **Players**: the columns to fill in, with five clearly fake sample cards to replace.
- **Columns**: what every column means and what values it takes.
- **Read me**: the short version of this section.

### What you need for each card

| Columns | Required? | Notes |
|---|---|---|
| `name` | Yes | Rows without a name are skipped. Add 1st / 2nd … to tell versions of a player apart. |
| `GK` … `CF` (13 position columns) | Yes, at least one per card | `N` = natural, `T` = trainable, blank = no. A card only appears in roles for positions marked here. |
| The 26 attributes (`att_awareness` … `stamina`, incl. GK ones) | Yes | The card's **base** values, before training points or boosters. A missing value counts as 40. |
| `progression_points` | Yes | Points available at max level. 0 or blank = nothing to plan. |
| `player_id` | Yes, unique | Your shortlist and First 23 remember cards by it. |
| `position`, `playstyle`, `height`, `strong_foot` | Recommended | Used for the card-position star, Fit, preferred playstyles and the inside-forward weak-foot penalty. |
| `booster` | Optional | The card's booster name, e.g. `Regista`. |
| Skills (`skill_1` … `skill_10`, `add_skill_1` … `add_skill_5`) | Optional | In-game skill names. Roles use them (required skills, cheaper targets for some skills). |
| Weak foot, form, injury resistance, nationality, league, team, weight, age, overall | Optional | Used by filters, attribute rules and tie-breaks. Weak foot accuracy also scores the inside-forward roles (blank = High). |
| Body measurements and physics (leg coverage radius, jumping height …) | Optional | Lower some role targets for the right physique and add to Fit. Leave blank if you don't have them. |

### Excel tips

- Save as **.xlsx** (or .ods) rather than .csv, and keep the `player_id` column formatted as **Text**.
  Otherwise Excel can turn long IDs like `92000000003039` into `5.5E+13` and lose digits. (A leading
  apostrophe in the ID is fine: only the digits are used.)
- Keep the header row exactly as it is. Extra columns are ignored.
- Close the file in Excel before clicking Reload.

### Boosters

Put the card's booster in the `booster` column, for example `Regista` (two boosters in one cell:
`Regista, Duelling`). Keep the attribute columns at the card's base values: the planner adds the
booster itself (**+1** to each of its four attributes in matches, even above 99) and doesn't train
what the booster already gives. Unknown booster names are listed in the log.

---

## Settings and where files live

Gear (⚙) → **Settings…**

![The Settings window: player file types and startup defaults](Docs/images/settings-window.png)

| Section | What you can set |
|---|---|
| Data folder | Your planner folder (the one holding Imports, Exports and Settings; leave empty to find it automatically), whether to load the newest player file on startup, and which file types count (CSV / XLS / XLSX / ODS, at least one). A new folder takes effect the next time you start the planner; file types apply on the next load. |
| Startup defaults | Starting view, manager boost and scoring model, or "Last used". Applies the next time you start. |
| Logs & maintenance | How many days to keep logs, **Open logs folder**. |

### Display

Gear (⚙) → **Display…** sets how the player grid looks, with a live preview (the grid behind changes too):

![The Display window: presets, text size, row height, font and a preview of invented rows](Docs/images/display-window.png)

- **Text size**: Small (11), Medium (12), Large (13), Extra large (14), or any size from 9 to 18.
- **Row height**: Tight, Normal or Roomy (relative to the text size), or an exact height. Rows can't go
  lower than the text needs.
- **Font**: Inter (the planner's own) or System (your computer's).
- **Presets**: Compact (Medium, Normal rows), Comfortable (Large, Roomy) and Dense (Medium, Tight). Change
  anything and it becomes Custom.

Columns fit their content: number columns always fit their widest value, and long text (names, playing
styles, nations, leagues, teams) stops at a set width and ends in "…" (hover for the full text). Drag a
column edge to set your own width; it's kept until **Reset column widths** in the Display window.

### Your planner folder

```
(your planner folder)/
├── Imports/       your player files (the newest loads on startup)
├── Exports/       exported rankings, logs and checks
├── Settings/      First 23 squad setups, manual levels and card forced targets
└── PlannerData/   the planner's own files
    ├── settings.json            preferences, shortlist, First 23 picks
    ├── roles.user.json          your custom roles and role changes
    ├── positions.user.json      your squad ticks and "Same as" ticks (Roles window)
    ├── body_profiles.user.json  your custom body profiles
    └── logs/                    crash and UI logs
```

Everything stays in this folder, so it's easy to back up. (One tiny file elsewhere,
`%APPDATA%\eFootballProgressionPlanner\location.json`, just remembers where the folder is.)

### Where is my Imports folder?

The planner picks its folder like this, first match wins:

1. **The folder you chose** in **Settings → Data folder** (Browse…). If you pick the `Imports` folder
   itself by mistake, the planner uses the folder that contains it.
2. **A standalone copy** (made with **Publish Release.bat**): the folder you unzipped, next to
   `ProgressionPlanner.exe`. `Imports` is already there, and you can move the whole folder (even to a
   USB stick).
3. **Started with Run Planner.bat or `dotnet run`**: the planner's top folder, the one containing
   `eFootballProgressionPlanner.sln`.

To check, open **Settings → Data folder**: the **In use now** line shows the folder, and **Open folder**
opens it. With no player file yet, the Welcome screen's **Open Imports folder** button takes you
straight there.

### Editing `settings.json` by hand

Settings → **Open settings file**:

1. **Close the planner first**: it saves its settings as you use it and would overwrite your edits.
2. Edit and save. Small slips are fine: trailing commas, `//` comments and any capitalisation.
   Numbers outside their allowed range are corrected when the planner starts.
3. If the file can't be read at all, the planner keeps a copy as `settings.broken-<date-time>.json`,
   starts with default settings and tells you, so nothing is lost. Broken custom role or body profile
   files are set aside the same way.

---

## Customising roles and body profiles

### The Roles window

The **Roles** button opens one window for every role. The list on the left shows one line per position
(GK, CB, LB … CF) with how many of its roles are in the squad; click a position to open it, and the ▸ beside
a role to show its sub. You edit subs like any other role. Typing in the filter box opens every match.

![The Roles window: positions on the left with their squad roles, the role's targets in plain words in the middle, and a live preview on the right](Docs/images/roles-window.png)

**Squad**: tick the roles the First 23 picks from at each position (up to 3; a position can have none, but
the First 23 then can't fill its seats). Unticked roles still have their own shortlists.

**Priority and At most**: a squad role shows its place in the list (the small number beside its Squad
box). Open it to move it **▲ Earlier** or **▼ Later**, and to set **At most** N in the starting XI (empty
= no limit). The First 23 fills a position's seats down this list, skipping roles at their limit, and round
again: with DMF-Def then DMF-Launch, two DMF seats get one of each and a third gets DMF-Def again. If the
limits leave too few seats, the First 23 says which roles to raise. On RB, RMF and RWF with **Same as** ticked,
the order and limits follow the left-hand side.

**Show as** switches how a role's targets look. Both edit the same targets, so you can flip between them:

- **Plain words**: 1st, 2nd and 3rd picks (the S, A and B targets). Pick an ability (for example "Reads
  the play" or "Clean first touch") and how good: **Elite** (95), **Very strong** (90), **Strong** (88),
  **Good** (85) or **Fair** (80); the number box sets an exact target. Picks on one line are joint.
  Beside each pick you see the attribute it trains, the others its training category raises with it (Ball
  Control comes with Dribbling and Tight Possession), and its related skills.
- **Attributes**: the same targets by attribute name and number, in the S, A and B bands.

**Subs**: a sub has **Copy from starter**, which fills its targets, skills, body and preferences from its
starter; then change how it should play late in a game (for example quicker, or more defensive).

**Card must also play**: a second position the card has to be Natural or Trainable at as well, for a
role that moves during a game. DMF-Pivot ships with CB (it drops into the back line); you could set CMF on
an AMF role that drops deeper. Leave it at (none) for one position.

**RB, RMF and RWF** have **Same as LB / LMF / LWF**. Ticked (the default), their squad roles copy the
left-hand ones, paired by name (LB-Def → RB-Def), starter and sub; edit them on the left-hand side. If
the right-hand partner doesn't exist yet, it's made for you: a copy of the left-hand role and its sub
(`LB-Overlap` → `RB-Overlap`; a name without the position in front gets it, so `Overlap` → `RB-Overlap`).
Untick it to set the right-hand side up on its own.

#### Adding your own role to the First 23

For example, a centre-back who can also cover at right back:

1. Open **Roles**, pick **CB** and click **New role from this one**.
2. Give it a short name, such as `CB-RB` (20 characters at most, so its sub's name fits).
3. Set **Card must also play** to **RB**, and change any targets you want.
4. **Save**. This adds the role *and* its sub (`CB-RB-Sub`, a copy of CB-Sub), because the First 23 puts
   each squad role's sub on the bench. Open the sub if it should play differently late in a game.
5. Tick **Squad** on `CB-RB` in the list. It joins after CB, so two centre-back seats get CB and CB-RB.
   To have at most one CB-RB, open it and set **At most** to 1: a third seat then goes to CB again.
6. Open the First 23 editor (with **Pick from my squad roles** on) and click **Preview** or **Auto Best**.

Only cards that are Natural or Trainable at both CB and RB can play `CB-RB`, so if the seat stays empty,
check that your player file has such cards and that the Natural / Trainable pills include them.

A role without a sub shows a greyed-out Squad box; open it and click **Create sub** to add one.
Deleting a custom role also deletes its custom sub and takes it out of the squad.

### More role settings

The same window also lets you:

- **Targets** for each attribute in the S / A / B bands (what the planner trains towards).
- **Required and core skills** for the role.
- **Skill rules**: skills that make a target cheaper.
- **Forced targets (optional)**: stats to train first for every card in the role (see
  [Forced targets](#forced-targets-optional)).
- **Change targets across roles**: change one target on many roles at once, e.g. Acceleration 88 → 90 on
  every Defence role. Pick the attribute, which targets (equal to / below / above a value), the new value
  and the roles (by family, or a list). Before saving you see every target it changes and, with **Check
  impact on my cards**, which cards enter or leave each role's top 10. Changes are kept as **rules** on top
  of the roles (turn them off or remove them any time), so they keep working when the built-in roles are
  updated. The **Threshold check** lists targets that sit just off a game threshold (e.g. Speed 88, when
  the game's speed curve flattens at 90); **Use** fills the form with a matching rule.
- **Body profiles**: physiques that lower some targets (e.g. long legs → less Tackling needed) and add
  a Fit bonus for a good frame. Under **Body profiles** you can view the built-in profiles, customise
  one (**Reset** returns to the original), duplicate one or start a new one, rename or delete your own,
  and pick which profile each role uses. Deleting a profile that roles use asks first and lists them.

![The Body profiles section of the Roles window](Docs/images/role-editor-body-profiles.png)

Built-in roles stay as shipped; your changes are saved in `PlannerData` (rules in `target_rules.json`)
and apply straight away. The
**Live preview** shows the effect on a card before you save.

---

## Troubleshooting

| Problem | What to do |
|---|---|
| **Nothing loads / Welcome screen keeps showing** | Make sure your file is in the **Imports** folder, isn't called `Player template…`, and is one of the file types ticked in Settings → Data folder. Then click **Reload**. |
| **"Couldn't read … it may be open and locked in Excel"** | Close the file in Excel or LibreOffice, then click Reload. |
| **IDs look like `5.5E+13`** | Excel changed them when saving a CSV and the last digits are lost. Fix them from the original source, keep the column as Text, and save as .xlsx. |
| **The app closes unexpectedly** | A crash report is saved in `PlannerData/logs` (Settings → **Open logs folder**) and a message tells you where. Include it if you report a problem. |
| **A card is missing from a role** | Check its N/T mark for that position, and the toolbar filters (Natural/Trainable, attribute rules). |
| **"Windows protected your PC"** | The app isn't code-signed. Click **More info**, then **Run anyway** (once). |

## FAQ

**Does the planner change my game or my files?** No. It only reads your player file and writes to its
own folders (Exports, Settings, PlannerData).

**Where does the player data come from?** From you. Fill in the template from the in-game card screens
(or any source you're allowed to use).

**Why does a card score differently in two roles?** Each role has its own targets and priorities, and
the planner trains the card differently for each.

**Can I disagree with a role's targets?** Yes: change them, or make your own role, in the Roles window.

**Does it need the internet?** No. The planner works entirely offline and never connects to anything.

**Can I use it with a keyboard or a screen reader?** Yes: Tab moves between controls, the arrow keys
select rows in the table and move through the position menu (see *Views*), and every button and input
has a name a screen reader can read out. Text
colours meet the WCAG AA contrast level. These are checked by automated tests rather than with every
screen reader, so if something doesn't read well, please open an issue.

**Does it work on Mac or Linux?** Linux, yes: follow the Linux steps in
[Download and build it yourself](#download-and-build-it-yourself). Macs aren't supported at the moment.
The Windows version is the one tested most: if something looks wrong on Linux, please open an issue.

---

## Contributing

Bug reports and ideas are welcome: open an issue on GitHub. If the app crashed, attach the crash
report from `PlannerData/logs`. Please don't attach player files you aren't allowed to share.

For code changes, see [Docs/DEVELOPERS.md](Docs/DEVELOPERS.md) for how to build and test.
Every change should build cleanly and pass the test suite (`dotnet test`).

## Credits and licence

Made by a fan, for fans. eFootball is a trademark of Konami; this project is not affiliated with Konami
and contains no game data.

**Licence:** [MIT](LICENSE). You may use, change and share it; keep the copyright notice.
