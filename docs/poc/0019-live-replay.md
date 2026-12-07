# POC 0019: Saved-page replay

Status: Implemented (POC)  
Date: 2026-12-04  
Related: issue #6

## Objective

Replay a saved page stroke by stroke without modifying the page.

## Implemented

- `StrokeReplay` in Core:
  - ordered visible-stroke count
  - next/previous/restart
  - complete state
- Replay page:
  - loads page segments and extracts strokes
  - shows one additional stroke at a time
  - Play/Pause, Previous, Next, Restart
  - speed selector: 0.5x, 1x, 2x
  - progress display
- Page preview has a **Replay** button.

## Not included

- Point-by-point animation.
- Recorded timestamp pacing.
- Editing during playback.

## Test

- Core replay sequencing tests
- UI check:
  ```text
  0 / 23 strokes
  Play -> 3 / 23 strokes
  ```

140 core tests pass.



