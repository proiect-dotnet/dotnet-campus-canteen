# PROMPTS.md

## Skill 1: cqrs

### 1. Writing cqrs v1
- **Asked:** write only the `cqrs` skill (no production code): Create/Update/Delete as commands, Get* as queries, one folder per use case, hand-written handlers behind small interfaces (no mediator), `Result` instead of exceptions for expected failures, endpoints only map the result to HTTP, matching the real conventions of the repo. Prompt summarized here; it also asked for rules, folder layout, an example and a checklist.
- **Skill that ran:** none (this step creates it).
- **Result:** `.claude/skills/cqrs/SKILL.md` v1, commit `1351b5c`.

### 2. First test: v1 on CreateMenuItem
- **Asked:** `/cqrs convert the CreateMenuItem slice to a CQRS command`
- **Skill that ran:** cqrs v1. **Generated:** commit `c3da870` (shared `Features/Common/*`, `HandlerExtensions.cs`, `CreateMenuItemCommand/Handler`, thin endpoint).
- **Checks:** build, checklist, runtime test (valid POST -> 201 + Location, invalid -> 400).
- **Problems found (skill gaps):**
    1. The skill's example had no `Ingredients`, while the real `CreateMenuItemRequest` has it, and no rule said to copy fields from the real request. (The agent noticed it by itself this time, but nothing in the skill required it.)
    2. Checklist item 6 was wrong: `find Features -name "*Handler.cs"` also matches `ICommandHandler.cs` and `IQueryHandler.cs`, so it printed 5 instead of 3.
    3. Failure log did not say why: `"Failed to create MenuItem ... due to validation error"` (rule 15 only said "keep the existing messages").

### 3. Skill improved: v2 (before -> after)
Commit `ac8eb8e` (also fixed a typo in the frontmatter first line, `e---`).

| Problem | Before | After |
|---|---|---|
| 1. Fields | A.4: "One parameter per ... body field the old handler used" | A.4 adds: "Copy ALL fields from the REAL current `<UseCase>Request`, not from the example"; the example is marked "shape only"; new checklist item 13 compares the command with the real Request |
| 2. Count check | `find Features -name "*Handler.cs" \| wc -l` | `find Features -name "*Handler.cs" -not -path "Features/Common/*" \| wc -l` must equal `grep -c "AddScoped" Features/HandlerExtensions.cs` |
| 3. Log | "Keep the existing messages" | Every failure log must include the error text with `{Message}` |

**Re-run with v2 (new session) on two other slices:**
- `/cqrs` convert GetMenuItemById to a query -> commit `fce1a0d`
- `/cqrs` convert UpdateMenuItem to a command -> commit `56ffa84`

**Evidence that v2 fixed the problems:**
- Checklist 6 now counts correctly: `handlers: 2 / AddScoped: 2` and `3 / 3` (v1 command gave 5).
- UpdateMenuItem: the real request has 6 properties (`Name, Description, Price, Currency, ImgUrl, Ingredients`); all 6 are in the generated command and passed to the domain.
- Logs now contain the reason, e.g. `Failed to update MenuItem ... due to validation error: Can't set MenuItem.Price to a negative price | Provided Price: -5 USD`.
- Runtime: GET existing 200, unknown 404; PUT valid 200 (GET shows new values), unknown 404, invalid 400 (GET shows the old values, state unchanged).

### 4. Next gaps found with GetMenuItems (basis for v3)
- **Asked:** `/cqrs` convert GetMenuItems to a query (it has a query-string parameter `onlyAvailable` and uses two repositories).
- **Result:** build and checklist passed, 200 on all valid calls; the agent had to improvise because the skill did not cover:
    1. query-string parameters (rules 5 and 18 only mention route and body);
    2. synchronous repository methods (`IStockRepository.GetStock`), while rule 11 says "await every repository call";
    3. outdated repo facts: the skill said all `InMemory*` classes were deleted, but `InMemoryStockRepository` exists (Singleton).
- **v3 (planned):** fix these three points and add a checklist item for query-string parameters. Commit: _TODO_.
- **Known remaining issues:** `CreateMenuItemHandler` (generated with v1) still logs without `{Message}`; the skill's own examples still omit `Ingredients`; no rule says which error code to use for validation written inline in an old endpoint.


## Final summary
- **Best improvement:** v1 -> v2 on the "copy all request fields" rule: with the example alone the agent had to guess; with the explicit rule plus a checklist item it listed the 6 real properties and passed all of them on.
- **Vague vs. specific:** v1 had a wrong check (count 5 instead of 3) and no instruction about log messages, so the output looked fine but the checks and logs were misleading; each specific rule removed one of those problems.
- **Still to improve:** v3 (query-string parameters, synchronous repositories, current repo facts), regenerate CreateMenuItem with the newest version.
