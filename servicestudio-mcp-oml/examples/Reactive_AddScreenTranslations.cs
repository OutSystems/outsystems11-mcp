// Adds a pt-PT locale and translates a Reactive screen's title and Text widgets with CreateOrUpdateTranslation (missing from the generated docs; verified live 2026-11-16). Compares owner with == because the sandbox rejects static calls such as object.ReferenceEquals
using OutSystems.Model.UI.Mobile.Widgets;

eSpace => {
    var pt = OutSystems.Model.Enumerations.Culture.PT_PT;
    eSpace.GetOrCreateLocale(pt); // create the locale first; idempotent if it already exists

    var screen = eSpace.MobileFlows.SelectMany(f => f.Nodes).OfType<IMobileScreen>().First(s => s.Name == "Home");

    // Text-resource ids come from ApplyToTextResources. The title's id embeds a hash of the
    // source text (e.g. "TitleExpression.1862713157.1"), so look it up instead of hard-coding it.
    string titleId = null;
    eSpace.ApplyToTextResources((owner, id, type, defaultValue) => {
        if (owner == screen && id.StartsWith("TitleExpression.")) titleId = id;
    });
    if (titleId != null) screen.CreateOrUpdateTranslation(pt, titleId, "Início");

    // A Text widget's text resource id is "Value".
    var translations = new Dictionary<string, string> { { "Welcome", "Bem-vindo" } };
    foreach (var t in screen.GetAllDescendantsOfType<ITextWidget>())
        if (translations.ContainsKey(t.Text)) t.CreateOrUpdateTranslation(pt, "Value", translations[t.Text]);
}
