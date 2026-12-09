---
description: Compatibility entry point for /devspark-site-audit.
---

## Prompt Resolution

This SpecKit entry point delegates to the current `/devspark-site-audit` workflow.
Determine the current git user by running `git config user.name`.
Normalize to a folder-safe slug: lowercase, replace spaces with hyphens, strip non-alphanumeric/hyphen chars.

Read and execute the instructions from the **first file that exists**:
1. `.devspark.work/{git-user}/commands/devspark.site-audit.md` (personalized override)
2. `.devspark.work/commands/devspark.site-audit.md` (team customization)
3. `.devspark/defaults/commands/devspark.site-audit.md` (stock default)

## User Input

$ARGUMENTS

Pass the user input above to the resolved prompt.
