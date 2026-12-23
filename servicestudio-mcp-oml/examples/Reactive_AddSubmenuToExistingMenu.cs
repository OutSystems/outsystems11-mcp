// Add a People submenu with Employees and Departments links to the existing menu of a Reactive module
// Context: REACTIVE module from the standard template, which references OutSystemsUI (Navigation/Submenu). The Common flow has the Menu block (nav > PageLinks). The screens Employees and Departments in MainFlow have no mandatory inputs.
//
// NOTE — this is what Service Studio builds when a Submenu is dragged onto the menu: one OutSystemsUI Submenu
// instance inside PageLinks, with the title in its Menu placeholder and one link per screen in its Items placeholder.
// Only add to PageLinks; never clear or reorder it, the links already there are the module's menu.
// A new Submenu instance ships default content in both placeholders: a "Menu Title" text in Menu and a link with
// no destination in Items, which fails validation. Deleting that content is safe only because the instance was
// just created.

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var mainFlow = eSpace.MobileFlows.Named("MainFlow");
    var menu = eSpace.MobileFlows.Named("Common").Nodes.OfType<OutSystems.Model.UI.Mobile.IMobileBlock>().Named("Menu");
    var pageLinks = menu.Widgets.OfType<ServiceStudio.Plugin.NRWidgets.IAdvancedHtml>().Single()
        .Content.Widgets.OfType<ServiceStudio.Plugin.NRWidgets.IContainer>().Named("PageLinks");
    var submenu = eSpace.References.Named("OutSystemsUI").MobileFlows.Named("Navigation")
        .Nodes.OfType<OutSystems.Model.UI.Mobile.IMobileBlockSignature>().Named("Submenu");

    var submenuInstance = pageLinks.CreateWidget<OutSystems.Model.UI.Mobile.Widgets.IMobileBlockInstanceWidget>();
    submenuInstance.SourceBlock = submenu;

    // Clear the default content the new instance ships with, then add the title and the links.
    var title = submenuInstance.PlaceholdersContent.Single(p => p.Placeholder?.Name == "Menu");
    var items = submenuInstance.PlaceholdersContent.Single(p => p.Placeholder?.Name == "Items");
    title.Widgets.ToList().ForEach(w => w.Delete());
    items.Widgets.ToList().ForEach(w => w.Delete());

    title.CreateWidget<OutSystems.Model.UI.Mobile.Widgets.ITextWidget>().Text = "People";
    foreach (var name in new[] { "Employees", "Departments" }) {
        var link = items.CreateWidget<ServiceStudio.Plugin.NRWidgets.ILink>(name + "Link");
        link.Widgets.OfType<OutSystems.Model.UI.Mobile.Widgets.ITextWidget>().First().Text = name;
        link.OnClick.Destination = mainFlow.Nodes.OfType<OutSystems.Model.UI.Mobile.IMobileScreen>().Named(name);
    }
}
