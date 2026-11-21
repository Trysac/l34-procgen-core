# ADR-0006 — The procedural algorithms are published under MIT · `revisable-por-miguel`

- Status: accepted (revisable-por-miguel) · Date: 2026-11-20

## Context
Doc 27b §2 left open whether opening the algorithms subtracts value from the paid kits
(R27-P01 Unity, R27-P09 Unreal). The wave-2 instruction (§2.7) resolved it: algorithms MIT, the
paid part is the engine integration.

## Decision
Everything in this repository is MIT. The boundary with the paid kits is strict: the core knows
nothing about engines, scenes, prefabs or tiles — it returns data. No kit file lives here.

## Consequences
- Dungeon Architect shows that integration (editor, placement, art, previews) is what sells.
- If Miguel reverses the decision, R4 §11 already describes the fallback: keep the spec and the
  C++/WASM build public, move the C# implementation to the private R27-P01 repository.
