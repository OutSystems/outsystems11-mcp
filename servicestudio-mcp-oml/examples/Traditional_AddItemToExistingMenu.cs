// Add a Reports item to the existing menu of a Traditional Web module, linking to the Reports screen
// Context: TRADITIONAL WEB module from the standard template, which references RichWidgets (DropDownMenu). The Common flow has the Menu web block (container Application_Menu > Menu_TopMenus) and the static entity MenuItem (Id, Order, Caption). The screen Reports in MainFlow uses the module's default layout block, which shows the Menu block.
//
// NOTE — this is what Service Studio builds when a screen is dragged onto the menu: a MenuItem record, one
// RichWidgets DropDownMenu per item inside Menu_TopMenus, and a link to a Go To Destination node in Common.
// Only add to the container; never clear it, the widgets already there are the module's menu.
// Some modules keep a disabled copy of the menu inside an If "False". Walking direct children only (Widgets)
// makes that case fail instead of writing into a copy that is never shown.

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var common = eSpace.WebFlows.Named("Common");
    var reports = eSpace.WebFlows.Named("MainFlow").Nodes.OfType<OutSystems.Model.UI.Web.IWebScreen>().Named("Reports");
    var dropDownMenu = eSpace.References.Named("RichWidgets").WebFlows.Named("RichWidgets")
        .Nodes.OfType<OutSystems.Model.UI.Web.IWebBlockSignature>().Named("DropDownMenu");

    // The menu to extend is the block shown by the screen's layout.
    var layoutInstance = reports.Widgets.OfType<OutSystems.Model.UI.Web.Widgets.IWebBlockInstanceWidget>().Single();
    var layout = (OutSystems.Model.UI.Web.IWebBlock)layoutInstance.SourceBlock;
    var menu = layout.GetAllDescendantsOfType<OutSystems.Model.UI.Web.Widgets.IWebBlockInstanceWidget>()
        .Select(i => i.SourceBlock).OfType<OutSystems.Model.UI.Web.IWebBlock>().Distinct()
        .Single(b => b.Widgets.OfType<OutSystems.Model.UI.Web.Widgets.IContainerWidget>().Any(c => c.StyleClasses == "Application_Menu"));
    var topMenus = menu.Widgets.OfType<OutSystems.Model.UI.Web.Widgets.IContainerWidget>().Single(c => c.StyleClasses == "Application_Menu")
        .Widgets.OfType<OutSystems.Model.UI.Web.Widgets.IContainerWidget>().Single(c => c.StyleClasses != null && c.StyleClasses.StartsWith("Menu_TopMenus"));

    // One MenuItem record per item. Id follows the highest existing Id, so the Id of a deleted record is not
    // reused; Order is the position in the menu, so it follows the highest existing Order.
    // The sandbox has no int.Parse: the digits of each value are summed by hand.
    var menuItem = eSpace.Entities.OfType<OutSystems.Model.Data.IStaticEntity>().Named("MenuItem");
    var nextId = 1;
    var nextOrder = 1;
    foreach (var existing in menuItem.Records) {
        var id = 0;
        foreach (var c in existing.AttributeValues.Single(v => v.Attribute.Name == "Id").Value.Text) id = id * 10 + (c - 48);
        var order = 0;
        foreach (var c in existing.AttributeValues.Single(v => v.Attribute.Name == "Order").Value.Text) order = order * 10 + (c - 48);
        nextId = Math.Max(nextId, id + 1);
        nextOrder = Math.Max(nextOrder, order + 1);
    }
    var reportsItem = menuItem.CreateRecord();
    reportsItem.Identifier = "Reports";
    reportsItem.SetAttributeValue(menuItem.Attributes.Named("Id"), nextId.ToString());
    reportsItem.SetAttributeValue(menuItem.Attributes.Named("Order"), nextOrder.ToString());
    reportsItem.SetAttributeValue(menuItem.Attributes.Named("Caption"), "\"Reports\"");

    // Menu links point to a Go To Destination node in Common. Marking the screen as a frequent destination
    // avoids the "Unexpected Link" warning.
    var goToReports = common.CreateNode<OutSystems.Model.UI.Web.IGoToDestination>();
    goToReports.Destination = reports;
    reports.IsFrequentDestination = true;

    var item = topMenus.CreateWidget<OutSystems.Model.UI.Web.Widgets.IWebBlockInstanceWidget>();
    item.SourceBlock = dropDownMenu;
    item.SetArgumentValue(dropDownMenu.InputParameters.Named("IsActive"), "ActiveMenuItemId = Entities.MenuItem.Reports");
    var link = item.PlaceholdersContent.Single(p => p.Placeholder.Name == "MenuItem")
        .CreateWidget<OutSystems.Model.UI.Web.Widgets.ILinkWidget>();
    link.OnClick.Destination = goToReports;
    link.CreateWidget<OutSystems.Model.UI.Web.Widgets.IExpressionWidget>().SetValue("GetMenuItem(Id:Entities.MenuItem.Reports).MenuItem.Caption");

    // The screen tells its layout which menu item is active, when the layout takes one.
    var activeInput = layout.InputParameters.FirstOrDefault(p => p.Name == "ActiveMenuItemId");
    if (activeInput != null) layoutInstance.SetArgumentValue(activeInput, "Entities.MenuItem.Reports");
}
