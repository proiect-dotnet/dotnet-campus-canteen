---
name: log-prompt
description: Logs a user prompt and a structured summary of file modifications (status, concise description of changes) into PROMPTS.md. Use when asked to "log this prompt", "record prompt in PROMPTS.md", "document prompt result", "add prompt to PROMPTS.md", or invoked via /log-prompt.
---

# Log Prompt Skill

This skill records user prompts and their execution outcomes (specifically a table of files created, modified, or deleted with concise summaries of the changes) into `PROMPTS.md` at the root of the repository.

## Purpose

Maintain an audit trail of prompts and their concrete file changes directly in `PROMPTS.md`. Each entry captures the exact prompt, the date/time, a table summarizing modified files, and any verification performed.

## When to Use

Use this skill when:
- Asked to log or record a prompt into `PROMPTS.md`.
- Completing a task where prompt recording is requested or required.
- Running `/log-prompt` (with or without an explicit prompt string).

## Obsidian & Markdown Compatibility Rules

> [!IMPORTANT]
> **Avoid angle bracket placeholders (`<placeholder>`):**
> Never use angle bracket placeholders like `<this_syntax>`, `<example>`, `<tag>`, or `<variable>` in log entries, templates, titles, or descriptions. While GitHub renders some of them, Obsidian (and standard Markdown parsers) interprets unescaped angle brackets as HTML tags, which corrupts or strips content and breaks rendering. Always use square brackets (e.g. `[YYYY-MM-DD HH:mm:ss]`, `[Short Title]`, `[file_path]`, `[Description]`) or backticks instead.

## Entry Format

Entries must be appended to the **end** of `PROMPTS.md` using the following structure:

```markdown
### Prompt Log: [YYYY-MM-DD HH:mm:ss] - [Short Title]

- **User Prompt:**
  > [Exact verbatim user prompt]

- **Summary:** [A concise 1-3 sentence summary presenting what changed, why, and key highlights of the work.]

- **Result / Changes:**

| File | Status | Description |
|---|---|---|
| `[file_path]` | Created / Modified / Deleted / Renamed | [Concise summary in 5-15 words explaining what changed] |

- **Verification:** [Verification steps performed, e.g., build status, tests run, or checks performed]
```

### Skill Evolution (Feedback & Iterations)

When a prompt modifies or refines a skill in response to user feedback:
1. Prefix the title with `[Skill Evolution]`, e.g. `### Prompt Log: [YYYY-MM-DD HH:mm:ss] - [Skill Evolution] [Title]`.
2. Add a `- **Type:** Skill Evolution` bullet.
3. Add a `- **Skill Evolution:**` section detailing:
   - **Feedback Received**: The exact critique or request from the user.
   - **Gap Identified**: What was missing, unclear, or incorrectly handled previously.
   - **Skill Change**: What rule, instruction, or checklist was added or updated to prevent recurrence.
4. Include a `- **Summary:**` bullet presenting the evolution and overall impact.

Example:
```markdown
### Prompt Log: [YYYY-MM-DD HH:mm:ss] - [Skill Evolution] [Title]

- **User Prompt:**
  > [Exact verbatim user prompt]

- **Type:** Skill Evolution
- **Skill Evolution:**
  - **Feedback Received:** [User feedback]
  - **Gap Identified:** [Root cause/gap in the previous version]
  - **Skill Change:** [Rule/guideline updated in SKILL.md]

- **Summary:** [Brief presentation of what changed in the skill.]

- **Result / Changes:**

| File | Status | Description |
|---|---|---|
| `[file_path]` | Modified | [Description] |

- **Verification:** [Checks performed]
```

### Table Column Rules

1. **`File`**: Use the repo-relative file path in backticks (e.g. `` `.claude/skills/log-prompt/SKILL.md` ``).
2. **`Status`**: One of `Created`, `Modified`, `Deleted`, or `Renamed`.
3. **`Description`**: A concise, factual summary (5–15 words) explaining *how* and *why* the file changed. Avoid generic phrases like "updated code"; describe the specific functionality or structure changed.
4. **Table Alignment & Positioning**: The Markdown table **MUST** start at column 0 (do not indent under `- **Result / Changes:**`) and **MUST** be separated from preceding and following content by an empty line. Indenting a table inside a bullet list prevents Markdown parsers from rendering it as a table.
5. **Ignore `PROMPTS.md`**: **Always ignore `PROMPTS.md`** when compiling the changed files table. Because `PROMPTS.md` is the log file being modified by the logging action itself, listing it in every entry is redundant. Never include `PROMPTS.md` in the `Result / Changes` table.

## Step-by-Step Procedure

1. **Identify the Prompt**:
   - If an explicit prompt is provided as an argument (e.g., `/log-prompt "[prompt]"`), use that text.
   - If no prompt argument is provided, extract the verbatim text of the immediate user prompt that triggered the current task.

2. **Inspect File Modifications**:
   - Run `git status --short` or `git diff --stat` to identify all changed files.
   - **Filter out `PROMPTS.md`**: Disregard changes to `PROMPTS.md` from the list.
   - Separate remaining files by status:
     - `??` / `A` &rarr; `Created`
     - `M` &rarr; `Modified`
     - `D` &rarr; `Deleted`
     - `R` &rarr; `Renamed`
   - Include any newly created files that are currently untracked if they are part of the prompt's deliverables.
   - If no files were changed besides `PROMPTS.md` (e.g. read-only question, analysis, or prompt logging only), output a single row:
     `| None | - | Analysis / Answer provided with no project file modifications |`

3. **Write Overall Summary / Presentation**:
   - Write a concise 1-3 sentence summary presenting the overarching changes, the motivation, and key outcomes. This provides a high-level overview before readers inspect the individual files in the table.

4. **Formulate Descriptions**:
   - For each changed file, inspect the diff (`git diff [file]` or examine the newly created file) to write an accurate, concise explanation of the change.

5. **Capture Verification Details**:
   - Note automated checks (e.g., `dotnet build` succeeded, unit tests passed) or manual checks performed.

6. **Append to `PROMPTS.md`**:
   - Read the current content of `PROMPTS.md`.
   - Ensure the file ends with a blank line.
   - Append the new entry at the very end of the file.
   - Never overwrite, delete, or reorder existing sections.

7. **Verify Output**:
   - Confirm table formatting is valid markdown and properly aligned.

## Example

```markdown
### Prompt Log: 2026-10-28 17:41:12 - Convert Orders to CQRS

- **User Prompt:**
  > `/cqrs convert GetOrders to a query`

- **Summary:** Converted the GetOrders slice from a fat endpoint into a CQRS query with a dedicated handler, delegating database queries to IOrderRepository and registering the handler in HandlerExtensions.

- **Result / Changes:**

| File | Status | Description |
|---|---|---|
| `Features/Orders/GetOrders/GetOrdersQuery.cs` | Created | Defined query record carrying optional studentId filter |
| `Features/Orders/GetOrders/GetOrdersHandler.cs` | Created | Handled query execution via IOrderRepository with Result return type |
| `Features/Orders/GetOrders/GetOrdersEndpoint.cs` | Modified | Delegated HTTP GET request handling to GetOrdersHandler |
| `Features/HandlerExtensions.cs` | Modified | Registered GetOrdersHandler as scoped service |

- **Verification:** `dotnet build` succeeded (0 warnings, 0 errors). Runtime endpoint returned 200 OK.
```
