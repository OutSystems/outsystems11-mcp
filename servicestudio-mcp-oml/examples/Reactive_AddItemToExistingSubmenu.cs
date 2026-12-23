// Add a Positions link to the existing People submenu of a Reactive module
// Context: REACTIVE module from the standard template. The Common flow has the Menu block (nav > PageLinks), which holds an OutSystemsUI Submenu titled "People" (as built by Reactive_AddSubmenuToExistingMenu.cs). The screen Positions in MainFlow has no mandatory inputs.
//
// NOTE — a submenu's links are in the Items placeholder of its Submenu instance. Find the submenu by the title in
// its Menu placeholder, then add to Items; never clear it, the links already there are the module's menu.

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var positions = eSpace.MobileFlows.Named("MainFlow").Nodes.OfType<OutSystems.Model.UI.Mobile.IMobileScreen>().Named("Positions");
    var menu = eSpace.MobileFlows.Named("Common").Nodes.OfType<OutSystems.Model.UI.Mobile.IMobileBlock>().Named("Menu");
    var pageLinks = menu.Widgets.OfType<ServiceStudio.Plugin.NRWidgets.IAdvancedHtml>().Single()
        .Content.Widgets.OfType<ServiceStudio.Plugin.NRWidgets.IContainer>().Named("PageLinks");

    var people = pageLinks.Widgets.OfType<OutSystems.Model.UI.Mobile.Widgets.IMobileBlockInstanceWidget>()
        .Where(i => i.SourceBlock.Name == "Submenu")
        .Single(i => i.PlaceholdersContent.Single(p => p.Placeholder?.Name == "Menu")
            .Widgets.OfType<OutSystems.Model.UI.Mobile.Widgets.ITextWidget>().Any(t => t.Text == "People"));
    var items = people.PlaceholdersContent.Single(p => p.Placeholder?.Name == "Items");

    var link = items.CreateWidget<ServiceStudio.Plugin.NRWidgets.ILink>("PositionsLink");
    link.Widgets.OfType<OutSystems.Model.UI.Mobile.Widgets.ITextWidget>().First().Text = "Positions";
    link.OnClick.Destination = positions;
}
