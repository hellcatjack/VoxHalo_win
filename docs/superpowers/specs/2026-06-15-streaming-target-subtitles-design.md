# Streaming Target Subtitle Design

## Problem

The target translation currently refreshes as one combined text block. When a new translation arrives, the whole block is rebuilt, so existing words can shift position. Viewers lose the exact place they were reading, especially when the text wraps or when previous lines are replaced.

The desired behavior is closer to live movie subtitles: completed translation stays visually stable, while the current sentence grows smoothly as new translated text becomes available.

## Goals

- Keep completed target translation lines fixed once they are displayed.
- Show the current target translation as a streaming line that grows without rebuilding the whole subtitle block.
- Preserve the transparent click-through overlay behavior.
- Preserve readability on white or bright backgrounds with the existing text halo treatment.
- Keep the implementation compatible with the current backend event shape, where translation may arrive as complete sentence updates.
- Be ready for true incremental translation if the backend later sends multiple translation updates for the same `sentence_id`.

## Non-Goals

- Do not modify the backend source code under `hellcat@192.168.1.31:/data/Qwen3-ASR`.
- Do not introduce a boxed or opaque subtitle background.
- Do not add a new subtitle editor workflow.
- Do not attempt to retranslate or correct historical translation in the frontend.

## Recommended Approach

Use a fixed-history plus active-line model.

The overlay should render target translation in separate visual regions:

1. Stable target history: completed target translation lines that no longer change.
2. Active target line: the current sentence that may grow as translation updates arrive.
3. Reference source line: smaller source-language context, still allowed to update.

The stable history and active line should be independent WPF bindings. Updating the active line must not replace the stable history string or recreate the whole primary text block.

## State Model

Replace the single `PrimaryText` display concept with structured target text:

- `StablePrimaryLines`: ordered completed target translation lines.
- `ActivePrimaryLine`: the current target translation line.
- `ActiveSentenceId`: the sentence currently being translated.
- `ReferenceText`: the latest source-language reference text.
- Existing language labels and processing state remain unchanged.

The display model may keep a compatibility `PrimaryText` if useful for tests or existing view-model code, but the subtitle window should bind to the structured fields.

## Event Behavior

For `sentence_committed`:

- Create or update the source row.
- Mark the sentence as a candidate active sentence.
- Do not clear stable target history.

For `sentence_translation`:

- If the `sentence_id` is the current active sentence, update only `ActivePrimaryLine`.
- If the `sentence_id` is newer than the current active sentence, finalize the previous active line into `StablePrimaryLines`, then start the new active line.
- If the `sentence_id` belongs to a historical row, ignore it for display unless that row has not yet been shown.
- Multiple translation events for the same `sentence_id` should update only the active line.

For `sentence_updated`:

- If the updated sentence is active, clear or replace only `ActivePrimaryLine`.
- If the updated sentence is already stable, avoid visibly rewriting it. Prefer leaving the stable displayed translation unchanged unless the backend explicitly resets the sentence.

For `sentence_reset`:

- Clear stable lines, active line, and reference text.

For `partial` and `final`:

- Continue updating only `ReferenceText`.
- Do not disturb stable target history.

## Visual Behavior

The subtitle overlay should reserve fixed vertical regions near the bottom of the selected screen:

- Stable history: up to two completed target lines.
- Active line: one current target line, allowed to wrap within its reserved area.
- Reference line: smaller source text below or near the active line.

The active line should use the same general typography as target subtitles, with a slightly softer color or opacity than stable lines. Stable text remains bright white with the black halo. The active line should also retain the halo so it stays readable on bright backgrounds.

The active line can optionally use a light fade-in for newly appended text, but it should not animate the stable history. If animation causes jitter or measurable delay, prefer immediate text updates over decorative motion.

## Reading Stability Rules

- Existing stable lines must not shift horizontally or be replaced during active-line updates.
- Stable history should only move when a sentence is finalized and the history advances.
- Active-line wrapping must not resize the entire overlay. Reserve enough height so the active area can grow within its slot.
- The latest text should appear at the bottom so the viewer's gaze has a predictable anchor.

## Testing

Add unit tests for the state store:

- Multiple translation events for the same sentence update `ActivePrimaryLine` without changing stable history.
- A new sentence finalizes the previous active line into stable history.
- Partial source updates do not alter stable target text.
- Sentence reset clears stable and active target text.
- Historical sentence updates do not rewrite stable displayed translation.

Add view-model tests:

- Structured stable and active properties raise property-change notifications independently.

Add WPF tests:

- Subtitle window exposes separate named elements for stable target history and active target line.
- The window remains transparent, click-through, topmost, and without an opaque background.
- Active-line typography remains smaller enough to fit more text per line than the earlier large subtitle style.

## Rollout

Implement this entirely in the Windows frontend first. With the current backend, the active line may update once per completed translation sentence. If the backend later emits repeated `sentence_translation` updates for the same `sentence_id`, the frontend will already display them as a true stream without further UI restructuring.
