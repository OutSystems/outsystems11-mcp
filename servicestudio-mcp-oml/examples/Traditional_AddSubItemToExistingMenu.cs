// Add a Sales History subitem under the existing Reports item of a Traditional Web menu, linking to the SalesHistory screen
// Context: TRADITIONAL WEB module from the standard template, with a Reports item already in the menu (as built by Traditional_AddItemToExistingMenu.cs). The Common flow has the Menu web block (inputs ActiveMenuItemId and ActiveSubMenuItemId) and the static entities MenuItem and MenuSubItem (Id, Order, Caption, MenuItemId). The screen SalesHistory in MainFlow uses the module's default layout block, which shows the Menu block.
//
// NOTE — each menu item is a RichWidgets DropDownMenu; its subitems are links in the MenuSubItems placeholder,
// styled Menu_SubMenuItem, with a "class" extended property that marks the active one. Find the parent item by
// the MenuItem record named in its IsActive argument. A new MenuSubItem record takes the highest existing Id + 1 and an Order after its siblings.

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var common = eSpace.WebFlows.Named("Common");
    var salesHistory = eSpace.WebFlows.Named("MainFlow").Nodes.OfType<OutSystems.Model.UI.Web.IWebScreen>().Named("SalesHistory");
    var dropDownMenu = eSpace.References.Named("RichWidgets").WebFlows.Named("RichWidgets")
        .Nodes.OfType<OutSystems.Model.UI.Web.IWebBlockSignature>().Named("DropDownMenu");

    // The menu to extend is the block shown by the screen's layout.
    var layoutInstance = salesHistory.Widgets.OfType<OutSystems.Model.UI.Web.Widgets.IWebBlockInstanceWidget>().Single();
    var layout = (OutSystems.Model.UI.Web.IWebBlock)layoutInstance.SourceBlock;
    var menu = layout.GetAllDescendantsOfType<OutSystems.Model.UI.Web.Widgets.IWebBlockInstanceWidget>()
        .Select(i => i.SourceBlock).OfType<OutSystems.Model.UI.Web.IWebBlock>().Distinct()
        .Single(b => b.Widgets.OfType<OutSystems.Model.UI.Web.Widgets.IContainerWidget>().Any(c => c.StyleClasses == "Application_Menu"));
    var topMenus = menu.Widgets.OfType<OutSystems.Model.UI.Web.Widgets.IContainerWidget>().Single(c => c.StyleClasses == "Application_Menu")
        .Widgets.OfType<OutSystems.Model.UI.Web.Widgets.IContainerWidget>().Single(c => c.StyleClasses != null && c.StyleClasses.StartsWith("Menu_TopMenus"));

    var isActive = dropDownMenu.InputParameters.Named("IsActive");
    var reportsItem = topMenus.Widgets.OfType<OutSystems.Model.UI.Web.Widgets.IWebBlockInstanceWidget>()
        .Single(i => i.SourceBlock == dropDownMenu && i.GetArgumentValue(isActive) != null && i.GetArgumentValue(isActive).Text == "ActiveMenuItemId = Entities.MenuItem.Reports");

    // Id follows the highest Id of the whole table; Order follows the highest Order among the subitems of the same
    // parent. The sandbox has no int.Parse: the digits of each value are summed by hand.
    var menuSubItem = eSpace.Entities.OfType<OutSystems.Model.Data.IStaticEntity>().Named("MenuSubItem");
    var nextId = 1;
    var nextOrder = 1;
    foreach (var existing in menuSubItem.Records) {
        var id = 0;
        foreach (var c in existing.AttributeValues.Single(v => v.Attribute.Name == "Id").Value.Text) id = id * 10 + (c - 48);
        nextId = Math.Max(nextId, id + 1);
        if (existing.AttributeValues.Single(v => v.Attribute.Name == "MenuItemId").Value.Text != "Entities.MenuItem.Reports") continue;
        var order = 0;
        foreach (var c in existing.AttributeValues.Single(v => v.Attribute.Name == "Order").Value.Text) order = order * 10 + (c - 48);
        nextOrder = Math.Max(nextOrder, order + 1);
    }
    var record = menuSubItem.CreateRecord();
    record.Identifier = "SalesHistory";
    record.SetAttributeValue(menuSubItem.Attributes.Named("Id"), nextId.ToString());
    record.SetAttributeValue(menuSubItem.Attributes.Named("Order"), nextOrder.ToString());
    record.SetAttributeValue(menuSubItem.Attributes.Named("Caption"), "\"Sales History\"");
    record.SetAttributeValue(menuSubItem.Attributes.Named("MenuItemId"), "Entities.MenuItem.Reports");

    var goToSalesHistory = common.CreateNode<OutSystems.Model.UI.Web.IGoToDestination>();
    goToSalesHistory.Destination = salesHistory;
    salesHistory.IsFrequentDestination = true;

    var link = reportsItem.PlaceholdersContent.Single(p => p.Placeholder.Name == "MenuSubItems")
        .CreateWidget<OutSystems.Model.UI.Web.Widgets.ILinkWidget>();
    link.StyleClasses = "Menu_SubMenuItem";
    var activeClass = link.CreateExtendedProperty();
    activeClass.Property = "class";
    activeClass.SetValue("If(ActiveSubMenuItemId = Entities.MenuSubItem.SalesHistory, \"Menu_SubMenuItemActive\", \"\")");
    link.OnClick.Destination = goToSalesHistory;
    link.CreateWidget<OutSystems.Model.UI.Web.Widgets.IExpressionWidget>().SetValue("GetMenuSubItem(Id:Entities.MenuSubItem.SalesHistory).MenuSubItem.Caption");

    // The screen tells its layout which item and subitem are active, when the layout takes them.
    var activeItem = layout.InputParameters.FirstOrDefault(p => p.Name == "ActiveMenuItemId");
    if (activeItem != null) layoutInstance.SetArgumentValue(activeItem, "Entities.MenuItem.Reports");
    var activeSubItem = layout.InputParameters.FirstOrDefault(p => p.Name == "ActiveSubMenuItemId");
    if (activeSubItem != null) layoutInstance.SetArgumentValue(activeSubItem, "Entities.MenuSubItem.SalesHistory");
}
