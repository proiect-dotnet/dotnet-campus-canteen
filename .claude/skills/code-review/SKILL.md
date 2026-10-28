---
name: code-review
description: Analyzes project code lines across the repository or a scoped directory, returning and appending structured findings to REVIEW.md with an index table linked to in-depth issue subsections, and logs execution to PROMPTS.md. Use when asked to "review the code", "run code review", "review <directory>", "check code for bugs/issues", or invoked via /code-review.
---

# Code Review Skill

This skill analyzes source code in the repository, checks for compilation/runtime bugs, architectural violations, security/safety concerns, and code style issues, and appends a structured review report to `REVIEW.md` at the root of the project.

## Purpose

Provide consistent, actionable code quality reviews. Each review produces:
1. An **Index & Summary Table** mapping `File:Line`, `Severity`, `Category`, `Problem`, and `Proposed Fix` with anchor links.
2. Directly under the table, **Detailed Findings** for each issue containing context, code snippets, and explicit fixes.
3. Execution tracking by logging the review prompt into `PROMPTS.md`.

## Scoping

The skill supports analyzing specific directories or the entire project:
- `/code-review <directory>`: Analyzes only the files within the specified directory (e.g., `/code-review Features/Orders` or `/code-review Domain`).
- `/code-review` (or asking for a code review without arguments): **Defaults to the entire project** (`Domain/`, `Features/`, `Infrastructure/`, `Program.cs`).

## Review Severity Levels

| Severity | Definition | Examples & Triggers |
|---|---|---|
| **High** | Critical defects, compilation/build issues, unsafe operations, security/data loss | Unhandled database exceptions escaping endpoints, race conditions, multi-entity writes without transaction boundaries, raw SQL injection, unsafe casts, compilation errors |
| **Medium** | Potential bugs, architectural violations, sketchy implementations, performance bottlenecks | Sync-over-async (`.Result`, `.Wait()`), N+1 queries in loops, endpoints coordinating domain logic directly instead of using CQRS handlers, missing `Result` failure checks, incorrect HTTP status codes |
| **Low** | Code style, inconsistencies, minor cleanups | Missing `{Message}` structured logging parameter in warning/error logs, inconsistent constructor styles (e.g. primary vs classic), naming convention mismatches, unused usings |

## Categories

Group issues under one of the following categories:
- **Architecture & CQRS**: Direct orchestration in endpoints instead of CQRS handlers, dependency boundary breaches, missing shared interfaces.
- **Performance & Async**: N+1 queries, sync-over-async, unnecessary allocations, unbounded collection reads.
- **Error Handling & Results**: Missing `Result` or null checks, unhandled exceptions, incorrect HTTP status codes (e.g. 500 instead of 400/404/409).
- **Data & Persistence**: Entity Framework Core mapping defects, missing transaction boundaries, untracked modifications.
- **Validation & Invariants**: Missing input validations, bypassing domain factory methods (`.Create(...)`) with public constructors.
- **Code Style & Logging**: Structured logging conventions, naming conventions, formatting, unused code.

## Output Structure in `REVIEW.md`

All reviews append to `REVIEW.md` at the project root. If the file does not exist, create it with a top-level `# Code Review Reports` header. Each session is separated by a horizontal rule (`---`).

Each review session must follow this exact template:

```markdown
---

## Code Review: <YYYY-MM-DD HH:mm:ss> - <Scope>

- **Scope:** `<directory>` (or `Entire Project`)
- **Total Issues Found:** <Count> (<H> High, <M> Medium, <L> Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-short-title) | `path/to/file.cs:line` | High / Medium / Low | Category | Short problem phrase | Short proposed fix |
| [Issue 2](#issue-2-short-title) | `path/to/file.cs:line` | High / Medium / Low | Category | Short problem phrase | Short proposed fix |

### Detailed Findings

#### Issue 1: Short Title
<a id="issue-1-short-title"></a>
- **File:Line:** `path/to/file.cs:line`
- **Severity:** High / Medium / Low
- **Category:** <Category>
- **Short Problem:** <Brief summary>
- **Short Fix:** <Brief fix>
- **Context & Impact:** 2-4 sentences explaining the defect, potential runtime impact, or architectural deviation.
- **Current Code:**
  ```csharp
  // Snippet showing the problematic lines
  ```
- **Proposed Fix:**
  ```csharp
  // Snippet showing the corrected code
  ```

#### Issue 2: Short Title
<a id="issue-2-short-title"></a>
- **File:Line:** `path/to/file.cs:line`
- **Severity:** High / Medium / Low
- **Category:** <Category>
- **Short Problem:** <Brief summary>
- **Short Fix:** <Brief fix>
- **Context & Impact:** Explanation of the issue.
- **Current Code:**
  ```csharp
  // Snippet
  ```
- **Proposed Fix:**
  ```csharp
  // Snippet
  ```
```

### Table & Section Formatting Rules
1. **Column 0 Alignment**: Markdown tables **MUST** start at column 0 (no leading whitespace or indentation) and have blank lines before and after.
2. **Anchor Links**: The `Index` column in the summary table must link directly to the corresponding finding (`[Issue N](#issue-n-slug)` with a matching `<a id="..."></a>` or header).
3. **Concise Table Fields**: In the table, keep `Category`, `Problem`, and `Proposed Fix` to 3–7 words each. Put the detailed context and code blocks directly in the subsection below.

## Step-by-Step Procedure

1. **Resolve Scope**:
   - Check if the user specified a directory (e.g. `Features/Orders`, `Domain/Students`).
   - If not specified, default to inspecting all project code files (`Domain/`, `Features/`, `Infrastructure/`, `Program.cs`).

2. **Static & Build Analysis**:
   - Run `dotnet build` to ensure the project builds and inspect any compiler warnings.

3. **Code Inspection**:
   - Inspect files within the target scope:
     - Endpoints: check for thin endpoints vs business logic bloat, proper HTTP status codes, logger placeholders (`{Message}`).
     - Handlers & Repositories: check async/await usage (no `.Result`/`.Wait()`), N+1 queries, transaction requirements, domain method calls.
     - Domain: check invariant protection (private constructors, factory methods), nullability annotations.
     - Infrastructure: check EF Core configurations, Scoped vs Singleton lifetimes.

4. **Compile & Order Findings**:
   - Group and rank findings by Severity: **High** &rarr; **Medium** &rarr; **Low**.
   - Assign index numbers (`Issue 1`, `Issue 2`, ...).

5. **Write / Append to `REVIEW.md`**:
   - Read existing `REVIEW.md` if present.
   - Append the new session at the end of the file.
   - If no issues are found, output a table indicating:
     `| None | - | Clean | No issues identified in scope | No action required |`

6. **Log to `PROMPTS.md`**:
   - Follow the `log-prompt` skill procedure to append the prompt and file changes (`REVIEW.md`, etc.) to `PROMPTS.md`.

## Example

```markdown
## Code Review: 2026-10-28 18:25:00 - Features/Orders

- **Scope:** `Features/Orders`
- **Total Issues Found:** 2 (0 High, 2 Medium, 0 Low)

### Index & Summary Table

| Index | File:Line | Severity | Category | Problem | Proposed Fix |
|---|---|---|---|---|---|
| [Issue 1](#issue-1-n-plus-1-queries-in-loop) | `Features/Orders/CreateOrder/CreateOrderEndpoint.cs:47` | Medium | Performance & Async | N+1 repository queries in loop | Batch fetch menu items upfront |
| [Issue 2](#issue-2-business-logic-in-endpoint) | `Features/Orders/CreateOrder/CreateOrderEndpoint.cs:15` | Medium | Architecture & CQRS | Business logic in HTTP endpoint | Refactor slice to CQRS command/handler |

### Detailed Findings

#### Issue 1: N+1 Queries in Loop
<a id="issue-1-n-plus-1-queries-in-loop"></a>
- **File:Line:** `Features/Orders/CreateOrder/CreateOrderEndpoint.cs:47`
- **Severity:** Medium
- **Category:** Performance & Async
- **Short Problem:** N+1 repository queries in loop
- **Short Fix:** Batch fetch menu items upfront
- **Context & Impact:** Awaiting `menuItemRepo.GetByIdAsync(...)` inside a `foreach` loop generates multiple individual database lookups per order line, degrading API response times under load.
- **Current Code:**
  ```csharp
  foreach (var line in request.Lines)
  {
    var menuItem = await menuItemRepo.GetByIdAsync(line.MenuItemId);
  ```
- **Proposed Fix:**
  ```csharp
  var ids = request.Lines.Select(l => l.MenuItemId).Distinct().ToList();
  var menuItems = await menuItemRepo.GetByIdsAsync(ids);
  ```

#### Issue 2: Business Logic in Endpoint
<a id="issue-2-business-logic-in-endpoint"></a>
- **File:Line:** `Features/Orders/CreateOrder/CreateOrderEndpoint.cs:15`
- **Severity:** Medium
- **Category:** Architecture & CQRS
- **Short Problem:** Business logic in HTTP endpoint
- **Short Fix:** Refactor slice to CQRS command/handler
- **Context & Impact:** The endpoint directly coordinates 3 repositories, domain validation, and entity construction instead of delegating to an `ICommandHandler`, violating the repository's CQRS architecture standard.
- **Current Code:**
  ```csharp
  private static async Task<Results<...>> Handle(
      CreateOrderRequest request,
      IOrderRepository orderRepo,
      IStudentRepository studentRepo,
      IMenuItemRepository menuItemRepo,
      ILogger<CreateOrderEndpoint> logger)
  ```
- **Proposed Fix:**
  ```csharp
  private static async Task<Results<...>> Handle(
      CreateOrderRequest request,
      ICommandHandler<CreateOrderCommand, CreateOrderResponse> handler)
  {
    var result = await handler.HandleAsync(new CreateOrderCommand(...));
    return result.ToHttpResult();
  }
  ```
```
