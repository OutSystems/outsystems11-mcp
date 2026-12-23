// Add a Reports item to the existing menu of a Reactive module, linking to the Reports screen
// Context: REACTIVE module from the standard template. The Common flow has the Menu block (nav > PageLinks). The screen Reports in MainFlow has no mandatory inputs.
//
// NOTE — this is what Service Studio builds when a screen is dragged onto the menu: one ILink inside PageLinks,
// with the screen name as its text.
// Only add to PageLinks; never clear or reorder it, the links already there are the module's menu.
// If the existing links use a MenuItem static entity (a style such as If(ActiveItem = Entities.MenuItem.X, "active", "")),
// follow that pattern for the new link; a new MenuItem record takes the highest existing Id + 1, as in
// Traditional_AddItemToExistingMenu.cs.
// A menu link cannot pass input values: never point it to a screen with a mandatory input.

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var reports = eSpace.MobileFlows.Named("MainFlow").Nodes.OfType<OutSystems.Model.UI.Mobile.IMobileScreen>().Named("Reports");
    var menu = eSpace.MobileFlows.Named("Common").Nodes.OfType<OutSystems.Model.UI.Mobile.IMobileBlock>().Named("Menu");
    var pageLinks = menu.Widgets.OfType<ServiceStudio.Plugin.NRWidgets.IAdvancedHtml>().Single()
        .Content.Widgets.OfType<ServiceStudio.Plugin.NRWidgets.IContainer>().Named("PageLinks");

    var link = pageLinks.CreateWidget<ServiceStudio.Plugin.NRWidgets.ILink>();
    ((OutSystems.Model.UI.Mobile.Widgets.ITextWidget)link.Widgets.First()).Text = "Reports";
    link.OnClick.Destination = reports;
}
