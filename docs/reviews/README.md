# Independent reviews (protocol §9.5)

Three subagents with no shared context reviewed the repository read-only on 2026-11-20, after the
first green `make ci` on `main` (84f8df6). Their reports are summarised in the files below with
the resolution of every finding.

UI/UX audit, 2026-11-21 (v1.0.1): [ux-audit-2026-11-21.md](ux-audit-2026-11-21.md): 2 high, 5 medium, 5 low; 10
fixed, 2 low left with reasons.

| Review | Verdict before fixes | Findings | Resolved | Justified by ADR |
|---|---|---|---|---|
| [Code](code-review.md) | fix CR-1, CR-2 first | 12 | 12 | 0 |
| [Security](security-review.md) | not ready for untrusted input (WFC DoS) | 9 | 9 | 0 (memory-safety tooling stays in the Linux phase) |
| [Architecture + spec](architecture-review.md) | conditional pass, not ready to release | 13 + 10 spec ambiguities | 19 | 4 (ADR-0013, ADR-0014) |
