# Contributing

Thanks for taking an interest. Bug reports, ideas and pull requests are all welcome.

## Reporting a problem

Open an issue and say what you did, what you expected and what happened instead. If the planner
crashed, attach the newest crash report from `PlannerData/logs`.

Please **don't attach your player file** or anything copied from the game's card screens: an issue is
public. If a problem only shows up with particular players, describe their positions and stats, or make
up a few rows in the [player template](Templates/) that show it.

## Changing the code

1. Read [Docs/DEVELOPERS.md](Docs/DEVELOPERS.md): how to build, test and release, and how the planner
   works inside. [AGENTS.md](AGENTS.md) has the conventions (also used by AI coding assistants).
2. Build and run the tests before opening a pull request:

   ```bash
   dotnet build eFootballProgressionPlanner.sln -c Release
   dotnet test eFootballProgressionPlanner.sln -c Release --no-build
   ```

   `RoleSnapshotTests` is the behaviour guard: it plans every card of an invented test squad in every
   role and compares the result with a saved copy. If your change is meant to change plans or scores,
   regenerate it (see Docs/DEVELOPERS.md) and explain the differences in the pull request.
3. Keep changes focused, and add or update tests for what you change.

## Test data

All player data in this repository is invented (`Tools/make_test_squad.py`,
`Tools/make_screenshot_data.py`). Please keep it that way: never add real player data, screenshots or
anything else taken from the game or from fan sites.

## Code of conduct

Be kind and constructive. Criticism of code is welcome; criticism of people isn't.
