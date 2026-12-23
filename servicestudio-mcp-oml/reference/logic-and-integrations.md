# Logic and integrations beyond basic flows — verified recipes

**Status:** every recipe below was run live through `applyModelApiCode` against a
Reactive O11 module on 2026-09-30 and validated with TrueChange. Several facts were
first reported by the internal `claude-oml-tool` project (a headless builder) and are
kept here only where they reproduced in-process.
**Companions:** [`patterns-by-element.md`](patterns-by-element.md) (entities, actions,
silent renames, screen access), [`model-api-tips.md`](model-api-tips.md) (flow layout).

## Contents

- [SQL (advanced query) nodes](#sql-advanced-query-nodes)
- [For Each](#for-each)
- [Switch](#switch)
- [Excel files](#excel-files)
- [Exception handlers](#exception-handlers)
- [Exposed REST APIs](#exposed-rest-apis)
- [Consuming REST APIs](#consuming-rest-apis)
- [Sending email](#sending-email)
- [Timers](#timers)
- [Site properties](#site-properties)
- [Locales and translations](#locales-and-translations)
- [BPT processes (O11)](#bpt-processes-o11)
- [What TrueChange catches (and what it doesn't)](#what-truechange-catches-and-what-it-doesnt)

## SQL (advanced query) nodes

Fully typed — no reflection. Example: [`../examples/AddServerActionWithAdvancedQuery.cs`](../examples/AddServerActionWithAdvancedQuery.cs).

```csharp
var sql = act.CreateNode<OutSystems.Model.Logic.Nodes.ISQLNode>("GetBigOrders").ConnectedBelow(start);
var p = sql.CreateInputParameter("MinAmount");  p.DataType = eSpace.DecimalType;
sql.SetArgumentValue(p, "MinAmount");                 // the argument slot exists — set it, don't add one
sql.CreateOutput(order);                              // entity or structure; one per output record
sql.Statement = "SELECT {Order}.* FROM {Order} WHERE {Order}.[Amount] >= @MinAmount";
sql.SetMaxRecords(100);                               // optional; an expression, not an int property
```

- **SELECT columns bind to output attributes by position, not by name.** The number of columns
  and their order must match the attributes of each output entity or structure exactly. With
  several outputs, the columns fill them in `Outputs` order. Column aliases (`AS IsActive`) don't
  change the mapping. Prefer `{Entity}.*`. When you select explicit columns into a structure,
  create the structure's attributes in the exact SELECT order, or reorder them
  (`MoveAfterSibling`, [`model-api-tips.md`](model-api-tips.md)).
  **TrueChange does not flag a mismatch** (verified 2026-10-17: aliased columns in swapped order,
  and a SELECT with an extra column, both passed with no message). The mismatch only fails at
  runtime, and opaquely: a published REST method whose SQL swapped a Text and a Boolean column
  returned `500 {"Errors":["Error executing query."]}`, with nothing pointing at column order
  (verified 2026-10-17). Read the order back before you finish:
  `throw new Exception("PROBE:" + string.Join(",", sql.Outputs.SelectMany(o => o.EntityOrStructure.Attributes.Select(a => a.Name + ":" + a.DataType))));`
  → `Name:Text (…),IsActive:Boolean (…)`. Compare it with your SELECT list.
- **The SQL node's list type is `<Structure> Record List`**, not `<Structure> List` (`sql.Type`).
  Assigning `Q.List` to a `<Structure> List` output is fine: the platform inserts an implicit,
  non-visible wrapping conversion, which read-back renders as `Q.List mapTo { }` or as a
  conversion block with `UseImplicitConversion: True` (verified 2026-10-17). That's expected,
  not an error. To assign without a conversion, type the output as the node's own type:
  `output.DataType = sql.Type;`.
- Output rows are addressed as `<Node>.List.Current.<Output>.<Attr>` (e.g. `GetBigOrders.List.Current.Order.Amount`).
- `ISQLInputParameter.ExpandInline` exists for inline (unescaped) parameters — avoid it unless you
  sanitise with `EncodeSql(...)`; it is an SQL-injection vector.
- O11 targets SQL Server/Oracle syntax, not PostgreSQL — don't port ODC SQL snippets verbatim.
- Prefer an aggregate for simple reads; use SQL for things aggregates can't express.

## For Each

```csharp
var loop = act.CreateNode<OutSystems.Model.Logic.Nodes.IForEachNode>().ConnectedBelow(prev);
loop.SetRecordList("GetBigOrders.List");
var body = act.CreateNode<OutSystems.Model.Logic.Nodes.IAssignNode>().ToTheRightOf(loop);
body.CreateAssignment("Total", "Total + GetBigOrders.List.Current.Order.Amount");
loop.CycleTarget = body;        // first node of the body
body.Target = loop;             // last node of the body loops back
loop.Target = end;              // exit path
```

- Address the current row through the list: `<Source>.List.Current…`.
- Optional: `SetStartIndex(...)`, `SetMaximumIterations(...)`.
- In the layout pass, the body goes one column right on the For Each's row ([`model-api-tips.md`](model-api-tips.md) § "The validated layout pass").

## Switch

- Conditions are checked in order and the first one that is true wins: put the most specific first.
- Every condition needs its `Target`; `OtherwiseTarget` is required (TrueChange error
  `InvalidFlow_NoOtherwise` without it).
- A condition's `Label` can only be set after its `Target` (otherwise the call throws).

Full lambda: [`../examples/AddServerActionWithSwitch.cs`](../examples/AddServerActionWithSwitch.cs).

## Excel files

- **Export:** a Record List To Excel node turns a record list into an Excel file. Its output is referenced
  by the node's name (`download.SetFileContent("ProductsToExcel")`, or assigned to a Binary Data output).
  Select at least one column with `AddAttributeSelection("Entity.Attribute")`; a node with none fails validation.
- **Import:** an Excel To Record List node reads a sheet into a list. Its `DataType` is a list of a record
  that names the entity: `eSpace.GetOrCreateListType(eSpace.GetOrCreateAnonymousStructure(new Tuple<string, ITypeSignature>("Product", product)))`.
  Loop over the node's name with a For Each and save each row with the entity's `CreateOrUpdateAction`.

Full lambda: [`../examples/Traditional_ExportAndImportExcel.cs`](../examples/Traditional_ExportAndImportExcel.cs).
To load initial data from an Excel resource on publish (read as `Resources.<Name>_xlsx.Content`, only while
the table is empty): [`../examples/AddInitialDataFromExcelResource.cs`](../examples/AddInitialDataFromExcelResource.cs).

## Exception handlers

```csharp
var h = act.CreateNode<OutSystems.Model.Logic.Nodes.IExceptionHandlerNode>("AllExceptions");
h.Exception = eSpace.AllExceptions;       // or a user / role exception
h.AbortTransaction = false;               // default true: the caller's transaction is rolled back
h.LogError = true;                        // default
var fix = act.CreateNode<OutSystems.Model.Logic.Nodes.IAssignNode>().ConnectedBelow(h);
act.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(fix);   // its OWN End
```

- **The handler's path must end on its own End node.** Pointing it at the main End is a TrueChange
  error: `InvalidFlow_BadErrHandlerPath` ("Flow path of exception handler … can't cross main path")
  plus `InvalidFlow_MalformedAction` ("Ambiguous paths to End").
- Read the message as `<HandlerName>.ExceptionMessage`.
- Show `ExceptionMessage` to the user only for your own user exceptions, whose text is written for
  them. For system exceptions (`DatabaseException`, `AllExceptions`) show a fixed text: their message
  is not written for the end user, and `LogError` already records it.
- `AbortTransaction = true` (the default) rolls back **everything** the request wrote so far, even
  though the flow continues — set it to `false` when the handler is meant to recover.
- Handlers aren't reachable from Start, so the layout pass has to place them separately.
- **The flow's own exception handler** (the `Common` flow's `OnException`) is extended, never
  recreated: add a branch to `common.OnExceptionHandler` and keep the existing ones. Full lambdas:
  [`../examples/Traditional_AddBranchToFlowExceptionHandler.cs`](../examples/Traditional_AddBranchToFlowExceptionHandler.cs)
  (the branch goes to an error screen) and
  [`../examples/Reactive_AddBranchToFlowExceptionHandler.cs`](../examples/Reactive_AddBranchToFlowExceptionHandler.cs)
  (the handler runs in the browser, so the branch shows a message).

## Exposed REST APIs

Typed through the REST-service plugin interfaces (write them fully qualified; `ServiceStudio.Plugin.*`
can't go in `imports`). Example: [`../examples/AddExposedRestApi.cs`](../examples/AddExposedRestApi.cs).

```csharp
var api = eSpace.CreateIntegration<ServiceStudio.Plugin.RESTService.IRestService>("OrdersAPI");
var m = api.CreateAction("GetOrderById");
m.Nodes.ToList().ForEach(x => x.Delete());   // REST methods are created WITH Start + End
m.HTTPMethod = ServiceStudio.Plugin.RESTService.Enumerations.HTTPMethod.GET;   // GET | PUT | POST | DELETE | PATCH
var id = m.CreateInputParameter("Id");       // ReceiveIn defaults to URL (also Header, Body)
id.DataType = eSpace.LongIntegerType;
m.CreateOutputParameter("Order").DataType = order;
// … build the flow from a new Start …
```

- **A new REST method already has a Start and an End.** Adding another Start fails TrueChange with
  `InvalidFlow_TooManyNodes: More than one Start found`. Delete the defaults, or build from the existing Start.
- Service defaults (read back): `BaseURL = "/rest/<Api>"`, `Authentication = None`,
  `HttpSecurity = SSL`, `InternalAccess = No`, `ShowDocumentation = Yes`, `CrossSiteRequests = Allow`.
  **Set `Authentication` deliberately** — the default exposes the API unauthenticated.
- **Don't use `CrossSiteRequests = Restrict` to lock down CORS.** It can be set and TrueChange is
  silent, but it has no runtime effect (verified 2026-10-17: after merge and publish, a request
  with a foreign `Origin` still got `Access-Control-Allow-Origin: *`, preflight included).
  See SKILL.md § 8.
- **Reading exposed APIs back.** `getIntegrations` lists exposed (`IRestService`) and consumed
  (`IRestClient`) REST integrations alike (verified 2026-10-17). To count them by kind, use
  `runQuery` with `query: "Root { Integrations { Name } }"` and
  `executionOptions: { "includeTypeName": true }`. Each entry then carries
  `type_: "RestService"` (exposed) or `"RestClient"` (consumed). `getActionNames` with
  `objectType: "service"` lists *service actions*, not REST methods. The MCP sees only the
  modules open in Service Studio (and their references), so a cross-module count needs each
  module open. To change an existing API, look it up with
  `eSpace.Integrations.OfType<ServiceStudio.Plugin.RESTService.IRestService>().First(s => s.Name == "X")`.
  Calling `CreateIntegration` again makes a renamed copy.
- Callbacks: `api.CreateOnRequestCallback()` / `CreateOnResponseCallback()`; with Basic/Custom
  authentication an `OnAuthentication` flow is available.
- Take identifiers as Long Integer inputs and convert with `LongIntegerToIdentifier(...)`.
- **URL path placeholders** (`/PurchaseOrders/{OrderRef}`) need the matching input
  parameter to be **mandatory**, otherwise TrueChange reports an error. A simple fix is
  to make the parameter an optional **query** parameter instead (verified 2026-10-01).

## Consuming REST APIs

See [`../examples/AddRestClient.cs`](../examples/AddRestClient.cs) (`CreateIntegration<IRestClient>`).
Verified 2026-10-01:
- The base URL property is `BaseURL`. For a base URL that varies by environment, set it in an
  `OnBeforeRequest` callback from a site property (no hard-coded endpoints).
- Structure-typed request/response parameters need **DTO structures owned by the
  client**. Passing structures from elsewhere in the module fails validation, so create
  dedicated structures and map them.

## Sending email

Examples: [`../examples/Reactive_AddServerActionSendEmail.cs`](../examples/Reactive_AddServerActionSendEmail.cs) (Reactive),
[`../examples/Traditional_AddEmailAndSendFromServerAction.cs`](../examples/Traditional_AddEmailAndSendFromServerAction.cs) (Traditional).

- Create the email on a UI flow: `flow.CreateEmail("OrderShipped")`, `SetSubject("\"…\"")`, inputs, body widgets.
- A Traditional email is created with no Preparation; add one with `email.CreatePreparation()`. A Reactive
  email (`IMobileEmail`) has no Preparation at all: pass its data in through inputs, which can be lists.
- **A Traditional email can't take a list input** (setting a list `DataType` on its input is refused). Pass
  the list as JSON text: `JSONSerialize` in the sending action, `JSONDeserialize` in the email's Preparation.
- Send it from a **server action**. A Reactive email uses the node
  `OutSystems.Model.Logic.Mobile.Nodes.ISendEmailNode` (`Email = …` an `IMobileEmail`); a Traditional email
  uses `OutSystems.Model.Logic.Nodes.ISendEmailNode` (`Email = …` an `IWebEmail`; the generated docs omit this
  member, but it binds — verified live 2026-12-23, see
  [`../examples/Traditional_AddEmailAndSendFromServerAction.cs`](../examples/Traditional_AddEmailAndSendFromServerAction.cs)).
  Both take `SetTo`, `SetFrom`, `SetCc`, `SetBcc` and `SetArgumentValue(emailInput, "expr")`.
- TrueChange warns `FlowThemeTooBigForEmails` when the email's flow uses a theme over 14 KB — keep emails
  in a dedicated flow with a light theme.
- If the send can fail, put it in its own action with an exception handler (`AbortTransaction = false`)
  so a mail error doesn't roll back the business transaction.

## Timers

Example: [`../examples/AddTimer.cs`](../examples/AddTimer.cs).

- `eSpace.CreateTimer("X")`, `.Action = serverAction`, `.Schedule` is a **string**:
  `"WhenPublished"` runs on each publish; an **empty schedule means "not scheduled"** (only runs when woken).
  Strings such as `"Every 5 minutes"` are stored as written — check the schedule in Service Studio's
  editor rather than trusting the text.
- `TimeoutInMinutes` defaults to **20**.
- Cron-style **step syntax is rejected**: `*/15 * * * *` fails. Write the minutes out
  in full: `0,15,30,45 * * * *` (verified 2026-10-01).
- If the action has mandatory inputs the timer must set them — TrueChange error
  `ArgumentRequiredExpression: A valid expression must be set for parameter '…'`. Prefer
  input-less timer actions.
- **Wake a timer** with `timer.WakeTimerAction` (`Wake<Timer>`, no inputs), the `Action` of an
  `IExecuteServerActionNode`. It exists as soon as `CreateTimer` returns. **Not
  `timer.TimerActions.Named("Wake<Timer>")`, even though `getServerAction` reads it back that way:**
  `ITimer` has no `TimerActions` (`CS1061`). Verified 2026-12-02, Service Studio 11.55.99.
- **A batch that resumes itself:** set a local `Timeout = AddMinutes(CurrDateTime(), 15)`, below the
  timer's `TimeoutInMinutes`; fetch only what is left (filter on a processed flag); inside the `ForEach`,
  check `Timeout <= CurrDateTime()` and, when true, call `Wake<Timer>` and end. The timer runs again
  and continues where it stopped.

## Site properties

- `eSpace.CreateSiteProperty(isReadOnly: false, name: "ApiKey")`, `.DataType = eSpace.TextType`,
  `.IsSecret = true` for credentials, `SetDefaultValue(...)` for the default.
- A site property with no default is **not** flagged by TrueChange — readers get the type's zero value.
  Always set a meaningful default (except for secrets, which are set per environment).

## Locales and translations

Translations **can** be written per element with `CreateOrUpdateTranslation(culture, id, value)`.
The generated [`../docs/`](../docs/) list it only on the Traditional `IWebScreen` / `IScreenAction`, but
it compiles and works on a Reactive **`IMobileScreen`** and on a Reactive **`ITextWidget`**
(`OutSystems.Model.UI.Mobile.Widgets`). Verified live on 2026-11-16 against a Reactive module. The
translations survived the save, a reload of the working copy, and two `omlMerge`s into the live
module. Example: [`../examples/Reactive_AddScreenTranslations.cs`](../examples/Reactive_AddScreenTranslations.cs).

**Writing**

- Create the locale first: `eSpace.GetOrCreateLocale(OutSystems.Model.Enumerations.Culture.PT_PT)`.
  It is idempotent.
- The `id` is the text-resource name. `eSpace.ApplyToTextResources((owner, id, type, defaultValue) => …)`
  walks every translatable text resource with its owning element, so use it to find ids. It is
  read-only, and listed 178 resources on a near-empty Reactive module, starting with the built-in
  validation messages.
  - A Text widget's id is `"Value"`.
  - A screen title's id embeds a hash of the source text (`TitleExpression.1862713157.1`), so look
    it up instead of hard-coding it. One call on that id creates **two** `ITranslation` objects
    under the screen, because the title is also a `Title` resource. That is expected.
  - Style-class literals (`ValueExpression.<hash>.1`, `Style.<hash>.1`) are text resources too.
    Don't translate them.
- A Reactive screen does **not** implement the Traditional `IWebScreen`. The cast throws
  `Unable to cast object of type 'WebScreen'`, so call the method on `IMobileScreen` directly.
- `LoadTextResources(path)` / `SaveTextResources(folder)` need file access, which the sandbox
  forbids. Use per-element `CreateOrUpdateTranslation` instead.

**Reading**

- **No read tool shows translations.** `getScreen` emits no translation calls, and `getLocales` lists
  only the locale names. To see them, use a throw-probe (§ 1.1 of SKILL.md):
  `eSpace.GetAllDescendantsOfType<OutSystems.Model.ITranslation>()` gives `Culture` and `Value`.
  Each one's `Parent` is a text resource whose `Parent` is the owning screen or widget.

**Removing**

- `ITranslation` is not an `IObject`, so it has no `Delete`. Casting to `IObject` throws.
- Deleting the locale (`locale.Delete()`) removes all its translations.

**Preserving existing translations when editing a screen** (verified 2026-11-16, 5 translations on one screen)

- **Kept:** changing an unrelated property, adding a widget, re-setting the title to the same
  text, moving a translated widget, and the `omlMerge` of all of these into the live module.
- **Kept but stale:** changing a translated Text widget's `Text`. The old translation stays
  attached to the new source text.
- **Lost, silently:** deleting a translated widget and recreating it. TrueChange gives no
  warning. Because `getScreen` doesn't show translations, rebuilding UI from its read-back drops
  every translation on the rebuilt widgets. Edit and move widgets in place. If you must recreate
  one, read its translations first with the probe above and write them back with
  `CreateOrUpdateTranslation`.
- Not yet verified: changing a screen title's text, whose id embeds a hash of that text, and
  translations on Traditional modules.

## BPT processes (O11)

O11 Business Process Technology is authored through `applyModelApiCode` with an API that the generated
[`../docs/`](../docs/) **don't list** (and can't be regenerated, because the generator relies on reflection,
which the sandbox now blocks). Everything below was mapped with compile probes and verified live on
2026-09-30: a Launch-on-Create process with a human activity, an automatic activity and a Yes/No decision
saved with **zero TrueChange errors**. Full example:
[`../examples/AddProcessWithHumanActivity.cs`](../examples/AddProcessWithHumanActivity.cs).

> **Not `eSpace.CreateBusinessProcess`.** That is the ODC Workflows API (`OutSystems.Model.BusinessProcesses.*`)
> and fails on an O11 module with `Process objects can't be children of Module objects`.

### The process

```csharp
var p = eSpace.CreateProcess("ApproveOrder");            // OutSystems.Model.Processes.IProcess; eSpace.Processes lists them
p.LaunchOn.Entity = order;                                // IProcessTrigger
p.LaunchOn.Action = OutSystems.Model.Processes.EntityActionKind.Create;   // None | Create | Update
p.SetDetail("\"Order \" + OrderId");                   // Process Detail (Taskbox); missing = warning ProcessMissingInboxDetail
```

- Members that exist: `Name`, `Label`, `Description`, `Folder`, `Icon`, `Detail` / `SetDetail(expr)`,
  `InputParameters` / `CreateInputParameter(name)`, `LaunchOn`, `OnActivityClose` (an `ICallback` flow),
  `Nodes`, `CreateNode<T>()`.
- Setting a Create/Update trigger **auto-creates the `<Entity>Id` process input** (`OrderId`, mandatory) and
  names the Start node after it ("New Order").
- The model generates **`Launch<Process>`** (output `ProcessId`) on save, and one **`Close<Activity>`**
  action per human activity (input `ActivityId`, output `NextHumanActivityId`). Call them from **server**
  actions. Per claude-oml-tool (runtime behaviour, not re-verified here): *Launch On* **Update** never starts
  an instance — for "on update" call `Launch<Process>` from the updating server action; `Close<Activity>`
  checks no role, so gate the server action that calls it.

### Nodes and wiring

Node types live in **`OutSystems.Model.Processes.Nodes`** (write them fully qualified):
`IStartNode`, `IEndNode`, `IHumanActivityNode`, `IAutomaticActivityNode`, `IDecisionNode`, `IWaitNode`,
`IConditionalStartNode`, `IExecuteProcessNode`, `ICommentNode`, `ISendEmailNode` (base `IProcessNode`).

- **Wire with `node.Targets.Add(next)`** (`ICollection<IProcessNode>`). The `Connected*` helpers **throw**
  (`Node doesn't have a target property`); position with `Below` / `ToTheRightOf` instead. Missing wiring is
  a TrueChange error (`RequiredConnector_In` / `RequiredConnector_Out`).
- Outgoing connectors: `node.Connectors` (`IProcessConnector`: `Source`, `Target`).

| Node | Verified members | Notes |
|---|---|---|
| `IHumanActivityNode` | `Name`, `Label`, `Description`, `Destination` (`IScreenSignature`), `Roles`, `Instructions` (string), `SetUser(expr)` / `User`, `SetDueDate(expr)` / `DueDate`, `Arguments`, `OnReady` / `OnClose` + `CreateOnReady()` / `CreateOnClose()`, `CreateOutputParameter`, `OutputParameters`, `CloseOn`, `Targets` | **Roles default to `Registered`** — add the real role and `Roles.Remove(eSpace.RegisteredRole)`. **Screen inputs:** setting `Destination` creates one argument per screen input; set it with `ha.Arguments.First(a => a.Parameter.Name == "OrderId").SetValue("OrderId")`. (`SetScreenArgumentValue` does **not** work here — it only accepts the ODC `BusinessProcesses` type, `CS1929`.) **`OnReady` / `OnClose` are `null` until created**; `CreateOnReady()` returns an empty flow — add Start and End or TrueChange reports `InvalidFlow_NoStart` |
| `IAutomaticActivityNode` | `Nodes`, `CreateNode<Logic.Nodes.*>()`, `LocalVariables`, `CreateLocalVariable`, `OutputParameters`, `Targets` | **It is a logic flow and ships with its own Start** — reuse it (adding one = `InvalidFlow_TooManyNodes`) |
| `IDecisionNode` | `CreateConnector(name, target)`, `Connectors`, `Nodes` | Creating named connectors **auto-builds the decision flow** (`Start → If → one Outcome per connector`); set the `If` condition (`dec.Nodes.OfType<Logic.Nodes.IIfNode>().Single().SetCondition(…)`). No `Targets` |
| `IWaitNode` | `SetTimeout(expr)`, `Timeout`, `CloseOn`, `Targets` | |
| `IConditionalStartNode` | `StartOn`, `Targets` | |
| `IExecuteProcessNode` | `Process`, `Arguments`, `Targets` | |
| `IStartNode` | `Targets`, `Connectors` | no `Name` member — it is named from the trigger |

- `ICallback` (human-activity `OnReady` / `OnClose`, process `OnActivityClose`) is an action flow:
  `Nodes`, `CreateNode<Logic.Nodes.*>()`, `LocalVariables`, `CreateLocalVariable`. It doesn't exist
  until created (`ha.CreateOnReady()`), and it is created empty — unlike an automatic activity, which
  ships with its own Start.
- Inside process flows the **process inputs are in scope** (e.g. `OrderId` in an automatic activity's
  `SetArgumentValue` or a decision condition).

### Reading processes

- `getSerializedObjectByNameAndType` with `objectType: "OutSystems.Model.Processes.IProcess"` returns the
  process as JSON (nodes, activity flows, decision connectors, generated actions) — the best read tool.
- `runQuery`: `Root { Processes { Name Nodes { … } } }` works; not every node type has `Name`, so select
  fields carefully.
- There is no dedicated `getProcess` code-returning tool.

### Taskbox recipe (from claude-oml-tool, not re-verified in-process)

"My tasks" = `(System).Activity` filtered by `Activity.User_Id = GetUserId() and Activity.Closed = NullDate()`;
role-queued tasks have `User_Id = NullIdentifier()`. Give the task screen an optional `ActivityId` input and
reference `(System)` `Activity` through `eSpace.References.Named("(System)")`.

## What TrueChange catches (and what it doesn't)

In-process TrueChange (the `validationMessages` array and `getValidationMessages`) is the primary
check, and it covers far more than a headless tool gets. Observed 2026-09-30:

| Problem | TrueChange | id |
|---|---|---|
| Action with no Start | Error | `InvalidFlow_NoStart` |
| Two Starts (e.g. REST method defaults + your own) | Error | `InvalidFlow_TooManyNodes` |
| Exception handler path reaches the main End | Error | `InvalidFlow_BadErrHandlerPath`, `InvalidFlow_MalformedAction` |
| Input with no Variable | Error | `RequiredPropertyValue_Property` ("Variable must be set") |
| Input bound to an Identifier / non-basic type | Error | `ExpressionInvalidVariableType` |
| Input type doesn't match the variable (Number on Text) | Error | `CustomObjectError` |
| Button / Link with no On Click | Error | `RequiredPropertyValue_Property` |
| Table Records with no Source | Error | `RequiredPropertyValue_Property` |
| Popup with no Show Popup | Error | `RequiredPropertyValue_Property` |
| Second Binary Data attribute | Error | `InvalidEntity_OneBin` |
| Timer action input not set | Error | `ArgumentRequiredExpression` |
| Process node without incoming / outgoing connector | Error | `RequiredConnector_In` / `RequiredConnector_Out` |
| Process without Detail | Warning | `ProcessMissingInboxDetail` |
| Aggregate with two sources and no join | **Warning only** | `CrossJoinDataSet` |
| Screen only for authenticated users but module has no roles | Warning | `AnonymousAccess_NoPermissionsNoRoles` |
| Email flow theme > 14 KB | Warning | `FlowThemeTooBigForEmails` |
| Silently renamed element (`GetOrder2`, truncated attribute) | **not flagged** — read `.Name` back | — |
| Parameter named like an entity | not flagged | — |
| Site property without default | not flagged | — |
| Nodes stacked on one coordinate | not flagged — the save's auto-arrange at most unstacks them into one column; run the layout pass | — |
| Exposed REST API left with `Authentication = None` | not flagged | — |
| SQL columns in a different order / count than the output attributes (verified 2026-10-17) | **not flagged** — fails at runtime | — |
| Duplicate created by `CreateServerAction` on a taken name (verified 2026-10-17) | not flagged as a duplicate (only `InvalidFlow_NoStart` / unused) | — |
| `CrossSiteRequests = Restrict` on an exposed REST API (verified 2026-10-17) | not flagged | — |
| Widgets created at a Traditional screen's root, beside the Layout block (verified 2026-10-17) | not flagged | — |

Treat the **warnings** above as defects too: a cross join silently multiplies rows, and an agent that only
filters on `Error` will miss it.

### Problems that pass TrueChange but fail at publish or merge (verified 2026-10-01)

- **Multiple cascade paths.** O11 implements the `Delete` delete rule as
  `ON DELETE CASCADE`. Two FK chains with `Delete` that reach the same table cause
  publish to fail with an "Upgrade Error" during the database upgrade. Example:
  `Part → PartInventory → ReorderAlert` plus a direct `Part → ReorderAlert`.
  TrueChange shows 0 errors. Fix: set one of the paths to `Ignore`.
- **`Theme.IconLibrary`** is accepted by the sidecar, but contract 1 builds
  can reject the merge (SKILL.md § 3.1, [`contracts.md`](contracts.md)). Don't set it. Theme stylesheet edits merge and
  publish fine without it; the sidecar's `InvalidIconLibrary` error can be ignored.
- **Expression-type traps that TrueChange does flag, but are easy to hit:**
  - Comparing `Date` with `DateTime`: wrap with `DateTimeToDate(...)`.
  - Assigning `LongInteger` to `Integer`: use `LongIntegerToInteger(...)`.
  - `FormatPercent` takes a different number of arguments than `FormatDecimal`; use
    `FormatDecimal(x, 1, ".", "") + "%"`.
