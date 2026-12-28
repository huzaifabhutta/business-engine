# Business Engine

A domain-free engine for shops and restaurants in Pakistan, with business types added as modules. C# on .NET 10. The SDK is at `~/.dotnet/dotnet`.

Read before changing code: `docs/ENGINE.md` (design), `docs/TECHNICAL-REQUIREMENTS.md` (what must be true), `docs/CONVENTIONS.md` (how code is written).

## Working on this repository

**Use the `build-plan` skill before writing, changing or committing any code** (`.claude/skills/build-plan/SKILL.md`). It holds the design questions, review list, tests and commit rules.

- The owner has asked for plans to run one after another without asking, with a local commit for each finished task. Do not push.
- Stop and ask only when no plan can start, an acceptance criterion or the design must change, or something needs money, an account or an outside service.
- Never use `--no-verify`. Tests never contact a real tax authority.
