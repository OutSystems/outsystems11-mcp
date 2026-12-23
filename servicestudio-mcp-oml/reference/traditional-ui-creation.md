# Traditional Web — creating UI (screens, blocks, widgets, data fetch)

Companion to [`traditional-patterns.md`](traditional-patterns.md) (which covers *reading* and
*mutating existing* Traditional Web UI) and to [`../SKILL.md`](../SKILL.md) § 4.1. This file is
the **recipe book for *creating* Traditional Web UI** through `applyModelApiCode`: web
screens, web blocks, widget trees, the Preparation + Aggregate data-fetch flow, ListRecords
binding, and the client-side `JavaScript` hook.

Interface signatures for every type used here live in
[`../docs/OutSystems.Model.UI.Web.Generated.cs`](../docs/OutSystems.Model.UI.Web.Generated.cs)
and
[`../docs/OutSystems.Model.UI.Web.Widgets.Generated.cs`](../docs/OutSystems.Model.UI.Web.Widgets.Generated.cs).
For a full worked screen, see
[`../examples/Traditional_AddWebScreenWithListRecords.cs`](../examples/Traditional_AddWebScreenWithListRecords.cs).

> **Re-verified 2026-10-03** on a live Traditional module, under the sandboxed contract (throw-probe,
> nothing saved): `CreateScreen`, `SetTitle`, container / text / expression / link widgets,
> `CreatePreparation` + aggregate, `IListRecordsWidget.SetSourceRecordList` / `SetEmptyMessage`,
> `OnClick.Destination` and `IsFrequentDestination` (which clears the `DisconnectedDestination`
> warning) all work as written. An unqualified `CreateWidget<ITextWidget>()` bound to the
> Reactive/Mobile type and failed with **CS0311**, so fully qualify Web widget types.

> **Applies to Traditional only.** Call `listOpenModules` first; these recipes apply when `moduleType` is
> `"Traditional"` or `"TraditionalLibrary"`. For Reactive / Mobile, use
> [`patterns-by-element.md`](patterns-by-element.md) (`eSpace.MobileFlows`, `IMobileScreen`,
> `screen.CreateScreenAggregate(...)`, `ServiceStudio.Plugin.NRWidgets.*`).

> **All snippets below are the statements that go inside the lambda.** Wrap them in
> `eSpace => { ... }` when you send them as the `code` arg, with no `eSpace.Save(...)` (Service
> Studio saves for you). See [`lambda-contract.md`](lambda-contract.md).

> **Security (SKILL.md § 9):** `applyModelApiCode` runs with the host's
> privileges. Use these recipes only against modules you own.

## Read this first — the two compile errors that block Traditional widget creation

### CS0104 — `ITextWidget` is ambiguous (Mobile vs Web). Always fully-qualify widget types. {#widget-namespace-collisions}

Traditional widgets live in `OutSystems.Model.UI.Web.Widgets`, but the host's default imports
(SKILL.md § 4) also bring `OutSystems.Model.UI.Mobile` into scope, and **several widget names
exist in *both* namespaces**: `ITextWidget`, `IContent`, `IIfWidget`, `IIfBranchWidget`,
`IPlaceholderWidget`, `IPlaceholderContentWidget`. A bare `ITextWidget` therefore fails:

```
CS0104: 'ITextWidget' is ambiguous between
'OutSystems.Model.UI.Mobile.Widgets.ITextWidget' and 'OutSystems.Model.UI.Web.Widgets.ITextWidget'
```

**Prophylaxis — do both:**

1. **Always write the fully-qualified Web type** in `CreateWidget<T>`, e.g.
   `CreateWidget<OutSystems.Model.UI.Web.Widgets.ITextWidget>()`. The uniquely-named widgets
   (`IContainerWidget`, `IExpressionWidget`, `ILinkWidget`, `IListRecordsWidget`, …) are not
   ambiguous, but qualifying *all* of them is the safe, copy-pasteable habit.
2. **Do NOT add `using OutSystems.Model.UI.Mobile.Widgets;`** (or pass it in `imports`) inside a
   Web body — it makes the collision worse, not better.

This is the same class of dual-interface trap as `IExternalSite` (which exists in both Mobile and
Web) — see the existing note in
[`traditional-patterns.md`](traditional-patterns.md#externalsite--the-special-case-dual-interface-gotcha).
Logic-node types have a sibling clash (`IStartNode`/`IEndNode`); keep them fully-qualified too —
see [`model-api-tips.md`](model-api-tips.md).

### CS0311 — `CreateWidget<T>` needs `T : IWebWidget`, not the Reactive widget

`IWebScreen` / `IWebBlock` / `IContainerWidget` all expose
`CreateWidget<T>() where T : OutSystems.Model.UI.Web.Widgets.IWebWidget`. Passing the Reactive
container interface fails:

```
CS0311: 'ServiceStudio.Plugin.NRWidgets.IContainer' cannot be used as type parameter 'T' …
no implicit reference conversion to 'OutSystems.Model.UI.Web.Widgets.IWebWidget'
```

Use the Traditional widget interfaces from
[`../docs/OutSystems.Model.UI.Web.Widgets.Generated.cs`](../docs/OutSystems.Model.UI.Web.Widgets.Generated.cs).

### Don't emit Reactive-only constructs on Traditional

Traditional Web has **no** "On Scroll Ending" event, no OutSystems UI patterns, no client
actions, and no client-side JavaScript *logic node*. Emitting them does not error loudly — the
request **silently degrades**. Equivalents on Traditional:

| Reactive intent | Traditional equivalent |
|---|---|
| `List` + On Scroll Ending infinite scroll | `IListRecordsWidget` (free-form rows) or `ITableRecordsWidget` (columns, recipe 5b — built differently) + classic paging (RichWidgets `List_Navigation` block driven by the aggregate's `StartIndex`/`MaxRecords`) |
| JavaScript node in a client action | `IWebScreen.JavaScript` string (recipe 6), or an `IExpressionWidget` with `EscapeContent = false` |
| `screen.CreateScreenAggregate(...)` | screen/block **Preparation** flow with an aggregate node (recipe 4) |
| Message node (`IMessageNode`) in a screen action | RichWidgets `Feedback_Message` server action (`MessageText`, `MessageType`) |

## Recipe 1 — Create a Web screen

`eSpace.WebFlows.Named(...)` returns `IWebFlow`, whose `CreateScreen` returns `IWebScreen`
directly (no cast). `SetTitle` takes an **OutSystems expression string** — a literal title needs
inner quotes.

```csharp
var plansFlow = eSpace.WebFlows.Named("PlansFlow");
var screen = plansFlow.CreateScreen("PostFeed");
screen.SetTitle("\"News Feed\"");   // expression string: literal text is double-quoted
```

> If you obtained the flow as `IUIFlow` (e.g. via a broader query), `CreateScreen` returns the
> base `IScreen` — cast it: `var screen = (IWebScreen)flow.CreateScreen("PostFeed");`.

### A new screen already has a Layout — build inside its `MainContent`

`CreateScreen` returns a screen that **already contains one `IWebBlockInstanceWidget`**: the
module's Layout block (verified 2026-10-17). In the template tested, its placeholders were
`Header | Menu | Breadcrumbs | Title | Actions | MainContent | Footer`. Put your content
inside the placeholder, not on the screen root:

```csharp
var layout = screen.Widgets.OfType<OutSystems.Model.UI.Web.Widgets.IWebBlockInstanceWidget>().Single();
var main = layout.PlaceholdersContent.Single(p => p.Placeholder.Name == "MainContent");
var container = main.CreateWidget<OutSystems.Model.UI.Web.Widgets.IContainerWidget>();
```

`screen.CreateWidget<…>()` adds a widget **beside** the Layout instance, outside every
placeholder, and TrueChange says nothing about it. At runtime that content renders **after the
footer**, and the page's `MainContent` area stays empty, so the screen looks blank (verified
2026-10-17 on a published screen). Don't add a second Layout instance either.
A page heading belongs in the layout's `Title` placeholder, which the theme styles as the page
title. Everything else the user asked for goes in `MainContent`, and nothing goes at the screen root.
Placeholder names come from the module's layout block. If `MainContent` isn't there, list them
first (`layout.PlaceholdersContent.Select(p => p.Placeholder.Name)`) or read a sibling screen
with `getScreenTraditional`. Finally, confirm the screen root holds exactly one block instance.

### Static content: HTML, an image, and removing a widget

Verified 2026-12-17 on a Traditional module:

- **Rich static HTML** goes in an `IExpressionWidget` inside `MainContent`, with `EscapeContent = false`.
  The Expression holds an OutSystems text literal, so write the HTML attributes with single quotes: a
  double quote inside the HTML ends the literal and TrueChange reports `Invalid Expression`. The screen's
  `StyleSheet` and `JavaScript` are plain strings (the script is not escaped, see Recipe 6).
- **Image**: `OutSystems.Model.UI.Web.Widgets.IImageWidget`, bound with `image.Image = eSpace.Images.Named("Logo")`.
  The generated docs do not list this widget, but it compiles; left unset, TrueChange reports `Image must be set`.
- **Removing a widget**: `widget.Delete()`. `ISequence<T>` has no `Remove`, so `Delete` is the only way.

Full lambda: [`../examples/Traditional_AddStaticHtmlScreen.cs`](../examples/Traditional_AddStaticHtmlScreen.cs).

## Recipe 2 — Create a Web block

Same shape via `IWebFlow.CreateBlock` → `IWebBlock`. Unlike Reactive blocks, **Traditional blocks
support a Preparation** (recipe 4), so block-level data fetch works.

```csharp
var plansFlow = eSpace.WebFlows.Named("PlansFlow");
var block = plansFlow.CreateBlock("NotificationsPanel");
block.Description = "Dropdown panel listing unread notifications.";
```

## Recipe 3 — Build a widget tree (Container › Text / Expression / Link)

`CreateWidget<T>` is available on screens, blocks, and any container-like widget
(`IContainerWidget`, `ICellWidget`, `ILinkWidget`, `IListRecordsWidget`, `IContent`, …). Build
parent-first, then descend. **Note the fully-qualified widget types** (CS0104 prophylaxis above).
**A new screen already holds the module's layout block** (`CreateScreen` adds it): put the content in
its `MainContent` placeholder (and a heading in `Title`). Widgets created on the screen itself land
outside the layout, and TrueChange does not flag it.

```csharp
// `main` is the layout's MainContent placeholder (Recipe 1) — not the screen root.
var container = main.CreateWidget<OutSystems.Model.UI.Web.Widgets.IContainerWidget>();

// Text: a plain settable string (NOT an expression)
var heading = container.CreateWidget<OutSystems.Model.UI.Web.Widgets.ITextWidget>();
heading.Text = "Latest posts";

// Expression: SetValue takes an expression string. EscapeContent defaults to true (HTML-safe).
var expr = container.CreateWidget<OutSystems.Model.UI.Web.Widgets.IExpressionWidget>();
expr.SetValue("GetPosts.List.Current.Post.Content");

// Link with a child label; OnClick is auto-created (non-null) and exposes Destination.
var link = container.CreateWidget<OutSystems.Model.UI.Web.Widgets.ILinkWidget>();
var label = link.CreateWidget<OutSystems.Model.UI.Web.Widgets.ITextWidget>();
label.Text = "Open dashboard";
```

## Recipe 4 — Preparation + Aggregate (the Traditional data-fetch flow)

This is the biggest structural difference from Mobile/Reactive. A Traditional screen or block
fetches data through a **Preparation flow that contains an Aggregate node** — *not*
`screen.CreateScreenAggregate(...)` (that is the Mobile API and does not exist on `IWebScreen`).
`IWebScreen.CreatePreparation()` / `IWebBlock.CreatePreparation()` returns
`OutSystems.Model.UI.Web.IPreparation`, whose `CreateNode<T>()` builds Start / Aggregate / End
nodes (keep logic-node types fully-qualified — see CS0104 note). Connect nodes with
`ConnectedBelow(...)`.

```csharp
var post = eSpace.Entities.OfType<OutSystems.Model.Data.IServerEntity>().Named("Post");

var prep  = screen.CreatePreparation();
var start = prep.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
var getPosts = prep
    .CreateNode<OutSystems.Model.Logic.Nodes.IAggregateNode>("GetPosts")
    .ConnectedBelow(start);
getPosts.SetMaxRecords("50");                       // expression string
getPosts.AsDatabaseAggregate.CreateSource(post);    // FROM Post
getPosts.AsDatabaseAggregate.CreateFilter("Post.IsDeleted = False");   // optional WHERE
prep.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(getPosts);
```

The aggregate's output is referenced elsewhere on the screen as `GetPosts.List` (and per-row as
`GetPosts.List.Current.Post.<Attribute>`). **Bind the aggregate to a widget** (recipe 5) — an
aggregate that nothing consumes raises a benign `Unused Aggregate` validation warning.

## Recipe 5 — ListRecords binding

`IListRecordsWidget.SetSourceRecordList(...)` takes the aggregate's list as an **expression
string** (e.g. `"GetPosts.List"`), *not* a typed list reference. Add child widgets to the
ListRecords to define the row template; bind row expressions to `…List.Current.<Entity>.<Attr>`.

```csharp
var list = container.CreateWidget<OutSystems.Model.UI.Web.Widgets.IListRecordsWidget>();
list.SetSourceRecordList("GetPosts.List");          // <- aggregate output, as an expression
list.SetEmptyMessage("\"No posts yet.\"");          // expression string (literal is quoted)

var row = list.CreateWidget<OutSystems.Model.UI.Web.Widgets.IContainerWidget>();
var content = row.CreateWidget<OutSystems.Model.UI.Web.Widgets.IExpressionWidget>();
content.SetValue("GetPosts.List.Current.Post.Content");
```

## Recipe 5b — TableRecords (columns)

`ITableRecordsWidget` takes its source the same way (`SetSourceRecordList`), but it is **not**
built like a ListRecords. It has no `CreateWidget<T>`. Each column is a **cell** in `HeaderRow`
and a cell in `DataRow`, and the widgets go inside the cells (verified 2026-10-17, TrueChange
clean):

```csharp
var tbl = main.CreateWidget<OutSystems.Model.UI.Web.Widgets.ITableRecordsWidget>();
tbl.SetSourceRecordList("GetUsers.List");

var nameHeader = tbl.HeaderRow.CreateCellWidget();
nameHeader.CreateWidget<OutSystems.Model.UI.Web.Widgets.ITextWidget>().Text = "Name";
var nameCell = tbl.DataRow.CreateCellWidget();
nameCell.CreateWidget<OutSystems.Model.UI.Web.Widgets.IExpressionWidget>().SetValue("GetUsers.List.Current.User.Name");
// one HeaderRow cell + one DataRow cell per column, in column order
```

- **The generated docs are wrong here.** `docs/OutSystems.Model.UI.Web.Widgets.Generated.cs`
  lists `IRowWidget.CreateCell(...)`, but the runtime interface exposes `CreateCellWidget` /
  `CreateCellWidgetWithWidth`, and `CreateCell` fails with CS1061.
- The Reactive pattern (`ServiceStudio.Plugin.NRWidgets.ITableRecords`, `.SetSource`,
  `HeaderRow.CreateWidget<IHeaderCell>()`, `.Row`) does not carry over to Traditional.
- If the table won't build, fix it. Don't fall back to a ListRecords without telling the user
  (SKILL.md § 3).

Full table with sortable columns and pagination:
[`../examples/Traditional_AddTableScreenWithSortAndPagination.cs`](../examples/Traditional_AddTableScreenWithSortAndPagination.cs).

## Recipe 5c — Edit form

An edit screen binds a **Form** (`ServiceStudio.Plugin.Widgets.IForm`, `SetSourceRecord(...)`) to the record
the Preparation fetched. Each row is a container with an `ILabel` (`TargetWidget` = the input) and the input
(`SetVariable("<Form>.Record.<Entity>.<Attribute>")`). Save with `If <Form>.Valid` → the entity's
`CreateOrUpdateAction` (`Source` = `<Form>.Record.<Entity>`).

- Set each text input's `MaxLength` to the attribute's `Length` (37 for Decimal), or TrueChange warns
  `InputMaxLengthMismatch_Input`.
- The older **EditRecord** widget (`IEditRecordWidget`) has no `CreateWidget<T>`: build rows with
  `CreateRow()` and cells with `CreateCellWidget()`, and set each input's `ValidationParent` to the EditRecord.

Full lambda: [`../examples/Traditional_AddEditScreenWithForm.cs`](../examples/Traditional_AddEditScreenWithForm.cs).

## Recipe 5d — Edit popup (RichWidgets Popup_Editor)

A popup is a screen of its own: delete the instance of the default layout `CreateScreen` adds and add
OutSystemsUIWeb's `LayoutPopup` (one `MainContent` placeholder). On the screen behind, a link to the popup
screen and, in the same container, a `Popup_Editor` instance with `LinkOrButtonWidgetId = "<Link>.Id"`; its
`OnNotify` runs when the popup calls `Popup_Editor_Notify`. The popup ends with `Popup_Editor_Close`.

- Set `IsFrequentDestination = true` on the popup screen, or TrueChange warns `DisconnectedDestination`.
- The standard template does not reference `Popup_Editor_Notify`. A dependency can't be added through the
  Model API: ask the user to add it in Manage Dependencies.

Full lambda: [`../examples/Traditional_AddEditPopupWithPopupEditor.cs`](../examples/Traditional_AddEditPopupWithPopupEditor.cs).

## Recipe 6 — Client-side JavaScript via `IWebScreen.JavaScript`

Traditional screens carry a `JavaScript` string property that is emitted verbatim into the
rendered page (there is no client-action JS node).

```csharp
screen.JavaScript = "console.log('PostFeed loaded');";
```

> ### ⚠ XSS caveat — the `JavaScript` hook is NOT auto-escaped
> Data interpolated into the `JavaScript` string is rendered verbatim and runs in the end-user's
> browser. Interpolating unescaped screen/widget/input data produces stored/DOM XSS **in the
> compiled app**. Escape user-controlled values with OutSystems expression escaping
> (`EncodeJavaScript(...)`) before embedding them. Note the contrast: `IExpressionWidget.SetValue`
> defaults to escaping (`EscapeContent = true`), but the `JavaScript` hook does **not** escape
> anything. (This mirrors the platform's own `HTML Injection` TrueChange warning on unescaped
> inline expressions.)

## Recipe 7 — Modal (OutSystems UI Web) and block events

Wrap OutSystemsUIWeb's `Content/Modal` in a block of your own. The block opens it with
`ToggleModal(WidgetId = "<ModalInstance>.Id")` and tells the screen it closed through a block event. The
example below opens and closes the modal in the browser (verified 2026-12-07, published and clicked through).

- **Block event:** `block.CreateEvent("CLOSE")`; raise it with an `ITriggerNode` (`trigger.Event = closeEvent`);
  handle it on each instance with `instance.EventHandlers.Single(e => e.Event.Name == "CLOSE").Handler = action`.
  The event is mandatory, so every instance needs the handler.
- **Ajax:** `link.OnClick.Method = Method.Ajax` works on links only. A button's `OnClick` has no `Method`
  (CS1061), and the Model API offers no other way to make a button Ajax: use a link. Refresh the container
  that holds the block with an `IAjaxRefreshNode`.
- `IWebBlockSignature` (a referenced block) has no `Placeholders`: create the instance and read its
  `PlaceholdersContent` (`Modal` has `Title`, `Icon`, `Content`, `Footer`).

Full lambda: [`../examples/Traditional_AddModalWithOutSystemsUIWeb.cs`](../examples/Traditional_AddModalWithOutSystemsUIWeb.cs).

## The "Unexpected Link" warning — benign; set `IsFrequentDestination`

Pointing a link at a screen with `link.OnClick.Destination = someScreen` saves correctly but
raises a TrueChange **warning**:

```
(Warning) Unexpected Link … '<screen>' should be either a Frequent Destination
or the target of a connector from '<block>'.
```

The warning is **benign** (the link works). There is **no Model-API helper to register a flow
connector / "frequent destination" from the link side** — that surface is not API-discoverable
today. The honest, verified mitigation is to mark the **target** screen as a frequent
destination, which silences the warning:

```csharp
var dashboard = plansFlow.Nodes.OfType<IWebScreen>().First(s => s.Name == "Dashboard");
link.OnClick.Destination = dashboard;
dashboard.IsFrequentDestination = true;   // silences the 'Unexpected Link' warning for this target
```

(`IExternalSite.IsFrequentDestination` does the same for external-site link targets.) If you can't
set it on the target (e.g. a referenced screen you don't own), treat the warning as expected
noise.

## Adding a screen to the existing menu

The menu is the `Common\Menu` block reached through the screen's layout. Each item is a
`MenuItem` static record plus one RichWidgets `DropDownMenu` instance inside the `Menu_TopMenus`
container, whose link points to an `IGoToDestination` node in Common. Add to that container; never
clear it. Full lambda:
[`../examples/Traditional_AddItemToExistingMenu.cs`](../examples/Traditional_AddItemToExistingMenu.cs).

A subitem is a link in the `MenuSubItems` placeholder of the parent's `DropDownMenu`, plus a
`MenuSubItem` record whose `MenuItemId` names the parent. Find the parent by the `MenuItem`
record in its `IsActive` argument. Full lambda:
[`../examples/Traditional_AddSubItemToExistingMenu.cs`](../examples/Traditional_AddSubItemToExistingMenu.cs).

## Cross-references

- [`traditional-patterns.md`](traditional-patterns.md) — reading + mutating *existing* Traditional
  Web UI; the `IExternalSite` CS0104 sibling gotcha; per-style verb selection.
- [`../docs/OutSystems.Model.UI.Web.Generated.cs`](../docs/OutSystems.Model.UI.Web.Generated.cs),
  [`../docs/OutSystems.Model.UI.Web.Widgets.Generated.cs`](../docs/OutSystems.Model.UI.Web.Widgets.Generated.cs)
  — interface/member signatures. (Widget event interfaces — `OnClick`, `OnChange` — live in
  `OutSystems.Model.UI.Web.Events`, not separately documented.)
- [`../examples/Traditional_AddWebScreenWithListRecords.cs`](../examples/Traditional_AddWebScreenWithListRecords.cs) — a
  full worked screen (Preparation + aggregate + ListRecords + widget tree) in full-lambda form.
- [`../examples/Traditional_AddTableScreenWithSortAndPagination.cs`](../examples/Traditional_AddTableScreenWithSortAndPagination.cs) —
  a TableRecords screen with header/data cells, sortable columns (RichWidgets `List_SortColumn`)
  and pagination (`List_Navigation`, `List_Counter`).
- [`../examples/Traditional_AddSearchToExistingList.cs`](../examples/Traditional_AddSearchToExistingList.cs) —
  a search box added to an existing table screen (session variable, `like` filter, Search / Reset).
- [`../examples/Traditional_AddReadOnlyDetailWithShowRecord.cs`](../examples/Traditional_AddReadOnlyDetailWithShowRecord.cs) —
  a read-only detail screen with a `ShowRecord` (rows by `CreateRow()`, cells by `CreateCellWidget()`).
- [`../examples/Traditional_UploadFile.cs`](../examples/Traditional_UploadFile.cs) —
  a file upload saved to an entity, refused on the server when no file was chosen, past a document limit
  or over a size limit (BinaryData `BinaryDataSize`).
- [`../examples/Traditional_AddItemToExistingMenu.cs`](../examples/Traditional_AddItemToExistingMenu.cs) —
  a new item in the module's existing menu (MenuItem record, `DropDownMenu` instance, Go To
  Destination link), keeping the items already there.
- [`../examples/Traditional_AddSubItemToExistingMenu.cs`](../examples/Traditional_AddSubItemToExistingMenu.cs) —
  a subitem under an existing menu item (MenuSubItem record, link in `MenuSubItems`).
- [`../SKILL.md`](../SKILL.md) § 3 (recoverable errors — CS0104 / CS0311), § 9 (security).
