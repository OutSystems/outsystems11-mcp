// Summarise a whole module in ONE read-only call: entities (with attribute types), structures, screens per UI flow (with roles), server actions (with folders), client actions, roles, integrations and references
// Context: works on Reactive and Traditional modules; nothing is saved (throw-probe), but like any applyModelApiCode call it needs an edit session: startOmlEditSession first, endOmlEditSession after (SKILL.md § 2). Verified live 2026-10-17: OrderManagement (17 entities, 15 screens, 43 server actions) came back as ~5.6k characters, against ~113k for getDataModel; the TrueChange messages come back in the same result. Drill into single elements with the get* tools afterwards. Passes oml-tool's restricted sandbox (checked 2026-12-09).

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    // The sandbox allows no local functions, so the helpers are inlined. A type name prints as
    // "Text (BasicTypes.Text:key)": keep the part before " (".
    var lines = new List<string>();
    lines.Add("ENTITIES: " + string.Join("; ", eSpace.Entities.Select(e =>
        e.Name + "(" + string.Join(",", e.Attributes.Select(a => a.Name + ":" + ("" + a.DataType).Split(" (")[0])) + ")")));
    lines.Add("STRUCTURES: " + string.Join("; ", eSpace.Structures.Select(s =>
        s.Name + "(" + string.Join(",", s.Attributes.Select(a => a.Name + ":" + ("" + a.DataType).Split(" (")[0])) + ")")));
    // Reactive / Mobile flows
    lines.Add("SCREENS (reactive): " + string.Join("; ", eSpace.MobileFlows.Select(f => f.Name + "=[" + string.Join(",",
        f.Nodes.OfType<OutSystems.Model.UI.Mobile.IMobileScreen>().Select(x => x.Name + "{" + string.Join("/", x.Roles.Select(r => r.Name)) + "}")) + "]")));
    // Traditional Web flows
    lines.Add("SCREENS (traditional): " + string.Join("; ", eSpace.WebFlows.Select(f => f.Name + "=[" + string.Join(",",
        f.Nodes.OfType<OutSystems.Model.UI.Web.IWebScreen>().Select(x => x.Name + "{" + string.Join("/", x.Roles.Select(r => r.Name)) + "}")) + "]")));
    lines.Add("SERVER ACTIONS: " + string.Join(", ", eSpace.ServerActions.Select(a => a.Name + (a.Folder == null ? "" : "@" + a.Folder.Name))));
    lines.Add("CLIENT ACTIONS: " + string.Join(", ", eSpace.ClientActions.Select(a => a.Name)));
    lines.Add("ROLES: " + string.Join(", ", eSpace.Roles.Select(r => r.Name)));
    lines.Add("INTEGRATIONS: " + string.Join(", ", eSpace.Integrations.Select(i => i.Name + ":" + i.GetType().Name)));
    lines.Add("REFERENCES: " + string.Join(", ", eSpace.References.Select(r => r.Name)));

    throw new Exception("PROBE:" + string.Join("\n", lines));
}
