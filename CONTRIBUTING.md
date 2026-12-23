# Contributing to the OutSystems 11 MCP

This repository distributes a single skill, [`servicestudio-mcp-oml/`](servicestudio-mcp-oml/),
for the OutSystems 11 MCP — packaged for Claude Code (the
optimized path) plus GitHub Copilot via a thin adapter, and Antigravity, Kiro, Codex CLI
and Cursor via their native `SKILL.md`/`AGENTS.md` support. The skill is **content, not
code** — Markdown, C# example snippets, and generated reference files that teach
a coding agent how to drive Service Studio's in-process MCP Server. Apart from the
release tooling in [`release/`](release/) (see [Releases](#releases)), there is no
compiler, no package manager, and no CI pipeline in this repo (the MCP server
itself ships inside Service Studio 11.55.91 and later, and is built elsewhere).

For the MCP contract, the `applyModelApiCode` lambda shape, and the Model API
surface, see `ARCHITECTURE.md` and `servicestudio-mcp-oml/SKILL.md`.
This document covers the human workflow of editing the skill.

## Development Setup

You need the same environment an end user has (see [README.md](README.md) "Getting
started"): Service Studio 11.55.91 or later installed and running with a module open,
the `servicestudio` MCP server registered, and a Claude Code session. That live
setup is the only way to exercise the skill against a real target. If you are
changing a non-Claude adapter, exercise it in that harness too — the per-tool
setup is in [`setup-docs/`](setup-docs/).

There is nothing to install to *edit* the skill — clone the repo and open it in
your editor. The skill runs from wherever Claude Code loads it (`~/.claude/skills/`
or `%USERPROFILE%\.claude\skills\`), so editing the repo copy alone does not change
what a running agent sees.

## Development Workflow

"Testing a change" to the skill means one of two things — the skill content has no
unit-test runner. (The release tooling has its own tests: see [Releases](#releases).)

1. **Manual end-to-end (primary).** Run the installer script from
   [`scripts/`](scripts/) against your local checkout — `bash scripts/install.sh
   --source . `(or` powershell -ExecutionPolicy Bypass -File scripts\install.ps1
   -Source . `on Windows) — to copy your edited` servicestudio-mcp-oml/` into
   your Claude Code skills directory. Start a **new** Claude Code session
   (skills load at session start) and drive a real task against a module open
   in Service Studio. Because the skill only loads at session
   start, restart the session after every reinstall.

2. **Effectiveness eval (when available).** `servicestudio-mcp-oml/effectiveness.yml`
   is a koda skill-effectiveness eval. It measures whether SKILL.md actually
   teaches the contract (full lambda, no `eSpace.Save`, the response shape,
   read-before-write) versus a baseline model with no skill loaded. It runs
   through the external `skill-forge` plugin, not from this repo:

```
   /skill-forge:run-eval skills/servicestudio-mcp-oml/SKILL.md
```

   The header of `effectiveness.yml` documents the direct `python` invocation
   alternative. This eval requires the `skill-forge` plugin to be installed; it is
   not vendored here and there is no runner script in this repository.

**Keep `effectiveness.yml` in sync with the contract.** Its `scenario_*` blocks
assert the specific behaviour SKILL.md teaches (tool names, `includeJson: "Never"`,
the `mutatedOmlPath` signal, the silent-no-op defence). If you change the contract
in SKILL.md or the reference docs, update the matching scenario points.

## Content Standards

**SKILL.md** is the entry point and the only file guaranteed to be read in full.

- The YAML frontmatter `name` and `description` drive skill activation — the
  `description` is what makes Claude load the skill, so it must enumerate the real
  trigger phrases and the main tool names (`applyModelApiCode` and the merge and
  publish tools); the body lists the full catalogue. Edit it deliberately.
- **Mind Kiro's 1024-character cap on `description`.** Claude Code has no equivalent
  limit, so this is the binding constraint on the trigger list, and the current
  description is 1019 characters, 5 under it. A release test fails the PR once the
  folded description is over 1024 UTF-8 bytes; Kiro would reject the skill before any
  other harness complains.
  `name` must also stay lowercase-with-hyphens and match the folder name (Kiro
  enforces this, and so does a release test; Claude Code does not).
- **Keep `metadata.version: 0.0.0-dev` exactly as it is.** The release script writes the
  tag's version in its place, and refuses to build a tag whose `SKILL.md` lacks it, so never
  set a real number here.
- **Tool names are exact.** Use the host's camelCase names verbatim
  (`applyModelApiCode`, `getDataModel`, `omlMerge`, …). The old `oml_`-prefixed
  snake_case names no longer exist — do not reintroduce them.
- Keep SKILL.md a **map, not an encyclopedia.** Deep detail lives in `reference/`;
  SKILL.md links to it (§ 6 "Where to dig deeper"). Do not duplicate a reference
  file's body into SKILL.md.
- Maintain the `## Contents` table of contents when you add or rename a section.

**`reference/`** — one Markdown file per deep-dive topic (lambda contract, session
pointer, per-element patterns, Traditional Web, verb reference, tips). When you add
one, link it from the SKILL.md § 6 table. Cross-reference sibling files with
relative links rather than restating them.

**`examples/`** — each `*.cs` file is a complete `eSpace => { ... }` lambda, usable
verbatim as the `code` argument. Follow the existing convention exactly:
- A one-line `//` comment describing the example at the top.
- Leading `using` directives (these map to the `imports` array — see § 4 of SKILL.md).
- A full `eSpace => { ... }` body with **no `eSpace.Save(...)`** call.
- PascalCase, verb-first filenames grouped by intent (`Add*`, `Change*`), with a prefix for the UI style
  when the code works in only one: `Traditional_` for Traditional Web, `Reactive_` for Reactive and Mobile,
  and no prefix when it works in both (SKILL.md § 5).

**`integration-examples/`** — numbered (`NN-...md`) end-to-end transcripts of an
agent driving the MCP tools. Keep the wire shapes (request/response JSON) accurate
to the current contract; these are the most contract-sensitive files after
`effectiveness.yml`. Link new ones from SKILL.md § 7.

**`docs/*.Generated.cs`** — do **not** hand-edit. These are reflected from the live
`OutSystems.Model.V1` assembly. To regenerate, follow
`generation/README.md`: paste
`generation/generate-web-docs.cs` into `applyModelApiCode` (wrapped as a full
lambda, no save) with a module open. `BuiltinFunctions.Generated.json` is the
OutSystems expression-function catalogue, likewise generated.

**`AGENTS.md` and `.github/` (adapters)** — `AGENTS.md` is the cross-tool
instruction file; `.github/copilot-instructions.md`, `.github/chatmodes/` and
`.github/prompts/` are the Copilot-shaped equivalents. Each restates a condensed
subset of the contract so it is active without the agent opening `SKILL.md`. Treat
them as **derived**: never let one become the place a rule is defined, always have
them defer to `servicestudio-mcp-oml/SKILL.md`, and update all of them whenever the
contract moves (ARCHITECTURE.md T6). Keep them short — the temptation to grow an
adapter into a second SKILL.md is the failure mode to avoid.

Remember that a repo-root instruction file is read both by an agent *using* the
skill and by an agent *editing this repository*. `AGENTS.md` and `CLAUDE.md` each
open by routing the reader to the right file; preserve that routing when editing
either.

**`setup-docs/`** — one Markdown file per harness, written for a human doing setup
(prerequisites, where that client reads its instructions, how to install the skill,
how to register the MCP server, how to verify). They carry the full manual steps:
`scripts/install.sh` / `install.ps1` install for **Claude Code only**, so the other
harnesses are a manual copy and these guides are the primary path, not a footnote.
Named `setup-docs/` rather than `docs/` so it does not collide with
`servicestudio-mcp-oml/docs/` (generated Model API signatures).

**`mcp/`** — MCP client config samples for the harnesses that read config from the
user's **home directory** (Copilot CLI, Antigravity, Codex CLI) and therefore cannot be
configured by a committed file. Claude Code (`.mcp.json`), Copilot in VS Code
(`.vscode/mcp.json`), Kiro (`.kiro/settings/mcp.json`) and Cursor (`.cursor/mcp.json`)
are configured in-repo instead — Kiro and Cursor need no `mcp/` sample for that reason,
though their guides document the global `~/.kiro/settings/mcp.json` / `~/.cursor/mcp.json`
paths for other workspaces. These seven files describe the same server in as many
shapes — mind the `servers` vs `mcpServers` key, Antigravity's `serverUrl` instead of
`url`, Kiro's and Cursor's `url` with **no** `type` field at all, the Copilot CLI's extra
`tools: ["*"]`, and Codex's TOML `[mcp_servers.<name>]` table (the only non-JSON one). If
you change the endpoint, change all seven.

**The port is part of the endpoint.** All seven configs hardcode `41820`, and so do the
setup guides, `AGENTS.md`, `ARCHITECTURE.md`, `README.md` and
`servicestudio-mcp-oml/reference/verb-reference.md`. That is not laziness: no MCP client supports discovering a server's port,
so each one needs a literal URL. It does mean a port change is a repo-wide edit, not a
seven-file one. If Service Studio gains a configurable port or a fallback that walks past
an occupied `41820`, treat the default as *documentation* rather than a guarantee: sweep
`grep -rn 41820`, and keep the per-guide "connection refused on `41820`" troubleshooting
rows pointing at whatever the discovery story turns out to be.

## Pull Request Process

The repository is early — no branch-naming or commit-message convention is
established yet, and `.github/` holds Copilot configuration plus its workflows: the PR
automation, `require-release-label.yml`, `test-release-tooling.yml`, and the release workflows below. Use the standard flow: fork off `main`,
open a PR against `main`, and get it reviewed before merge; CODEOWNERS requests the
`rd-o11-frontend-runtime` team automatically.

Every PR to `main` carries exactly one release label, and the workflow fails until it does:
`major` when the skill would be wrong on an older Service Studio, `minor` when it adds guidance
an older one can live without, `patch` for a fix or rewording, and `skip-release` when nothing
agents read changes (the release tooling, the README, setup docs). Keep changes scoped to the skill content and avoid committing
anything environment-specific (the `.gitignore` covers Visual Studio noise, not
skill files).

When your change alters the MCP/Model API contract, update the affected artifacts
together in the same PR:

- `SKILL.md` and the relevant `reference/` file(s);
- any `integration-examples/` transcript that shows the changed wire shape;
- the matching `effectiveness.yml` scenario points;
- **every harness adapter that restates the contract** — `AGENTS.md`,
  `.github/copilot-instructions.md`,
  `.github/chatmodes/*.chatmode.md`, `.github/prompts/*.prompt.md`. These are
  load-bearing for the non-Claude harnesses (they are what is loaded when nothing
  opens `SKILL.md`), so a stale adapter silently teaches an obsolete contract to a
  whole tool. See ARCHITECTURE.md T6.

**When Service Studio reports a new MCP contract number.** Service Studio states its
contract number on the first line of its server instructions, and its second line points
agents to the public `OutSystems/outsystems11-mcp`, which this repository's `main` syncs to. Move
the skill to a new number in one PR:

- `SKILL.md`'s `description` and § 0, and every adapter, say "written for MCP contract N" word for word:
  Service Studio checks for that phrase;
- [`reference/contracts.md`](servicestudio-mcp-oml/reference/contracts.md) gets a section for the
  previous contract: what it does differently from N, so the skill keeps working with older
  Service Studio releases;
- the README's "Service Studio and skill versions" table gets a row;
- `effectiveness.yml` covers what changed, and the contract-check scenarios (`scenario_28` to
  `scenario_31`) move to the new number: they quote the server instructions or
  `createSessionToken`'s description, and score "written for contract 6".

Merge it **before the Service Studio release that reports N ships**. A Service Studio release
that names no skill version sends agents to `OutSystems/outsystems11-mcp`'s `main`, which only has
what `main` here has synced to it, so keep the notes for older contracts. A Service Studio release
that names a skill version gets only the release it pins: cut the release (see [Releases](#releases))
and bump `OSMcpSkillVersion` in O11IDE's `Directory.Build.props` to it.
Once that release ships:

- put its version in the README table's row for N, and the first version of each other release
  line that picks up N;
- tag the commit that moved the skill to N as `contract-N`, and push the tag. It stays in this
  repository: the sync to `OutSystems/outsystems11-mcp` carries `main` only.

## Releases

The skill is released by version, `vX.Y.Z`, as one zip: on a GitHub Release, and in the
`OutSystems.ServiceStudio.McpSkill` package that Service Studio embeds. Both must be the same
file, since Service Studio names its SHA-256: build the zip once and publish that file to both,
because a rebuild on another machine can compress to different bytes. The tooling is in [`release/`](release/):

- `next_version.py latest` picks the newest `vX.Y.Z` tag from the tags on its input, and
  `next_version.py next vX.Y.Z` gives the next version from the labels of the PRs on its input;
  it prints an empty line when they ask for no release. The first tag is made by hand.
- `build-release.ps1 vX.Y.Z <out>` zips the skill folder as committed at the tag (never the
  working tree), writes the version into `SKILL.md`, and writes the zip's SHA-256 beside it.
- `McpSkill.csproj` packs that zip:
  `dotnet pack release/McpSkill.csproj -p:Version=X.Y.Z -p:SkillZip=<out>/servicestudio-mcp-oml-X.Y.Z.zip`.
  It refuses a zip whose name doesn't match the version.

`test-release-tooling.yml` runs the release tooling's tests on every PR to `main`, so a change that
breaks them fails before a tag exists; a missing `pwsh` or `dotnet` fails it rather than skipping
tests. Two workflows release:

- `tag-on-merge.yml`: on every push to `main`, tags the head with the next version from the
  release labels of the PRs merged since the newest `vX.Y.Z` tag, found through each commit's PR,
  not its message. It does nothing before the first tag, when the head is already released or no
  longer the tip of `main`, or when no PR asks for a release. A commit with no PR, or a PR merged
  without labels, gets a warning.
- `release.yml`: on a `vX.Y.Z` tag, a build job with no secrets runs the tests, builds the zip and
  packs it. A publish job then waits, up to 3 hours, for the sync to bring the tagged commit to
  `main` on `OutSystems/outsystems11-mcp`, tags it there itself, creates the GitHub Release, pushes
  the package to the `ArtifactRepository` feed last, since the feed refuses a version twice, and
  checks that both hold the same bytes. To retry, use "Re-run failed jobs": it publishes the files
  the build job already made. It never replaces a zip already on the Release, and fails if one
  there differs. To run it by hand, pick the tag under "Use workflow from > Tags"; it refuses a
  branch. With `publish` off it only builds and checks; the zip and package are kept as the run's
  artifact.

They need two secrets of their own, each kept in a GitHub environment whose deployment rule lets only the
right ref use it, so no branch can reach them. A repository admin creates both environments:

| Environment     | Deployment rule | Secrets                      |
|-----------------|-----------------|------------------------------|
| `skill-tag`     | `main` only     | `SKILL_TAG_TOKEN`            |
| `skill-release` | `v*.*.*` tags   | `SKILL_PUBLIC_RELEASE_TOKEN` |

`SKILL_TAG_TOKEN` creates tags here (the default token can't, as its tags start no workflow); its
owner must be allowed past the rules that protect tags in this repository.
`SKILL_PUBLIC_RELEASE_TOKEN` creates the tag and the Release on `OutSystems/outsystems11-mcp`, and
its owner must be allowed past the rules that protect tags there too. The feed push uses the
organization secret `SDLC_AZURE_PAT`, the SDLC team's `rd.sdlc.platform` account, which is a Feed
Publisher on `ArtifactRepository`; an engineer's own account only has the collaborator role there,
which can't publish.

Run the tooling's tests with `python -m unittest discover -s release` from the repository root.
The `build-release.ps1` tests need PowerShell 7.3 or later (`pwsh`): they are skipped when `pwsh` isn't installed, and fail on
an older one. The `McpSkill.csproj` tests need `dotnet`, and are skipped without it.

## Useful Commands

| Command | Description |
| --- | --- |
| `claude mcp add --transport http servicestudio http://127.0.0.1:41820/mcp --scope user` | Register the Service Studio MCP server (one-time, per README) |
| `/mcp reconnect servicestudio` | Reconnect the agent to Service Studio if the connection drops |
| `/skill-forge:run-eval skills/servicestudio-mcp-oml/SKILL.md` | Run the effectiveness eval (requires the external `skill-forge` plugin) |
