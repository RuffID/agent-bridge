# Inline user images in model conversations

## Why
AgentRunner currently treats user photographs as connector-bound opaque state and rejects them before dispatch. Image generation/editing uses a different API and does not solve conversational image understanding.

## What Changes
- Separate unknown token cost from connector-bound provenance.
- Accept validated inline user image parts while retaining all guards for reasoning, compaction, unknown fields and foreign connector state.
- Preserve original images in canonical history and subsequent requests; never invent a local image token estimate.

## Impact
Core content inspection and provenance guards; isolated core and Sub2Api tests. No schema, migration, HTTP transport, retry or compact changes.
