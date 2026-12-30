# MCP contracts

Service Studio's MCP server has a **contract number**. It goes up whenever this skill has to
describe something new: a tool added, renamed or removed, an argument or output that changed, or a
field whose meaning changed. This skill is written for one contract, named in
[`SKILL.md`](../SKILL.md) § 0. Use this file when the server reports a different one.

## Which contract the server speaks

The first line of the server's instructions names it:

```
Service Studio <version>, MCP contract 7.
```

The second line says where to get the latest skill (`https://github.com/OutSystems/outsystems11-mcp`)
and when to offer it to the user: when this skill is written for an older contract than the server's.
Install it only if the user agrees. It loads in the next new session.

- **No such line** means contract 1: every Service Studio release from before the number existed.
- **Your client doesn't show the server's instructions?** Some don't. `createSessionToken`'s
  description says the same: `This server speaks MCP contract <N>.`, then the skill pointer. On
  contract 1 it says neither.

## Contract 6

Releases from the first one that reports contract 6 until the first one that reports contract 7.
They work as this skill describes, except that they have no `manageApplication`: applications can't
be created, changed or deleted over MCP there, nor their modules added, moved or deleted. Ask the
user to do it in Service Studio's Applications screen ([`SKILL.md`](../SKILL.md) § 0.2).

## Contract 5

Releases from the first one that reports contract 5 until the first one that reports contract 6.
Service Studio 11.55.102 is the first release that reports contract 5.
Everything in [Contract 6](#contract-6) applies to these builds too, and so does this difference:
they don't check the C# subset in [`SKILL.md`](../SKILL.md) § 1.1, so `for` loops, local functions,
`try`/`catch` and the rest compile there. Code written for the subset runs unchanged on them, so
write it that way on every release.

## Contract 4

Releases from the first one that reports contract 4 until the first one that reports contract 5.
Everything in [Contract 5](#contract-5) applies to these builds too, and so do these differences:

- There is no `omlClone`. When the user asks for a copy of a module, ask them to clone it in
  Service Studio.
- `closeModule` has no `changes: "uploaded"`.
- The refresh tool is named `omlRefreshReferences`, not `refreshReferences`. It takes only
  `eSpaceName`, with no `producers`: it always refreshes every reference of the module and removes
  the references to modules that no longer exist.
- `omlPublish`, `omlRefreshReferences` and `getRoleExceptions` don't declare `sessionToken` in
  their schemas. Send it to them anyway: each rejects a call without it.

## Contract 3

Releases from the first one that reports contract 3 until the first one that reports contract 4.
Everything in [Contract 4](#contract-4) applies to these builds too, and so does this difference:

- **No `searchDependencyElements` or `addDependency`.** A module can't get a new dependency
  over MCP: ask the user to add it in Service Studio (Manage Dependencies), then carry on.
  `omlRefreshReferences` only refreshes the references the module already has
  ([`SKILL.md`](../SKILL.md) § 8).

## Contract 2

Releases from 11.55.99 until the first one that reports contract 3. Everything in
[Contract 3](#contract-3) applies to these builds too, and so do these differences
for secret site properties:

- Reads return the default value of a site property marked as Secret. Never read it out, print it
  or pass it on.
- `omlMerge` merges a change to that default and doesn't name it in `message`. Don't set, change
  or remove it anyway ([`SKILL.md`](../SKILL.md) § 3.1).
- Marking a site property as Secret keeps its default value in the module, and `message` doesn't
  say so. Call `SetDefaultValue(null)` before you set `IsSecret = true`, as the properties pane
  clears it too, and tell the user the default was removed.

## Contract 1

Every release from 11.55.91 until the first one that reports a contract. Everything in
[Contract 2](#contract-2) applies to these builds too. They don't all have the same tools, so
**check the live tool list** before relying on one, and where a tool's live description differs
from this skill, trust the description. They come in three tool sets:

| The server advertises | Builds | What differs from contract 2 |
| --- | --- | --- |
| `listApps` | **Early contract 1 builds**: before 11.55.98.65437 | Everything in [Early contract 1 builds](#early-contract-1-builds) |
| `listOpenModules` and `searchApps`, but no `openModule` | From 11.55.98.65437 | No way to open or close a module: ask the user to open it in Service Studio |
| `listOpenModules`, `searchApps`, `openModule` and `closeModule` | From 11.55.99.65452 | The module tools work as this skill describes, plus reference rows (see below) |

Three read tools are missing on the older builds: `getDataExposure` before 11.55.94.65313,
`getObjectByCompoundKey` before 11.55.97.65389 and `getReferrers` before 11.55.99.65457. A tool
the server doesn't list is not a result: without `getReferrers`, tell the user the usage could not
be checked, never that nothing uses the element.

What to do with each tool set: [`module-discovery.md`](module-discovery.md) § "Which tools your
Service Studio has".

On any contract 1 build, a merge that sets `Theme.IconLibrary` can fail with *"Update Service
Studio to merge the module. The feature Theme Icon Library is not supported in this version."*
Never set it ([`SKILL.md`](../SKILL.md) § 3.1).

On any contract 1 build, `listOpenModules` (`listApps` on early builds) can also return rows
with `isReference: true`. They are other modules Service Studio has loaded, not the open module's
references: don't use them.

### Early contract 1 builds

Where this skill says "early contract 1 builds", it means these:

- `listApps` lists the open modules, with its rows under `apps` instead of `modules`.
- Pass a row's `tabId` as `eSpaceName` when rows carry one, and its `name` when they don't.
- There is no `searchApps`, `openModule` or `closeModule`: ask the user to open the module in
  Service Studio.
- `omlPublish` on a module that isn't open fails with *"Module 'X' is not open in Service Studio.
  Open it before calling omlPublish."* instead of `MODULE_NOT_LOADED`.
