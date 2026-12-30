# MCP tool reference

Service Studio runs an **in-process MCP server** over HTTP at
`http://127.0.0.1:41820/mcp`. It does not start automatically — the user starts
it from Service Studio, on demand — and every connection is then gated behind
a per-connection user-consent prompt. A connection attempt before the user has
started it fails with `ConnectionRefused`. **Tool names are camelCase, with no
`oml_` prefix.**

Tools fall into four buckets:

- **Native host tools** that act on the live Service Studio session directly:
  `createSessionToken`, `listOpenModules`, `searchApps`, `openModule`, `omlClone`,
  `closeModule`, and the host-only `startOmlEditSession` / `endOmlEditSession` /
  `omlReset` / `omlMerge` / `refreshReferences` / `omlPublish`.
- **Sidecar-backed read tools** — `getDataModel`, `getScreen`, `runQuery`,
  `getValidationMessages`, … Each one reads the edit session's working copy when one is
  open, and otherwise a snapshot of the open module at
  `%TEMP%\ServiceStudio.MCPServer\<runId>-in.oml`. It runs the bundled sidecar and returns
  the result. One child process per call. Outside an edit session, don't call them in
  parallel on one module: see [`../SKILL.md`](../SKILL.md) § 2.
- **In-process reads of the live module**: `getReferrers` and `getDataExposure`. They read the
  module open in Service Studio, never the edit session's working copy, so they miss unmerged
  applies: run them before editing or after `omlMerge`. They take no snapshot, so they are safe
  in parallel. Neither takes `includeJson`.
- **The write tool** `applyModelApiCode`, which works the same way but needs an edit
  session, injects the save, and advances the working copy on success.

The sidecar verb name equals the MCP tool name (each tool class sets
`VerbName = McpToolNames.<X>`). The host injects `omlPath` (the snapshot, or the
session-pointer path) into every sidecar call, so the agent never threads OML
paths between calls (see [`mcp-session-pointer.md`](mcp-session-pointer.md)).

> **Source of truth:** `Host/McpToolNames.cs` for the names, and each
> `Tools/*.cs` class for its input record + description. Keep this reference in
> sync with those files.

## Session token and the `input` envelope

Verified live against Service Studio 11 on 2026-09-30.

1. **`createSessionToken`** `{ clientName?: string }` — call it **once, at the very
   start of the agent session, before any other tool**. Service Studio shows the user
   an approval dialog naming `clientName`; once approved, the result text is the
   token. Keep it for the whole session. Losing the connection or repeating
   `initialize` does **not** invalidate it — reuse it; only a genuinely new agent
   session requests a new one.
2. **Every other tool takes `sessionToken` as a top-level argument** (the schema also
   tags it `x-mcp-header: SessionToken`). A call with no token, or a token this
   server didn't issue, is rejected. **Send it on every call.**
3. **Every tool except `listOpenModules` wraps its own arguments in `input`:**

```jsonc
{ "input": { "eSpaceName": "MyModule", "includeJson": "Never" }, "sessionToken": "<token>" }   // getDataModel
{ "sessionToken": "<token>" }                                                                // listOpenModules (listApps on early contract 1 builds)
```

The old flat shape (`{ "eSpaceName": …, … }` at top level) no longer deserializes.

## `eSpaceName`

**Every tool except `createSessionToken`, `listOpenModules`, `searchApps` and
`openModule` takes a required `input.eSpaceName:string`**: the `tabId`, `key` or
`name` of a `listOpenModules` row with `isOpen: true`, tried in that order. Prefer the
`tabId`. A key or name open in several tabs fails with `MODULE_AMBIGUOUS` (the message
lists each candidate's `tabId`); a value that matches no open module fails with
`MODULE_NOT_LOADED`. Early contract 1 builds take the `name` from `listApps`. Details:
[`module-discovery.md`](module-discovery.md). To keep
the Args columns below scannable, neither `eSpaceName` nor the `input` / `sessionToken`
envelope is repeated in every row — assume they're always there.

## HTTP transport

Any standard MCP client (Claude Code, the Antigravity IDE / CLI, Copilot, Kiro,
Codex CLI, Cursor) negotiates all of this for you. Read this section only if you are posting to the
endpoint with a **raw HTTP client** — which you would do solely to work around a
broken harness tool wrapper (see the ⚠️ note in
[`../SKILL.md`](../SKILL.md#common-mistakes)).

- **`Content-Type: application/json`** on every POST.
- **`Accept` must list both content types** — `application/json,
  text/event-stream`. The endpoint answers **HTTP 406** if either is missing.
  Responses arrive as SSE: parse the `data: {…}` line.
- `initialize` → server `outsystems-studio`. Its response carries **no
  `Mcp-Session-Id` header** (verified 2026-09-30); authorization is the session
  token, not a transport session. Send `notifications/initialized`, then call
  `createSessionToken` once.
- **Persist the token across processes, not just in memory.** If you drive the
  endpoint from one-shot shell / `curl` invocations, every call is a fresh process,
  so an in-memory token dies when the script exits and you would prompt the user
  again. Write it to a file and read it back at the top of every script. Keep that
  file in the OS temp dir (alongside `%TEMP%\ServiceStudio.MCPServer\`) — **not** in
  the user's repository: it is an authorization token.
- **On rejection, request a new token once** — a token goes stale when Service
  Studio restarts or the user revokes the agent. Don't loop re-sending a dead token,
  and don't request a new token unconditionally on every call.
- Pass your **own real client identity** as `clientName` (and in `initialize`'s
  `clientInfo`). The approval dialog names the client, so the user must be
  approving what is actually calling them.

## `includeJson`

The **code-returning read tools** (those whose input record is
`GetModelObjectCodeInput` or `GetModelObjectByNameCodeInput`) declare a
**required** `includeJson` field with values `"Never"`, `"Always"`,
`"IfReferenced"`. **But the host overwrites it to `"Never"` before
calling the sidecar**, so the value you send is effectively ignored — yet the
field must be present or the MCP call fails to deserialize. **Always pass
`"Never"`.**

The name-list tools (`get…Names`), `listOpenModules`, `searchApps`, `openModule`,
`omlClone`, `closeModule`, `runQuery`, `getValidationMessages`, `omlReset`, and `omlMerge` take
**no** `includeJson`.

## Write tool — `applyModelApiCode`

General-purpose mutate-via-C#. Pass a **full `eSpace => { ... }` lambda
without** `eSpace.Save(...)`; Service Studio saves the result itself to a path it
allocates (earlier releases appended the save to your lambda). See
[`lambda-contract.md`](lambda-contract.md).

**Args:**

- `input.eSpaceName` (string, required) — an open module's `tabId`, `key` or `name` from
  `listOpenModules` (see "`eSpaceName`" above).
- `code` (string, required) — a full `eSpace => { … }` lambda ending in `}`.
  No `eSpace.Save(...)`. Parameter must be named `eSpace`.
- `imports` (string[], required; `[]` is fine) — extra namespaces, **`OutSystems.Model`
  or its sub-namespaces only**; anything else is rejected with `Import 'X' is not
  allowed`. The host prepends `OutSystems.Model.UI`, `OutSystems.Model.UI.Web`,
  `OutSystems.Model.UI.Mobile` and dedup-merges your additions; the sidecar also
  pre-imports `System`, `System.Linq` and the core Model API namespaces. See
  [`../SKILL.md`](../SKILL.md) § 4 and § 1.1 (sandbox).

**Cap:** after 20 saves without a merge that returns `merged: true` (the limit is a Service Studio
setting; the error names it), the call fails with `UNMERGED_ADVANCE_CAP_REACHED` before your code
runs. Merge, then carry on: the count resets on `merged: true` or when the session ends. See
[`../SKILL.md`](../SKILL.md) § 3.

**Response:**

| Field | Type | Meaning |
|---|---|---|
| `exceptionMessage` | string | Runtime error text; non-empty means the code compiled and ran but threw, so nothing was saved |
| `exceptionStackTrace` | string | Only when the code threw, even with an empty message: up to 20 lines. A trace with an empty `exceptionMessage` is a throw, not a runner crash. Earlier releases never send it |
| `stdoutOutput` | string | Captured stdout (your code can't write to it — `Console` is sandboxed out; use the throw-probe) |
| `stderrOutput` | string | Captured stderr — host log lines such as `[oml-tool][Information] Action Flow auto arrange completed`, printed only when the snippet changed a flow. That arrange only clears colliding nodes; it doesn't lay out the flow (SKILL.md § "Flow layout is a completion gate") |
| `validationMessages` | `ValidationMessage[]` | TrueChange errors/warnings against the resulting model. Non-empty does NOT mean the save failed — filter on `type` equal to `"Error"` |
| `mutatedOmlPath` | string | Path to the saved OML on a clean run; `""` when nothing was saved. Pass to `omlMerge` (the default closing step) |

Each `ValidationMessage`:

| Field | Type | Meaning |
|---|---|---|
| `id` | string | Identifier of the validation rule |
| `type` | string | `"Info"`, `"Warning"` or `"Error"` (capitalised — compare case-insensitively) |
| `message` | string | Short description |
| `detail` | string | Long form |
| `ownerKey` | string | Key of the element the message is about |
| `ownerPath` | string | Readable path to that element |
| `ownerType` | string | That element's kind |

There is still **no** `hasValidationErrors` or `validationErrorCount` field, but
you no longer scan text for it — filter `validationMessages` on
`type` equal to `"Error"`. Runtime failures
surface through `exceptionMessage`, plus `exceptionStackTrace` on current
releases (or as an MCP tool error such as
`OML_TOOL_VERB_FAILURE` if the sidecar returned a JSON-RPC error envelope).
**There is no `compilationErrors` field** — code that doesn't compile never
runs, so it returns an MCP tool error (`OML_TOOL_CODE_REJECTED`) carrying the
diagnostics instead of a result, one per line prefixed `compilationErrors:` (or
`restrictionErrors:` when the sidecar's C# subset rejects it). The session pointer advances only when the out
file was written and no exception was reported.

## Read tools

The code-returning reads return a **string** of Model API C# code (the same
dialect you emit into `applyModelApiCode`'s `code` — pattern-match it). The
name-list reads return a **string** of JSON. `runQuery`, `getValidationMessages`,
`listOpenModules` and `searchApps` return structured objects.

### Data model & structures

| Tool | Args | Returns |
|---|---|---|
| `getDataModel` | `includeJson:"Never"` | Entities defined here + entities reachable through references |
| `getStructures` | `includeJson:"Never"` | All structures and their attributes |

### Logic & events

| Tool | Args | Returns |
|---|---|---|
| `getActionNames` | `objectType:"client"\|"server"\|"service"` | JSON array of `{Name, Description, IsReferenced}` for the module's actions, including those inside folders, plus referenced ones (`IsReferenced: true`) |
| `getServerAction` | `objectName`, `includeJson:"Never"` | One server action with its flow nodes |
| `getClientAction` | `objectName`, `includeJson:"Never"` | One client action |
| `getServiceAction` | `objectName`, `includeJson:"Never"` | One service action |
| `getEvents` | `includeJson:"Never"` | Global events defined in this module |
| `getEventHandlers` | `includeJson:"Never"` | Global event handlers |
| `getTimers` | `includeJson:"Never"` | Timers defined in this module |
| `getIntegrations` | `includeJson:"Never"` | Integrations (REST / SOAP / SAP), both exposed (`IRestService`) and consumed (`IRestClient`), as creation code (verified 2026-10-17) |

> The parameter is `objectType` (not `actionType`); it comes from the sidecar's
> `GetModelObjectNameByTypeInput` record.

### UI (Reactive / Mobile)

These UI reads are **Mobile-bound** in the sidecar (they walk
`eSpace.MobileFlows`) and return empty / "not found" on Traditional modules —
use the `*Traditional` variants below when the module's `moduleType` is `"Traditional"`
or `"TraditionalLibrary"`.

| Tool | Args | Returns |
|---|---|---|
| `getScreenNames` | — | JSON array of screen names |
| `getScreen` | `objectName`, `includeJson:"Never"` | One screen with layout, widgets, screen actions. Leaves out aggregate `OnAfterFetch` handlers: read them with a throw-probe |
| `getWebBlockNames` | — | JSON array of web-block names |
| `getWebBlock` | `objectName`, `includeJson:"Never"` | One web block |
| `getThemeNames` | — | JSON array of theme names |
| `getTheme` | `objectName`, `includeJson:"Never"` | One theme |
| `getEmailTemplateNames` | — | JSON array of email-template names |
| `getEmailTemplate` | `objectName`, `includeJson:"Never"` | One email template |
| `getExternalSiteNames` | — | JSON array of external-site names |
| `getExternalSite` | `objectName`, `includeJson:"Never"` | One external site |

### UI (Traditional Web variants)

Local variants that walk `eSpace.WebFlows` and bind to the Web interfaces.
The single-object variants return **Model API C# code** (same dialect as the
Reactive/Mobile verbs). `getExternalSite*Traditional` bind to the
fully-qualified `OutSystems.Model.UI.Web.IExternalSite` (both Mobile and Web
namespaces define an `IExternalSite`).

| Tool | Args | Returns |
|---|---|---|
| `getScreenNamesTraditional` | — | JSON array of screen names (with `UIFlow`) |
| `getScreenTraditional` | `objectName`, `includeJson:"Never"` | One Traditional screen as Model API code |
| `getWebBlockNamesTraditional` | — | JSON array of web-block names |
| `getWebBlockTraditional` | `objectName`, `includeJson:"Never"` | One web block as Model API code |
| `getThemeNamesTraditional` | — | JSON array of theme names (no `UIFlow`) |
| `getThemeTraditional` | `objectName`, `includeJson:"Never"` | One theme as Model API code |
| `getEmailTemplateNamesTraditional` | — | JSON array of email-template names |
| `getEmailTemplateTraditional` | `objectName`, `includeJson:"Never"` | One email template as Model API code |
| `getExternalSiteNamesTraditional` | — | JSON array of external-site names |
| `getExternalSiteTraditional` | `objectName`, `includeJson:"Never"` | One external site as Model API code |

### Configuration / metadata

| Tool | Args | Returns |
|---|---|---|
| `getSettings` | `includeJson:"Never"` | App settings (a.k.a. SiteProperties — see `model-api-tips.md`). A secret one comes back without its default value (see [`../SKILL.md`](../SKILL.md) § 3.1) |
| `getRoleNames` | — | JSON array of role names |
| `getRole` | `objectName`, `includeJson:"Never"` | One role |
| `getRoleExceptions` | `includeJson:"Never"` | Role-related exceptions |
| `getUserExceptions` | `includeJson:"Never"` | User-defined exceptions |
| `getException` | `objectName`, `includeJson:"Never"` | One exception by name |
| `getResourceNames` | — | JSON array of resource names |
| `getResource` | `objectName`, `includeJson:"Never"` | One resource |
| `getImageNames` | — | JSON array of image names |
| `getImage` | `objectName`, `includeJson:"Never"` | One image |
| `getScriptNames` | — | JSON array of JavaScript script names |
| `getScript` | `objectName`, `includeJson:"Never"` | One script |
| `getLocales` | `includeJson:"Never"` | Locales configured for the module (names only, no translated values; see [`logic-and-integrations.md`](logic-and-integrations.md) § "Locales and translations") |

### State (per-session storage)

| Tool | Args | Returns |
|---|---|---|
| `getClientVariables` | `includeJson:"Never"` | Client variables (per-session client-side storage) |
| `getSessionVariables` | `includeJson:"Never"` | Session variables (per-session server-side storage) |

### Query / validation / serialization

| Tool | Args | Returns |
|---|---|---|
| `runQuery` | `query:string` (ModelQL; starts with `Root { … }`, selection sets mandatory; e.g. `Root { ServerActions { Name } }`. `Screens` is **not** a field on `Root`, despite the example in the tool description — query screens as `MobileFlows { Name Nodes { Name } }` or `WebFlows { Name Nodes { Name } }` (verified 2026-10-17). Inside `Nodes`, select through an inline fragment (`Nodes { ... on WebScreen { Name } }`): selecting `Name` directly fails on node types with no `Name` (`GoToDestination`). A field the schema doesn't have fails the whole query with `Schema is not configured correctly to fetch field 'X' from type 'Y'`, which names only the first unknown field. Introspection (`__schema`, `__type`) is not available: check field names in [`../docs/`](../docs/) (`grep` the interface) instead of guessing. `runQuery` is the only read tool that returns the audit fields `CreatedBy` / `LastModifiedBy` / `LastModifiedDate` / `LastMergedBy` / `LastMergedDate` (SKILL.md § 2, "Who changed it"; verified 2026-11-27). Large selections return big JSON: prefer `examples/ProbeModuleInventory.cs` for a whole-module inventory), optional `executionOptions.includeTypeName:bool` | `QueryESpaceOutput` — matching model elements as JSON |
| `getValidationMessages` | optional `filter:string[]` (subset of `["info","warning","error"]`; empty/null = all; returned `type`s are capitalised) | `{ validationMessages: ValidationMessage[] }` — TrueChange validation against the current pointer |
| `getSerializedObject` | — | Raw JSON serialization of an object |
| `getSerializedObjectByKey` | `objectKey:string` | Object fetched by key, serialized as JSON |
| `getSerializedObjectByNameAndType` | `objectName:string`, `objectType:string` (fully-qualified model interface, e.g. `OutSystems.Model.Data.IServerEntity`) | Object fetched by name+type, serialized as JSON |
| `getObjectByCompoundKey` | `objectCompoundKey:string` (an object address, e.g. `/NRWebFlows.15JknNSso0m4DVQpt5JV6w/NodesShownInESpaceTree.p6XvuJYzsUGg8zneWK7lbg/Widgets.fNPE_tNqcUiapRRopGTB3g`, a widget) | The object as **Model API code**, not JSON. For objects with no tool of their own (a screen action, or a widget, variable, aggregate or node inside a screen, block or action); a key for something that has its own tool (a screen, block, role, server, client or service action…) is better read with that tool |
| `getReferrers` | `name:string` (the element's name; a nested target is a path such as `Entity.Attribute` or `Owner/Name`), `type:string` (the element's kind, e.g. `entity`, `serverAction`, `screen`, `attribute`, `aggregate`; or `compoundKey`, with `name` = a referrer's own `compoundKey`, to query again from it) | `{ referrers: [{ name, kind, compoundKey, location }], count }` — every reference to the element found in **this module**, empty when nothing in it uses it (a Public element can still be used by other modules). `compoundKey` is rarely null. A `name` that matches several elements fails and lists each candidate with its compound key: query again with `type: "compoundKey"` |
| `getDataExposure` | optional `includeServerSide:bool` (default `false`: only sources on screens and blocks; `true` adds server-side aggregates and session variables), optional `includeSources:bool` (default `true`; `false` returns only `distinctAttributes`, `count` and `unresolvedCount`) | `{ byEntity: [{ entity, sources }], ungroupedSources, count, distinctAttributes, unresolvedCount }` — the aggregates, SQL queries, data actions and variables that expose data, grouped by source entity; `ungroupedSources` holds variables and sources with no resolved entity. A non-zero `unresolvedCount` means `distinctAttributes` may be incomplete; a source with `resolutionFailed: true` and every SQL query (only its output entities are reported, not the selected columns) need a manual review. For an audit pass `includeServerSide: true`: the default leaves out the aggregates and SQL queries inside server actions, yet a server action that a client action calls sends its outputs to the browser |

> `getValidationMessages` replaces the old
> `oml_get_true_change_errors_and_warnings`.

> **`getReferrers`' `compoundKey` is a machine address, not for display.** Pass it to
> `getReferrers` (`type: "compoundKey"`) or `getObjectByCompoundKey`, and show the user
> the `location` instead. With no `compoundKey`, use `name` and `location`.

## Native host tools

| Tool | Args | Returns |
|---|---|---|
| `createSessionToken` | `clientName?` (top level, no `input`) | the token string — call once per agent session (see "Session token" above) |
| `listOpenModules` | only `sessionToken` | `{ modules: [{ key, tabId, isSelected, name, kind:"eSpace", version, description, isOpen, moduleType }] }` — one row per open tab. `key` is the module's own key, stable across reopens; `tabId` names the tab; `isSelected` marks the tab in front of its window. `moduleType` ∈ `Reactive`, `Mobile`, `Traditional`, `ReactiveLibrary`, `MobileLibrary`, `TraditionalLibrary`, `Service`, `Unknown` (see [`../SKILL.md`](../SKILL.md) § 4.1). **Early contract 1 builds call it `listApps`** and return the rows under `apps` |
| `searchApps` | optional `input: { search?, application?, moduleType?, environment? }` | `{ environment, apps: [{ key?, name?, modules: [{ key, name, moduleType, lastChangedBy?, lastChangedAt?, isOpen, tabIds? }] }], hasMore, message }` — the modules of the environment Studio is logged in to, open or not, grouped by application. At most 50 modules, as whole applications; `hasMore` + `message` name what was left out. Narrow, don't page. `ENVIRONMENT_REQUIRED` when Studio's windows are logged in to several environments and no `environment` was passed: ask the user which one. `NOT_LOGGED_IN` / `SERVER_REQUEST_FAILED` on other failures ([`module-discovery.md`](module-discovery.md)) |
| `openModule` | `input: { moduleKey, environment?, waitSeconds? }` (no `eSpaceName`) | `{ status: "opened"\|"alreadyOpen"\|"opening"\|"notOpened", message, module?, inNewWindow? }` — opens a module `searchApps` lists, by its key, in a new tab without moving the developer. Pass the `environment` you passed to `searchApps`, if any; without it, several logged-in environments fail with `ENVIRONMENT_REQUIRED`. `module` is the tab's `listOpenModules` row: pass `module.tabId` as `eSpaceName`. On `opening`, call again with the same `moduleKey` and `environment`. Only for a module the user's request names ([`module-discovery.md`](module-discovery.md)) |
| `omlClone` | `input: { eSpaceName }` | `{ cloned:bool, message, module?, inNewWindow? }` — clones an open module into a new module named `CloneOf<name>`, in a new tab; nothing is saved or published. `module` is the clone's `listOpenModules` row: pass `module.tabId` as `eSpaceName`, since every clone of a module gets the same name. `cloned: false` with no `module` when nothing was cloned, such as for a protected module, which the developer has to clone in Service Studio. Contract 5. Only when the user asks for a copy ([`module-discovery.md`](module-discovery.md)) |
| `closeModule` | `input: { eSpaceName, closeEmptyWindow?, waitSeconds? }` | `{ status: "closed"\|"closing"\|"notClosed", message, changes?: "saved"\|"uploaded"\|"discarded", emptyWindow?: "closed"\|"leftOpen" }` — closes a tab this session opened with `openModule` or `manageApplication`, or created with `omlClone`; refuses any other. Unsaved changes make Studio ask the developer; on `closing`, `message` says what Studio is waiting for: call again with the same `eSpaceName`. Pass `closeEmptyWindow` only with the user's answer, after it asked ([`module-discovery.md`](module-discovery.md)) |
| `manageApplication` | `input: { operation, appKey?, moduleKey?, targetAppKey?, name?, description?, primaryColor?, iconPath?, templateKey?, moduleName?, moduleType?, environment? }` | `{ status: "done"\|"blocked"\|"chooseTemplate", message, application?: { key, name, kind, environment }, module?, templates?: [{ key, name, kind, description, recommended }] }` — from contract 7. Creates, changes and deletes applications and their modules as the Applications screen does. `operation` is `create`, `edit`, `delete`, `addModule`, `deleteModule`, `moveModule`, `setHomeModule` or `unsetHomeModule`, and takes only its own arguments (`INVALID_ARGUMENT` otherwise, for a `primaryColor` that isn't `#RRGGBB`, such as `#1068EB`, and for an `iconPath` that isn't a PNG, JPG or GIF on this computer of at most 512 KB and 4096 x 4096 pixels). `create` without `templateKey` changes nothing and returns `chooseTemplate`. `blocked` changes nothing; `MCP_PERMISSION_DENIED` when the user's roles have "Change with OutSystems MCP" off; `SERVER_REQUEST_FAILED` when the server refuses; `ENVIRONMENT_REQUIRED` as for `searchApps`. `module`, when present, is a `listOpenModules` row. Only on explicit user request (see [`../SKILL.md`](../SKILL.md) § 0.2) |

> **`searchModel` was removed** from the MCP host (no cross-element substring
> search tool exists anymore). Find elements by name via the matching
> `get*Names` list tool (or `getDataModel`/`getStructures`) and filter
> client-side, or write a targeted `runQuery` query instead.

## Host-only tools

| Tool | Args | Returns |
|---|---|---|
| `startOmlEditSession` | `eSpaceName:string` | `{ started:true }` (verified 2026-11-19). Checks out a working copy of the module; required before `applyModelApiCode`. Fails with `An OML edit session is already started for this module. Call endOmlEditSession before starting a new one.` when one is open (see [`../SKILL.md`](../SKILL.md) § 2.1). Fails with `MODULE_BUSY` when another operation on the module, such as `addDependency`, is still running after 30 seconds: call it again once that finishes |
| `endOmlEditSession` | `eSpaceName:string` | `{ ended:true, discardedChanges:bool }` (verified 2026-11-19). Deletes the working copy; `discardedChanges:true` means edits applied after the last merge were thrown away, unrecoverably. Fails with `No OML edit session is started. Call startOmlEditSession first.` when none is open |
| `omlReset` | `eSpaceName:string` | `{ discardedChanges:bool, eSpaceName:string }` — throws away that module's unmerged chain and ends its edit session; `discardedChanges:false` means there was none and nothing was done (not a failure; an open session stays open). The discarded OML stays on disk, but `omlMerge` refuses it because it is no longer the tracked working copy, so a reset can't be undone. `MODULE_NOT_LOADED` if no open module matches `eSpaceName`, `MODULE_AMBIGUOUS` if several do. The response's `eSpaceName` is the module's name, whichever of `tabId`, `key` or `name` you passed (see [`mcp-session-pointer.md`](mcp-session-pointer.md)) |
| `refreshReferences` | `eSpaceName:string`, optional `producers:string[]` | `{ message, hasErrors:bool, hasWarnings:bool, unmatchedProducers?:string[] }` — without `producers`, refreshes every reference of the **live** module to its latest version (Manage Dependencies → Refresh All) and removes references to modules that no longer exist; with it, refreshes only the references to those producers and removes nothing, and `unmatchedProducers` lists the names that match no reference (names match ignoring case; an empty list fails with `INVALID_ARGUMENT`). When the references cannot be read from the server, `message` says the refresh failed. Does not add new dependencies. Named `omlRefreshReferences`, without `producers`, on contract 4 and earlier. Call it outside an edit session: with unmerged edits it ends the session like `omlReset` and those edits are lost, and with none the session's working copy keeps the old references (see [`../SKILL.md`](../SKILL.md) § 3.2) |
| `searchDependencyElements` | `eSpaceName:string`, optional `producer:string` (a key or an exact name), optional `textFilter:string` (the element name contains it, ignoring case) | `{ status:"ok"\|"blocked"\|"failure", message, hasMore:bool, modules:[{ name, key, referencesThisModule:bool, elements:[{ name, key, kind, isReferenced:bool }] }] }` — read-only. The modules the open module can reference, with their public elements. It reads the server and the **live** module, not the edit session, and takes no `includeJson`. At most 200 elements come back: `hasMore:true` means the list was cut short, so narrow it with `producer` or `textFilter`. See [`../SKILL.md`](../SKILL.md) § 3.3 |
| `addDependency` | `eSpaceName:string`, `producer:string` (a key or an exact name), `elements:string[]` (keys or exact names, at least one) | `{ status:"added"\|"nothingToAdd"\|"blocked"\|"failure", message, added, alreadyReferenced, notPublic, missing, incompatible, alsoAdded, circularWarning:string, hasErrors:bool, hasWarnings:bool }` (verified 2026-11-30) — adds a reference to the **live** module in one undoable step, with no dialog. Needs the write permission the user grants in the MCP Server dialog (`blocked` until then). Call it outside an edit session: with one open, or with unmerged changes, it fails with `OML_EDIT_SESSION_ALREADY_STARTED`. Elements the added ones depend on (for example a structure used as an input type) are imported with them and listed in `alsoAdded`; elements this kind of module is not allowed to reference are listed in `incompatible`. A name that no public element has fails with `INVALID_ARGUMENT` and adds nothing. See [`../SKILL.md`](../SKILL.md) § 3.3 |
| `omlPublish` | `eSpaceName:string` | 1-Click Publish of the live module, waits for the result → `{ published:bool, status:"success"|…, reason:string, messages:["Uploading","Compiling","Deploying","Done"] }` (verified 2026-10-03, 16 s for a small module). The module must be open in Service Studio, otherwise it fails with "Module 'X' is not open in Service Studio". Needs the user's "allow automatic merge and publish" permission in the MCP Server dialog; while it is withheld it returns at once with `{ published:false, status:"blocked", reason:"Publishing requires a write permission the user has not granted. …", messages:[] }` and publishes nothing (verified 2026-10-03). **Only on explicit user request.** |
| `omlMerge` | `eSpaceName:string`, `mutatedOmlPath:string` | `{ merged:bool, message:string }` — merges the supplied OML into the named module and blocks until that resolves. It **doesn't end the edit session or reset its working copy**: later applies build on it and are merged the same way. Always check `merged` to verify the merge completed; on `true` the change is already in the module, except a secret site property's default (see [`../SKILL.md`](../SKILL.md) § 3.1), so don't re-call with the same path. Pass the `mutatedOmlPath` returned by the last successful `applyModelApiCode`; it's the default closing step (see [`mcp-session-pointer.md`](mcp-session-pointer.md)). When the user reviews the merge, Studio brings the module's tab to the front so the Compare-and-Merge window shows |

> **The merge mode is the user's, not yours.** Whether `omlMerge` opens the
> Compare-and-Merge window for the user to review or accepts the changes with no
> dialog is a Service Studio setting. There is no argument for it.
>
> **Envelope note.** Like every tool except `listOpenModules`, these take their arguments
> inside `input` — e.g. `{ "input": { "eSpaceName": …, "mutatedOmlPath": … }, "sessionToken": … }`.

## Common usage pattern

When responding to a "modify the OML to do X" request:

0. **Once per session:** `createSessionToken`, then send every call as `{ "input": {…}, "sessionToken": … }`.
   **Per module:** pick its `tabId` from `listOpenModules` and pass it as `eSpaceName`; if
   the module isn't open, see [`module-discovery.md`](module-discovery.md).
1. **Read the existing state** with the matching read tool (`getDataModel`,
   `getScreen`, …). Output is C# in the dialect you'll emit. Pass the required
   args (`includeJson:"Never"`, `objectName` for single-element reads).
2. **Pattern-match** against that C# to see how existing elements are
   constructed (entity types, key minting, attribute setup, node placement).
3. **Compose a full `eSpace => { … }` lambda** (no save). The
   [`../examples/`](../examples/) files are already in exactly this shape —
   full `eSpace => { … }` lambdas with no `eSpace.Save` — so you can use one
   verbatim as `code` and lift its `using` directives into `imports`.
4. **Call `startOmlEditSession`** once for the module, then **`applyModelApiCode`**
   with `code` (+ any non-default `imports`). Don't pass `omlPath` — the host
   injects it.
5. **Inspect the response:**
   - `exceptionMessage` populated, an `exceptionStackTrace`, or an MCP tool
     error → runtime issue; fix and retry; the pointer didn't advance.
   - An MCP tool error carrying `compilationErrors:` lines (no result at all) →
     syntax / wrong API name; fix and retry; the pointer didn't advance.
   - Empty `exceptionMessage`, no `exceptionStackTrace`, a non-empty
     `mutatedOmlPath` and no `type: "Error"` in `validationMessages` → the
     pointer advanced; the next read reflects your change.
   - `validationMessages` has a `type: "Error"` entry → saved-but-invalid;
     fix it.
   - Clean response **but a follow-up read doesn't show your change** → the
     silent-no-op trap (lambda never referenced `eSpace`). See
     [`lambda-contract.md`](lambda-contract.md).
6. **Re-read** the modified state to confirm the mutation landed (the pointer
   makes this transparent — same tool, same args).
7. **Finalise with `omlMerge`:** after the last successful `applyModelApiCode`,
   call `omlMerge` with its `mutatedOmlPath` to bring the change into the module
   — the default closing step of any mutating task. Check `merged` in the
   response. Skip only when nothing was saved
   (`mutatedOmlPath: ""`), the task was read-only, or the user asked you to
   discard the changes. See
   [`mcp-session-pointer.md`](mcp-session-pointer.md).
8. **Call `endOmlEditSession`** once the last merge returned `merged: true`, or to
   discard the changes the user doesn't want.

The recovery loop in step 5 is the dominant teaching signal — see
[`../integration-examples/02-recovery-from-compile-error.md`](../integration-examples/02-recovery-from-compile-error.md).
