---
description: Compatibility entry point for /devspark-discover-constitution.
---

## Prompt Resolution

This SpecKit entry point delegates to the current `/devspark-discover-constitution` workflow.
Determine the current git user by running `git config user.name`.
Normalize to a folder-safe slug: lowercase, replace spaces with hyphens, strip non-alphanumeric/hyphen chars.

Read and execute the instructions from the **first file that exists**:
1. `.devspark.work/{git-user}/commands/devspark.discover-constitution.md` (personalized override)
2. `.devspark.work/commands/devspark.discover-constitution.md` (team customization)
3. `.devspark/defaults/commands/devspark.discover-constitution.md` (stock default)

## User Input

$ARGUMENTS

Pass the user input above to the resolved prompt.
