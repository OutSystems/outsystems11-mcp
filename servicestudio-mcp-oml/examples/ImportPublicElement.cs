// Import a public element from the tenant into an application
// Context: Public element with the specified asset and element keys exists in the tenant
//
// NOT SUPPORTED VIA MCP (today): adding a not-yet-referenced element through the in-process MCP
// Server fails. eSpace.AddDependency(globalKey) for an element that is not already resident throws
// "The event IModelServices.ResolveModuleSignature must be set first" in the out-of-process sidecar
// (which has no module-signature resolver); the host returns a clear "dependency not supported"
// message with mutatedOmlPath null. Add the dependency first with addDependency (SKILL.md § 3.3),
// outside an edit session, then reference it from MCP. See SKILL.md §8 (Known gaps).

using OutSystems.Model;

eSpace => {
    // "<asset key>*<element key>", as dashed GUIDs or compact keys (verified 2026-12-16).
    // The sandbox allows ParseGlobalKey and ParseKey on ModelServices, not CreateGlobalKey.
    var globalKey = Services.ModelServices.ParseGlobalKey("2d879040-d5e0-4a01-8c98-2e2353dc8f3d*7442b0c3-3206-4a62-891a-489d033867fd");
    eSpace.AddDependency(globalKey);
}
