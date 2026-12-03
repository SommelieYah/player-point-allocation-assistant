using System;
using System.Collections.Generic;
using System.Linq;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.Domain.Roles;

/// <summary>
/// Non-fatal warnings about a role definition: things that are legal but probably not what the
/// author intended (rules that can never fire, cuts that raise floors, unreachable floors…).
/// Errors that make a role invalid come from <see cref="RoleRegistry.ValidateRole"/>.
/// </summary>
public static class RoleLint
{
    static readonly HashSet<string> GkAttrs = new(StringComparer.Ordinal)
        { "gk_awareness", "gk_reflexes", "gk_reach", "gk_catching", "gk_parrying" };

    static readonly HashSet<string> DefendingAttrs = new(StringComparer.Ordinal)
        { "tackling", "aggression", "def_awareness", "def_engagement" };

    public static List<string> Warnings(RoleDefinition r)
    {
        var w = new List<string>();
        var all = new Dictionary<string, int>(StringComparer.Ordinal);
        var bandsOf = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var band in new[] { "S", "A", "B" })
        {
            foreach (var (attr, floor) in r.Floors.ForBand(band)!)
            {
                if (!all.TryGetValue(attr, out var prev) || floor > prev) all[attr] = floor;
                if (!bandsOf.TryGetValue(attr, out var l)) bandsOf[attr] = l = new List<string>();
                l.Add(band);
            }
        }

        if (r.Floors.S.Count == 0)
            w.Add("Band S is empty — the allocator has no core identity to close first.");

        foreach (var (attr, bands) in bandsOf.Where(kv => kv.Value.Count > 1))
            w.Add($"{attr} is in bands {string.Join("+", bands)}: it uses the highest floor but collects weight from every band it is in.");

        foreach (var (attr, floor) in all)
        {
            if (floor > 95)
                w.Add($"{attr} floor {floor} is above the in-match soft cap 95 — it can only be met by polish, never by the S/A/B stages.");
        }

        // Unreachable floors (category restrictions)
        if (r.IsAttacking)
        {
            foreach (var attr in all.Keys.Where(DefendingAttrs.Contains))
                w.Add($"{attr}: attacking roles never buy Defending, so this floor can only be met by the card's base stats.");
        }
        if (!r.IsGoalkeeper)
        {
            foreach (var attr in all.Keys.Where(GkAttrs.Contains))
                w.Add($"{attr}: only GK-family roles buy GK categories, and outfield roles get no score weight for GK attributes.");
        }
        else
        {
            foreach (var attr in all.Keys.Where(a => !GkAttrs.Contains(a) && a != "jumping"))
                w.Add($"{attr}: GK-family roles only buy GK1–GK3, so this floor can't be trained.");
        }

        // Skill rules that can't fire / that raise floors
        foreach (var id in r.SkillRules)
        {
            if (!SkillRuleCatalog.Targets.TryGetValue(id, out var targets) || targets.Length == 0) continue;
            var hit = targets.Where(t => all.ContainsKey(t.Attr)).ToList();
            if (hit.Count == 0)
                w.Add($"Skill rule {id} never fires: the role has no floor on {string.Join(" or ", targets.Select(t => t.Attr))}.");
            foreach (var (attr, min) in hit)
            {
                if (all[attr] < min)
                    w.Add($"Skill rule {id} would RAISE {attr} from {all[attr]} to {min} (its minimum) for cards that own the skill.");
            }
        }
        foreach (var (skill, attr, min) in SkillRuleCatalog.UngatedTargets)
        {
            if (all.TryGetValue(attr, out var f) && f < min)
                w.Add($"{skill} (applies to every role) would RAISE {attr} from {f} to {min} for cards that own it.");
        }

        // Body profile that can't apply
        if (BodyProfileRegistry.GetCut(r.BodyCutProfile) == null)
            w.Add($"Body cut profile \"{r.BodyCutProfile}\" doesn't exist; no body cuts apply.");
        if (BodyProfileRegistry.GetFit(r.BodyFitProfile) == null)
            w.Add($"Body fit profile \"{r.BodyFitProfile}\" doesn't exist; no body fit bonus applies.");
        var body = BodyProfileRegistry.CutTargets(r.BodyCutProfile);
        if (body.Length > 0 && !body.Any(t => all.ContainsKey(t.Attr)))
            w.Add($"Body cuts ({r.BodyCutProfile}) never apply: no floor on {string.Join(", ", body.Select(t => t.Attr))}.");
        foreach (var (attr, min) in body.Where(t => all.TryGetValue(t.Attr, out var f) && f < t.Min))
            w.Add($"Body cuts ({r.BodyCutProfile}) would RAISE {attr} from {all[attr]} to {min}.");

        if (r.IsSub && string.IsNullOrEmpty(r.SubOf))
            w.Add("Sub role has no 'Sub of' starter — First 23 can't pair it with a starter role.");
        if (!string.IsNullOrEmpty(r.AlsoPlaysAt) && r.AlsoPlaysAt == r.Position)
            w.Add($"'Card must also be usable at' is {r.AlsoPlaysAt}, the role's own position, so it changes nothing.");

        var cw = r.CompletionWeights;
        if (Math.Abs(cw.S + cw.A + cw.B) < 1e-9)
            w.Add("Completion weights are all 0 — the completion term and First 23 Fit profile score will be 0.");

        // Forced targets: must be trainable attributes; above 99 in-match only a booster can reach
        var seenForced = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var ft in r.ForcedTargets ?? Array.Empty<ForcedTarget>())
        {
            var a = (ft?.Attribute ?? "").Trim();
            if (!ProgressionEngine.IsTrainableAttribute(a))
                w.Add($"Forced target '{a}' is not a trainable attribute; it is ignored.");
            else if (!seenForced.Add(a))
                w.Add($"Forced target {a} is listed twice; only the first is used.");
            else if (ft!.Target > ForcedTarget.MaxTarget)
                w.Add($"Forced target {a} {ft.Target} is impossible (max {ForcedTarget.MaxTarget} in-match with a booster); it is capped.");
            else if (ft.Target > 99)
                w.Add($"Forced target {a} {ft.Target} is only reachable with a card booster on {a}; otherwise it stops at 99.");
            else if (ft.Target < ForcedTarget.MinTarget)
                w.Add($"Forced target {a} {ft.Target} is below {ForcedTarget.MinTarget}; it is raised to {ForcedTarget.MinTarget}.");
        }

        return w;
    }
}
