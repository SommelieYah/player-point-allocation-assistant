# Phase 0 — Effective floors audit (base vs skill/body vs target design)

Date: 2026-09-14  
Scope: documentation only (no behaviour change).

## Pipeline (as implemented)

1. `GetPriorityFloors(role, S|A|B)` — base band targets  
2. `GetP0Floors(role)` — **merge of S ∪ A only** (B not in merged P0 map)  
3. `GetEffectiveP0Floors(player, role)` — copy of (2) + skill discounts + `ApplyBodyMetricFloorDiscounts`  
4. `GetEffectivePriorityFloors(player, role, band)` — starts from band base; overlays values from (3) **only when the attr key exists in (3)**  
5. Allocator / residual / polish — use `GetEffectivePriorityFloors`  
6. **Key-stat pills** — use **base** `GetP0Floors` / `GetPriorityFloors` (Phase 2 gap)

### Critical finding

Because `GetP0Floors` = S∪A only, **B-only attributes never enter `GetEffectiveP0Floors`**.  
`GetEffectivePriorityFloors` for band B therefore keeps **base** B floors for keys like `physical_contact`, `tight_possession`, `heading` on roles where those sit only on B — **body discounts on those attrs do not apply today**.

---

## A. Base S/A/B floors (category packing)

| Role family | S floors | S categories | A floors | A categories | B floors | B categories | Packing |
|-------------|----------|--------------|----------|--------------|----------|--------------|---------|
| GK / GK-Sub | awareness 95, reflexes 90 | GK1 | reach 90, jump 85, catch 85, parry 85 | GK2/GK3/Aerial | *(empty)* | — | Good (B folded into A) |
| CB | DA 95, DE 90, tackle 90 | Defending | speed 90, accel 88 | LBS + Dex | heading 89, PC 85 | Aerial | Good |
| CB-Sub | DA 95, agg 92, tackle 90 | Defending | speed 90, accel 88 | LBS + Dex | heading 89, PC 85 | Aerial | Good |
| LB/RB-Def | DA 90, tackle 90, DE 88 | Defending | accel 88, speed 90 | Dex + LBS | PC 85 | Aerial | Good |
| LB/RB-Def-Sub | DA 95, tackle 90 | Defending | accel 88, speed 90 | Dex + LBS | PC 85 | Aerial | Good |
| AMF | BC 92, TP 90 | Dribbling | accel 91, balance 90 | Dex | speed 85, finish 85 | LBS + Shooting | OK |
| CF-Pace | att_aw 90, finish 90, accel 91 | Dex + Shooting | speed 90 | LBS | BC 92, TP 86 | Dribbling | Good |
| CF-Trgt | heading 89, PC 85 | Aerial | att_aw 90, finish 90 | Dex + Shooting | BC 92, TP 86 | Dribbling | OK |

**Verdict:** Do **not** force one P0 per band. Tables are mostly category-packed. No urgent Phase 4 remap.

---

## B. Skill discounts (implemented)

| Skill | Attr | Delta | Min | Roles |
|-------|------|-------|-----|--------|
| Super-Sub | all non-zero floors | −2 | 1 | Sub/Imp methodologies |
| Pinpoint Crossing | lofted_pass | −4 | 80 | roles with lofted floor |
| Weighted / Through Passing | low_pass | −3 | 80 | roles with low_pass floor |
| Outside Curler | curl | −3 | 78 | roles with curl floor |
| Fighting Spirit | stamina | −2 | 1 | starters (stamina rarely floored) |
| Aerial Superiority | jumping | −3 | 75 | CB, CF-Trgt only |
| Sole Control | tight_possession | −3 | 78 | AMF/CMF family |
| Long-Range Shooting / Curler | finishing | −3 | 75 | AMF/CMF/SS family |

---

## C. Body discounts vs design table

| Role | Metric | Design intent | Code | Match? |
|------|--------|---------------|------|--------|
| GK | arm coverage / arm length | reach → 87–89 | coverage ≥170 or arm_length ≥9 → reach −3, min 87 | **Yes** (A-band reach) |
| CB | jumping_height | lower jump investment | ≥265 → jumping −5, min 80 | **Mostly no-op** — jumping not on CB S/A/B |
| CB | leg_coverage | lower tackle | ≥182 → tackle −3, min 85 | **Yes** (S-band) |
| CB | torso | lower PC | ≥52.5 → PC −3, min 80 | **Broken for B** — PC only on B; not in GetP0Floors merge |
| FB / DMF | torso | lower/skip PC | ≥52.5 → PC −4, min 80 | **Broken for B-only PC** |
| FB / DMF | leg_coverage | lower tackle | ≥182 → tackle −2, min 85 | **Yes** when tackle on S |
| CF-Trgt | torso | TP → 80–82 | ≥52.5 → TP −4, min 80 | **Broken for B-only TP** |
| CF-Trgt | jumping_height | aerial efficiency | ≥265 → heading −2, min 84 | **Broken if heading only on S** — heading is on **S** for CF-Trgt → **works** |
| Pace / wing / AMF | short legs | don’t lower accel/BC | low CoG → TP −2 only | **Yes** (intent); TP discount may no-op if TP only on B |

---

## D. Consumer matrix

| Consumer | Effective floors? |
|----------|-------------------|
| Allocator S/A/B + residual | Yes, but B discounts incomplete (see critical finding) |
| Profile % / Fit | Uses trained vs floors path — inherits same B gap |
| Allocation logs | DescribeFloorDiscountReasons (only when base≠eff in maps) |
| Key-stat pills | **Base only** |
| Threshold Met/Total | **Base only** |

---

## E. Phase 1 work list (from this audit)

1. **Fix B-band discounts:** build effective map from S∪A∪B (or apply skill+body onto each band’s dict directly), so PC / TP / B heading get torso/leg discounts.  
2. Keep CB aerial as heading+PC (do not add jumping floor unless product wants it).  
3. Tests: GK reach; CB tackle; CB PC with torso; FB PC with torso; CF-Trgt TP with torso; CF-Trgt heading with jump height.  
4. No pill work until Phase 2.

## F. Phase 2+

- Pills / threshold chips vs effective + tooltip `base→eff (reason)`.  
- Logs always list discounts.  
- Phase 4 band packing only if needed (none urgent).


## Status after Phase 1–2 (2026-09-14)

- GetP0Floors now S∪A∪B.
- Key-stat pills + threshold Met/Total use effective floors; discounted P0 shows `P0 n*` + tooltip.


## Phase 4 — Band packing (2026-09-14)

Applied **category-aligned** remaps only (no allocator rewrite):

| Role | Change |
|------|--------|
| DMF-Def (+Sub) | Tackling moved **S** (full Defending bag); **A** = acceleration only |
| CMF | **A** = pure Passing; accel moved to **B** with Dribbling |
| CMF-Sub | **A** = pure Passing; speed moved to **B** with Dribbling |
| AMF-Sub | **A** = pure Dex; speed moved to **B** with finishing |
| LWF/RWF-Cut (+Sub) | TP moved to **S** with BC (one Dribbling bag); **A** = speed only |
| SS (+Sub) | TP moved to **S** with BC; **A** = speed only |
| LWF/RWF-Cross (+Sub) | TP moved to **A** with BC; **B** = curl only |

Unchanged (already well packed): GK, CB, FB-Def, DMF-Launch, AMF starter, CF-Pace, CF-Trgt.
