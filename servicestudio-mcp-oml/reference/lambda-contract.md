# The full-lambda contract

## In one sentence

The `code` argument you pass to the `applyModelApiCode` MCP tool is a **full
`eSpace => { ... }` lambda — but without the `eSpace.Save(...)` call**.
Service Studio saves the result itself after your lambda returns, to a path it
allocates (earlier releases appended the save to your lambda instead).

> This is the **inverse** of the older contract, which took a bare *body* and
> wrapped it for you. If you have old "body-only" snippets, wrap them in
> `eSpace => { ... }` and drop any `eSpace.Save(...)` line.

## The canonical shape

```csharp
eSpace => {
    var customer = eSpace.Entities
        .OfType<OutSystems.Model.Data.IServerEntity>()
        .Named("Customer");
    customer.Description = "PII";
}
```

That's what you send, as the `code` string ending in `}`.

Three rules worth memorising. Each one is needed by at least one release, and
you can't tell which release you are talking to:

1. **Name the lambda parameter `eSpace`.** Earlier releases appended
   `eSpace.Save(...)` inside your lambda, hardcoded to that name, so any other
   name produced `CS0103: The name 'eSpace' does not exist in the current context`.
2. **End `code` with `}` and nothing after it.** The first release removed the
   **last character**, assuming it was the closing brace, so a trailing newline,
   space or `;` corrupted the wrap.
3. **Don't write `eSpace.Save(...)` yourself.** Service Studio saves to a path it
   owns and reads only that file; yours is redundant.

## What Service Studio does with your code

Current releases forward your `code` unchanged to the sidecar's
`applyModelApiCode` verb, together with the save path. The sidecar compiles and
runs the lambda, auto-arranges the action flows it changed (SKILL.md § "Flow
layout is a completion gate" says what that does and doesn't fix), then saves.
It saves nothing when the lambda throws.

Earlier releases rewrote your lambda so that it saved itself, before the
arrange. The first one dropped your last character and re-closed the lambda
after the save; for `eSpace => { customer.Description = "PII"; }` the sidecar
compiled:

```csharp
eSpace => { customer.Description = "PII"; 
eSpace.Save("C:\\Users\\…\\<runId>-out.oml");
}
```

Later ones wrapped the body in `try { … } finally { eSpace.Save(…); }` instead.
Both forms name `eSpace` (rule 1); the first is why rule 2 exists.

## What the runtime is actually doing

Inside the sidecar, the verb compiles the lambda text **with
`Action<IESpace>` as the expected delegate type**, then invokes the compiled
delegate with the live in-memory `IESpace` loaded from the snapshot the host
wrote. The mutated module is then saved to the path the host allocated. There
is no IPC inside that step — the
eSpace lives in the sidecar process and the lambda mutates it in place.

The host (in Service Studio) and the sidecar talk
over **stdio JSON-RPC**: one child process per call, request in, single
response line out (see [`mcp-session-pointer.md`](mcp-session-pointer.md) and
the architecture notes in `SKILL.md`).

### The `Action<IESpace>` target

The compilation target type is `System.Action<OutSystems.Model.IESpace>` —
passing a non-lambda (e.g. a literal `42`) yields:

```
error CS0029: Cannot implicitly convert type 'int' to 'System.Action<OutSystems.Model.IESpace>'
```

That single error reveals the target type, namespace, and `Action<T>` shape.
You'll rarely see `CS0029` through the MCP host, because it rejects `code` that
isn't an `eSpace => { ... }` block lambda before the sidecar runs.

## What happens with each `code` shape

### Full lambda that mutates `eSpace` — works (this is the contract)

```csharp
eSpace => {
    var customer = eSpace.Entities.OfType<OutSystems.Model.Data.IServerEntity>().Named("Customer");
    customer.Description = "PII";
}
```

It compiles, runs and mutates, and the save persists it. The session pointer
advances; `exceptionMessage` is empty.

### Full lambda that never references `eSpace` — compiles but no-ops

```csharp
eSpace => { var n = eSpace.Name; }
```

This is a valid `Action<IESpace>`. The body executes and the save persists the
**unmodified** eSpace. The response looks clean and the pointer advances — but
the saved OML carries no change. This is the **silent no-op**. Defend against it
by always actually mutating `eSpace`.

### Body-only statements (no `eSpace => { ... }` wrapper) — rejected

```csharp
customer.Description = "PII";
```

Service Studio rejects it before the sidecar runs, with an `INVALID_ARGUMENT`
tool error (`'code' is not valid C#: …` or `'code' must be a full lambda
'eSpace => { ... }' …`; statements ending in `;` get the first, because the C#
check runs first). The first release instead dropped the last character
and appended the save, which left no lambda head and failed to compile. (This
was the *old* contract; it is now inverted.) Fix: wrap your statements in
`eSpace => { ... }`.

### Anything after the closing `}`

A trailing `;` is rejected before the sidecar runs (`INVALID_ARGUMENT`,
`'code' is not valid C#: …`). Later releases accept trailing whitespace, but the
first release stripped the trailing character instead of the brace, leaving the
save **outside** the lambda: a compile error. End the string exactly with `}`.

### Lambda using a name other than `eSpace` — `CS0103` on earlier releases

```csharp
m => { var customer = m.Entities.Named("Customer"); customer.Description = "PII"; }
```

Current releases compile and run it as sent (verified 2026-11-24 on the
oml-tool sidecar). Earlier releases appended `eSpace.Save(...)` inside it, so it
failed with `error CS0103: The name 'eSpace' does not exist in the current
context`. Name the parameter `eSpace` on every release.

### Summary

| `code` shape | Compiles? | Mutates OML? | Response |
|---|---|---|---|
| Full lambda that mutates `eSpace` | Yes | Yes | clean; pointer advances |
| Full lambda that never touches `eSpace` | Yes | No | clean-looking but OML unmodified — **silent no-op** |
| Body-only statements (no wrapper) | No — rejected before compiling | No | `INVALID_ARGUMENT` tool error; pointer unchanged |
| Anything after the closing `}` | Not on every release | No | a trailing `;` is rejected before the sidecar runs (`INVALID_ARGUMENT`); trailing whitespace broke the first release |
| Lambda parameter ≠ `eSpace` | Earlier releases: no (`CS0103`) | Earlier releases: no | earlier releases return an MCP tool error carrying the diagnostics; current ones run it as sent |
| Mentions `Console`, a `System.…` name, reflection, or imports a non-`OutSystems.Model` namespace | No — rejected by the sandbox before compiling | No | MCP tool error naming the offending token (§ "Sandbox" below) |
| Uses C# outside the sidecar's subset: a `for` / `while` loop, `try`/`catch`, a local function, a lambda stored in a variable, a non-allowed static call | No — rejected by the sidecar before compiling | No | MCP tool error with one `restrictionErrors:` line per violation (§ "Sandbox" below) |
| Ends with `throw new Exception("PROBE:" + s)` | Yes | No (by design) | `exceptionMessage` = your text; `validationMessages` still returned; pointer unchanged |

## Why Service Studio does the save

The host owns the output path so it can advance the session pointer
deterministically (see [`mcp-session-pointer.md`](mcp-session-pointer.md)) —
you never name the save destination. The standalone verb does
NOT inject a save; used directly, you write the full lambda **with**
an explicit `eSpace.Save(...)` line. So the only difference between the two
contracts is the save: write the full lambda either way, but omit the save when
going through the MCP `applyModelApiCode` tool.

## The response shape and recovery loop

`applyModelApiCode` returns:

```jsonc
{
  "exceptionMessage":   "",  // runtime error text; non-empty means the code ran and threw, so nothing was saved
  "exceptionStackTrace": "…", // only when the code threw, even with an empty message: up to 20 lines. Earlier releases never send it
  "stdoutOutput":       "",
  "stderrOutput":       "",
  "validationMessages": [],  // ValidationMessage[] — TrueChange errors/warnings against the resulting model
  "mutatedOmlPath":     ""   // path to the saved OML on a clean run; "" when nothing was saved. Hand it to `omlMerge`
}
```

Each `validationMessages` entry carries `id`, `type` (`"Info"` / `"Warning"` /
`"Error"` — capitalised; compare case-insensitively), `message`, `detail`, `ownerKey`, `ownerPath` and `ownerType`. There
is still no `hasValidationErrors` / `validationErrorCount` field, but you no
longer scan text for it — filter on `type` equal to `"Error"`. Runtime failures
surface through `exceptionMessage`, plus `exceptionStackTrace` on current
releases — or, if the sidecar returns a JSON-RPC
error envelope, as an MCP tool error (`OML_TOOL_VERB_FAILURE` /
`OML_TOOL_PROTOCOL_ERROR`). **A compile failure has no result at all** — code
that doesn't compile never runs, so it returns an MCP tool error
(`OML_TOOL_CODE_REJECTED`) whose message carries the diagnostics, one per line
prefixed `compilationErrors:` (or `restrictionErrors:` when the sidecar's C# subset
rejects it, § "Sandbox"). Don't look for them in the result.
A client may show only the message: Claude Code shows `An error occurred invoking
'applyModelApiCode': <message>`, without these code names. Tell errors apart by the
message: a compile error starts
`[-32602] Script compilation failed` (verified 2026-11-24), a C#-subset rejection
`[-32602] Script validation failed`.
The session pointer only advances when the out file was written and
no exception was reported — which is
exactly when `mutatedOmlPath` is populated. **`mutatedOmlPath` alone doesn't
prove the mutation was meaningful**: both a clean run and a silent no-op
(below) populate it, since the save writes a file either way.
Failed attempts keep reads pointed at the last good state.

> **The sixth outcome: a runner process-crash gives you empty everything.** If
> an unsupported API member kills the sidecar, `exceptionMessage` is **empty**,
> `validationMessages` is `[]`, `mutatedOmlPath` is
> `""`, there is no `exceptionStackTrace`, and **`stdoutOutput` is discarded**.
> Nothing you did before the crash
> reaches you. Bisect with one risky member per call; a
> `eSpace => { throw new Exception("PROBE:ok"); }` probe returning `PROBE:ok`
> proves the session is healthy and the fault is in your
> code. See SKILL.md § 3 outcome table for the full treatment and the list of
> known crash members.

| Signal | Cause | Fix |
|---|---|---|
| Tool error mentions `CS0103: The name 'eSpace' does not exist` | An earlier release: the lambda parameter isn't `eSpace`, or body-only code left no `eSpace` in scope | Use a full lambda with the parameter named `eSpace` |
| Tool error mentions `CS1061: 'IESpace' does not contain 'Foo'` | Wrong Model API method / property name | Call `getDataModel` to learn the actual surface; correct the snippet |
| Tool error mentions `CS0201` / other syntax error, `'code' is not valid C#`, or `must be a full lambda` | `code` wasn't a clean `eSpace => { ... }` ending in `}` | Re-check the wrapper, the trailing `}`, and statement validity |
| `exceptionMessage` populated at runtime (e.g. `Named("Foo")` on a missing entity, a wrong cast), or empty with an `exceptionStackTrace` | The lambda compiled but threw | Add a null guard or fix the cast. For a System / referenced entity, `eSpace.Entities` is local-only — resolve via `eSpace.References.Named("(System)")` and cast to the `*Signature` interface (see [`patterns-by-element.md`](patterns-by-element.md) § "FK to a System / referenced entity") |
| Clean response, but a follow-up `get*` doesn't reflect the mutation | The silent no-op — the lambda compiled and ran but never touched `eSpace` | Rewrite so the body actually mutates `eSpace` |
| Tool error `'code' must only reference the OutSystems Model API … (found 'X')` or `Import 'X' is not allowed` | The sandbox rejected the snippet before compiling | Remove `X`: use the typed Model API, the throw-probe instead of `Console`, and fully qualified `ServiceStudio.Plugin.*` types instead of importing them (§ "Sandbox") |
| Tool error with `restrictionErrors: (line,col) error: …` lines | The sidecar's C# subset rejected the snippet before compiling | Rewrite each flagged construct as its row in § "The sidecar's check" says |
| `validationMessages` has a `type: "Error"` entry | Saved-but-invalid — the model compiled and saved but has a TrueChange error | Fix the offending element (often a hard-coded aggregate name that was auto-renamed); see [`patterns-by-element.md`](patterns-by-element.md) |

The recovery is always the same shape: read the response, edit the lambda,
retry. Failed calls don't advance the pointer, so successive attempts resume
from the last-good state without corrupting the input.

## Default imports — what's already in scope

The host prepends 3 UI namespaces to your `imports` before forwarding to the
sidecar:

- `OutSystems.Model.UI`
- `OutSystems.Model.UI.Web`
- `OutSystems.Model.UI.Mobile`

The bundled sidecar additionally pre-imports the core Model API namespaces in
its runner, so these are in scope too:

- `System`, `System.Linq`, `System.Collections.Generic` (so `List<T>`, `Exception`,
  `string.Join`, LINQ work unqualified), `OutSystems.Model`, `OutSystems.Model.Enumerations`,
  `OutSystems.Model.Expressions`, `OutSystems.Model.Factory`,
  `OutSystems.Model.Types`

Other **`OutSystems.Model.*`** namespaces — `OutSystems.Model.UI.Mobile.Widgets`,
`OutSystems.Model.Logic.Nodes`, `OutSystems.Model.Data`, etc. — may be passed via
the `imports` array. **Nothing outside `OutSystems.Model` is accepted** (see
"Sandbox"): write `ServiceStudio.Plugin.NRWidgets.IInput`,
`ServiceStudio.Plugin.RESTService.IRestService`, … fully qualified in the code.

```jsonc
{
  "input": {
    "eSpaceName": "MyModule",
    "code":    "eSpace => { /* ... uses IMobileScreen + a widget ... */ }",
    "imports": ["OutSystems.Model.UI.Mobile.Widgets"]
  },
  "sessionToken": "<token>"
}
```

The host merges your `imports` after the 3 defaults (deduplicated,
case-insensitive). `imports` is required on the wire; `[]` is fine.

## Sandbox

Since the 2026-09 Service Studio builds the host screens every call **before
compiling** (verified live 2026-09-30):

| Rejected | Error | Use instead |
|---|---|---|
| `Console.WriteLine(…)` | `'code' must only reference the OutSystems Model API - direct file, process, environment, reflection, registry, interop, or network access is not allowed (found 'Console')` | the throw-probe below |
| any `System.…`-qualified name (`System.Text.StringBuilder`, `System.Enum.GetNames`, `System.Collections.Generic.List`, `System.Diagnostics…`) | same, `(found 'System')` | the unqualified type (`List<T>`, string concatenation), or the typed enum member from [`../docs/`](../docs/) |
| reflection — `GetProperties`, `GetProperty`, `GetMethod`, `Invoke`, `AppDomain` … | same, `(found '.GetProperties')` | the typed member — see the replacement table below |
| `imports` outside `OutSystems.Model.*` | `Import 'X' is not allowed. Only 'OutSystems.Model' (or one of its sub-namespaces) may be imported.` | fully qualify the type in the code |
| C# 12 collection expressions — `[a, b]`, `List<T> l = [...]` | `'code' is not valid C#: Invalid expression term '['` (the pre-parser targets an older language version) | `new[] { a, b }`; for OutSystems list/record literals use `ExpressionDefinition.Parse("[ { Value: 1, Label: \"a\" } ]")` |
| `ServiceStudio.Model.*` internals | `CS0234` (not referenced) | not reachable — the capability is unsupported |

`obj.GetType().Name` is still allowed (useful to print a node or widget kind). `GetInterfaces()`
passed this screen on 2026-10-01, but the sidecar check below rejects it.

### The sidecar's check (MCP contract 6)

After the host's screen, the sidecar validates the lambda against a C# subset before compiling
(checked against the sidecar on 2026-12-09). Each violation is one line of the
`OML_TOOL_CODE_REJECTED` error:

```
[-32602] Script validation failed with 1 error(s): …
restrictionErrors: (1,23) error: while loops are not allowed.
```

| `restrictionErrors` text | Use instead |
|---|---|
| `for loops are not allowed.` (also `while`, `do`) | `foreach`. For a walk of unknown length, iterate over a list sized to the worst case and `break` when done |
| `local function declarations are not allowed.` | inline the helper, or precompute its results into a `Dictionary` with a `foreach` |
| `Lambda expressions are only allowed as arguments to method calls (e.g., LINQ methods).` | lambdas only inside LINQ or Model API calls such as `ApplyToTextResources`; no `Action<…>` / `Func<…>` variables |
| `Method calls must be on member access expressions.` | call methods as `x.Method(…)`: this also rejects calling a local function or delegate, and `nameof(…)` |
| `Static method calls are not allowed unless explicitly whitelisted.` | interpolation or `+` for `string.Format` / `string.Concat`, `==` for `object.ReferenceEquals`. `string.Join`, `string.IsNullOrEmpty` and `Math.Max` pass |
| `Enumerable.Range is not allowed.` | a `foreach` over the collection you're counting |
| `try/catch blocks are not allowed.` (also `using`, `lock`, `goto`) | check with `if` first; let a real failure surface in `exceptionMessage` |
| `Property 'GetInterfaces' is not allowed on Type. Only [FullName, Name] are permitted.` | `GetType().Name` and `is` checks |
| `Property 'CreateGlobalKey' is not allowed on IModelServices. Only [ParseGlobalKey, ParseKey] are permitted.` | `Services.ModelServices.ParseGlobalKey("<module key>*<element key>")` |
| `Anonymous object creation is not allowed.` | a tuple |
| `Array creation with size specifiers is not allowed.` | `new[] { … }` or a `List<T>` |
| `Expression '…' has type '…' from namespace 'System.Reflection' which is not from an allowed namespace.` | the typed member (table below) |

Allowed and verified the same day: `foreach` with `break` / `continue`, `if`, `switch` statements
and expressions, `throw new Exception(…)`, `is` / `as` patterns, `out var`, tuples, `List`,
`Dictionary`, `HashSet`, `Queue`, `Stack`, LINQ with lambdas, string interpolation and instance
string methods, `ToString()`, `typeof(T).Name`, enum members, `ExpressionDefinition.Parse`, and
typed setters such as `entity.IdentifierAttribute = idAttr`.

### The throw-probe — how to see values now

```csharp
eSpace => {
    var s = "screens=" + string.Join(",", eSpace.MobileFlows.SelectMany(f => f.Nodes).OfType<IMobileScreen>().Select(x => x.Name));
    throw new Exception("PROBE:" + s);
}
```

The response has `exceptionMessage: "PROBE:screens=…"` (verbatim), `mutatedOmlPath: ""`,
the pointer does not move, and **`validationMessages` still lists TrueChange
messages for the in-memory model** — so you can build an edit, throw at the
end, and read what TrueChange *would* say before committing it. Full
template: [`../examples/ProbeModelWithException.cs`](../examples/ProbeModelWithException.cs).

**Probing a referenced module for a block:** filter its flows' nodes with `IMobileBlockSignature`, not
`IMobileBlock`. The local type matches nothing in a referenced module such as `OutSystemsUI`, so the
probe returns an empty list instead of an error. Filter before you read `Name`:
`IMobileFlowNodeSignature` has none.

```csharp
foreach (var b in flow.Nodes.OfType<OutSystems.Model.UI.Mobile.IMobileBlockSignature>()) s += b.Name + ",";
```

### Typed replacements for old reflection recipes (all verified live 2026-09-30)

| Old recipe | Typed replacement |
|---|---|
| `AddStartEndNodes` via `ServiceStudio.Model.API.V1.ModelExtensions` | `action.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>()` and `…IEndNode>()` |
| set `Identifier` by reflection because `IdentifierAttribute =` "crashes" | `entity.IdentifierAttribute = idAttr;` works (server and static entities) |
| leave `IsAutoNumber` alone | `idAttr.IsAutoNumber = OutSystems.Model.Enumerations.AutoNumber.Yes;` |
| set a Link's default text via reflected `Text` | `link.Widgets.OfType<ITextWidget>().First().Text = "Go";` |
| rename an aggregate back via `SetPropertyValue` | `agg.Name = "GetOrders";` |
| `System.Enum.GetNames(typeof(X))` to discover members | read the enum in [`../docs/OutSystems.Model.Enumerations.Generated.cs`](../docs/OutSystems.Model.Enumerations.Generated.cs) (or the plugin enum files) |
| read entity actions via reflection on `EntityActions` | typed `entity.GetAction`, `.CreateAction`, `.CreateOrUpdateAction`, `.DeleteAllAction`, … |

## Mental model

The sidecar is asking *"is this text an `Action<IESpace>`?"*. You answer by
sending a well-formed `eSpace => { <statements> }` ending in `}`; the sidecar
compiles and runs it against the snapshot, and Service Studio has the result
saved. Mutate `eSpace`, end in `}`, skip the save.
