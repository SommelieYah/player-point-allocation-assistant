// Regenerates Docs/PROGRESSION_RULES_GENERATED.md from the LIVE engine (not from docs).
//
// Usage (from the project root, after a Release build):
//   dotnet build eFootballProgressionPlanner.sln -c Release
//   dotnet fsi Docs/tools/dump_rules.fsx
//
// Every table is computed by calling ProgressionEngine directly, so it shows what the
// code actually does today — including rules that never fire for any role.
#r "../../bin/Release/net8.0/eFootballProgressionPlanner.dll"
open System
open System.IO
open System.Text
open eFootballProgressionPlanner.Models
open eFootballProgressionPlanner.Services
type PE = ProgressionEngine

let outPath = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", "PROGRESSION_RULES_GENERATED.md"))
let sb = StringBuilder()
let line (s: string) = sb.AppendLine(s) |> ignore

let roles = PE.AllMethodologies
let fmt (d: Collections.Generic.Dictionary<string,int>) =
    if d.Count = 0 then "—" else d |> Seq.map (fun kv -> sprintf "%s %d" kv.Key kv.Value) |> String.concat ", "

line "# Progression rules — generated tables"
line ""
line (sprintf "Generated %s by `Docs/tools/dump_rules.fsx` from the built engine. **Do not edit by hand** — regenerate instead." (DateTime.Now.ToString("yyyy-MM-dd")))
line "Explanations, rule definitions and known issues live in [PROGRESSION_RULES_REFERENCE.md](PROGRESSION_RULES_REFERENCE.md)."
line ""
line (sprintf "Manager boost at generation time: **%d** (SoftCap trained %d, HardCap trained %d). Floors below are **base in-match** values from `GetPriorityFloors`." PE.ManagerBoost PE.SoftCap PE.HardCap)
line ""

// ---------- Roles ----------
line "## 1. Role floors (base, in-match)"
line ""
line "| Role | Family | Attacking (no Defending) | Affinity column | S | A | B | Required skills |"
line "|---|---|---|---|---|---|---|---|"
for m in roles do
    line (sprintf "| %s | %A | %s | %s | %s | %s | %s | %s |" m (PE.GetRoleFamily(m)) (if PE.IsAttackingMethodology(m) then "yes" else "") (PE.AffinityKey(m))
            (fmt (PE.GetPriorityFloors(m, "S"))) (fmt (PE.GetPriorityFloors(m, "A"))) (fmt (PE.GetPriorityFloors(m, "B")))
            (String.Join(", ", PE.GetRequiredSkills(m))))

line ""
line "## 2. Score weights and residual sinks"
line ""
line "Weights before playstyle multipliers. S share 55, A 30, B 12 (split equally inside each band; an attribute in two bands gets both shares), residual-only sinks share 7."
line ""
line "| Role | Weights (sum ≈ 104) | Residual sink attributes |"
line "|---|---|---|"
for m in roles do
    let w = PE.GetWeights(m) |> Seq.sortByDescending (fun kv -> kv.Value) |> Seq.map (fun kv -> sprintf "%s %.1f" kv.Key kv.Value) |> String.concat ", "
    line (sprintf "| %s | %s | %s |" m w (String.Join(", ", PE.GetResidualPreferAttrs(m))))

// ---------- Skill cuts ----------
let skills = [
    "Super-Sub"; "Pinpoint Crossing"; "Through Passing"; "Weighted Pass"; "Outside Curler"; "Fighting Spirit";
    "Aerial Superiority"; "Sole Control"; "Cut Behind & Turn"; "One-Touch Pass"; "Blocker"; "Interception";
    "First-Time Shot"; "Long-Range Shooting"; "Long Range Curler"; "Gamesmanship"; "Edged Crossing"; "Low Screamer";
    "Phenomenal Pass"; "Visionary Pass"; "Track Back"; "Attacking Surge"; "Willpower"; "Phenomenal Finishing";
    "Acrobatic Finishing"; "Bullet Header"; "Aerial Fort"; "Long-reach Tackle"; "Dipping Shot"; "Knuckle Shot";
    "Rising Shot"; "Low Lofted Pass"; "Acrobatic Clearance"; "Blitz Curler"; "Momentum Dribbling";
    "Game-changing Pass"; "Fortress"; "Acceleration Burst"; "Man Marking" ]

let effDiff (p: Player) (m: string) =
    let baseF = PE.GetP0Floors(m)
    let eff = PE.GetEffectiveP0Floors(p, m)
    baseF |> Seq.choose (fun kv ->
        let e = eff.[kv.Key]
        if e <> kv.Value then
            let flag = if e > kv.Value then " ⚠️**raised**" else ""
            Some (sprintf "%s %d→%d%s" kv.Key kv.Value e flag)
        else None)
    |> String.concat ", "

let mkPlayer (skills: string list) =
    let p = Player()
    p.Skills <- Collections.Generic.List<string>(skills)
    p

line ""
line "## 3. Skill → floor cuts (one skill at a time)"
line ""
line "Each row: a card owning **only** that skill, no body data. Shows base→effective floor for every role where it changes something."
line "Super-Sub is applied first in the real pipeline, so on `-Sub` roles other cuts start from the Super-Sub-reduced value."
line ""
line "| Skill | Roles where it changes a floor (base→effective) |"
line "|---|---|"
for sk in skills @ ["TRIAD"] do
    let p = if sk = "TRIAD" then mkPlayer ["Double Touch"; "Flip Flap"; "Sole Control"] else mkPlayer [sk]
    let hits =
        roles |> Seq.choose (fun m ->
            let d = effDiff p m
            if d = "" then None else Some (sprintf "%s: %s" m d))
        |> Seq.toList
    let label = if sk = "TRIAD" then "Double Touch + Flip Flap + Sole Control" else sk
    line (sprintf "| %s | %s |" label (if hits.IsEmpty then "**never fires**" else String.Join("<br>", hits)))

// ---------- Body cuts ----------
line ""
line "## 4. Body metric → floor cuts (one field at a time)"
line ""
line "| Body field (test value) | Roles where it changes a floor |"
line "|---|---|"
let bodies : (string * (Player -> unit)) list = [
    "arm_coverage_radius 175", (fun p -> p.ArmCoverageRadius <- 175.0)
    "arm_length 10 (no other body data)", (fun p -> p.ArmLength <- 10)
    "arm_length 10 + leg_length 6", (fun p -> p.ArmLength <- 10; p.LegLength <- 6)
    "jumping_height 270", (fun p -> p.JumpingHeight <- 270.0)
    "leg_coverage_radius 185", (fun p -> p.LegCoverageRadius <- 185.0)
    "torso_collision 55", (fun p -> p.TorsoCollision <- 55.0)
    "leg_length 4 (short legs / low CoG)", (fun p -> p.LegLength <- 4) ]
for (label, setf) in bodies do
    let p = Player()
    setf p
    let hits =
        roles |> Seq.choose (fun m ->
            let d = effDiff p m
            if d = "" then None else Some (sprintf "%s: %s" m d))
        |> Seq.toList
    line (sprintf "| %s | %s |" label (if hits.IsEmpty then "**never fires**" else String.Join("<br>", hits)))

// ---------- Role gates (registry data) ----------
line ""
line "## 6. Role gates (from `Data/roles.builtin.json`)"
line ""
line "Which role-gated skill rules, body-cut profile, body-fit profile and diagnostics each role uses. Rule IDs: `Domain/Roles/SkillRuleCatalog.cs`."
line ""
line "| Role | Skill rules | Body cuts | Body fit | Core skills (diagnostics) | Slide Tackle notice |"
line "|---|---|---|---|---|---|"
for r in eFootballProgressionPlanner.Domain.Roles.RoleRegistry.All do
    line (sprintf "| %s | %s | %A | %A | %s | %s |" r.Name
            (if r.SkillRules.Length = 0 then "—" else String.Join(", ", r.SkillRules))
            r.BodyCutProfile r.BodyFitProfile
            (if r.CoreSkills.Length = 0 then "—" else String.Join(", ", r.CoreSkills))
            (if r.WarnWithoutSlideTackle then "yes" else ""))

// ---------- Manager boost conversion ----------
line ""
line "## 5. Manager boost: in-match target → trained target"
line ""
line "| In-match (effective) target | Trained target allocation aims for |"
line "|---:|---:|"
for t in [80; 82; 83; 84; 85; 86; 87; 88; 89; 90; 91; 92; 93; 94; 95; 99] do
    line (sprintf "| %d | %d |" t (PE.EffectiveToTrained t))

File.WriteAllText(outPath, sb.ToString())
printfn "wrote %s" outPath
