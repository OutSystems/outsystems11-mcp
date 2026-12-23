// Create a Traditional Web screen Product_Table that lists Product records in a table with sortable columns and pagination
// Context: TRADITIONAL WEB module that references RichWidgets (List_SortColumn, List_Navigation, List_Counter). The module has a web flow named MainFlow and a server entity named Product (Id, Name, Price, CreatedOn). The module's default layout block has the Title and MainContent placeholders.
//
// NOTE — the table pattern Service Studio's scaffolding produces: a TableRecords widget whose header cells hold a
// RichWidgets List_SortColumn block, an aggregate sorted by List_SortColumn_GetOrderBy, and List_Counter +
// List_Navigation below the table. Sort clicks and page clicks call a screen action that refreshes the aggregate
// and ajax-refreshes the table wrapper.

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var mainFlow = eSpace.WebFlows.Named("MainFlow");
    var product = eSpace.Entities.OfType<OutSystems.Model.Data.IServerEntity>().Named("Product");
    var richWidgets = eSpace.References.Named("RichWidgets").WebFlows.Named("RichWidgets");
    var sortColumn = richWidgets.Nodes.OfType<OutSystems.Model.UI.Web.IWebBlockSignature>().Named("List_SortColumn");
    var navigation = richWidgets.Nodes.OfType<OutSystems.Model.UI.Web.IWebBlockSignature>().Named("List_Navigation");
    var counter = richWidgets.Nodes.OfType<OutSystems.Model.UI.Web.IWebBlockSignature>().Named("List_Counter");

    // CreateScreen already adds the module's default layout block: the content goes in its placeholders.
    var screen = mainFlow.CreateScreen("Product_Table");
    // A node created in a UI flow starts at one fixed spot, on top of the previous one: place it beside the others.
    var rightmostNode = mainFlow.Nodes.OfType<OutSystems.Model.IFlowNode>().Where(n => n != screen).OrderBy(n => n.HorizontalPosition).LastOrDefault();
    if (rightmostNode != null) screen.ToTheRightOf(rightmostNode);
    screen.SetTitle("\"Products\"");
    var layout = screen.Widgets.OfType<OutSystems.Model.UI.Web.Widgets.IWebBlockInstanceWidget>().Single();
    var title = layout.PlaceholdersContent.Single(p => p.Placeholder.Name == "Title");
    title.CreateWidget<OutSystems.Model.UI.Web.Widgets.ITextWidget>().Text = "Products";
    var mainContent = layout.PlaceholdersContent.Single(p => p.Placeholder.Name == "MainContent");

    // The sort is dynamic: the clicked column comes from List_SortColumn_GetOrderBy, and the direction goes
    // in the default order text ("... DESC"), not in SortDirection. MaxRecords fetches one page plus one row,
    // so List_Navigation knows whether there is a next page.
    var prep = screen.CreatePreparation();
    var prepStart = prep.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var getProducts = prep.CreateNode<OutSystems.Model.Logic.Nodes.IAggregateNode>("GetProducts").ConnectedBelow(prepStart);
    getProducts.AsDatabaseAggregate.CreateSource(product);
    var sort = getProducts.AsDatabaseAggregate.CreateSort();
    sort.SetAttribute("List_SortColumn_GetOrderBy(ProductTable.Id, \"{Product}.[CreatedOn] DESC\")");
    sort.IsDynamic = true;
    getProducts.SetMaxRecords("ProductTable.StartIndex + ProductTable.LineCount + 1");
    prep.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(getProducts);

    var wrapper = mainContent.CreateWidget<OutSystems.Model.UI.Web.Widgets.IContainerWidget>("ProductTable_Wrapper");
    var table = wrapper.CreateWidget<OutSystems.Model.UI.Web.Widgets.ITableRecordsWidget>("ProductTable");
    table.SetSourceRecordList("GetProducts.List");
    table.SetStartIndex("List_Navigation_GetStartIndex(ProductTable.Id, True)");
    table.SetLineCount("10");
    table.SetEmptyMessage("\"No products to show...\"");

    // Refreshes the aggregate (the RefreshData node copies its MaxRecords) and redraws the table wrapper.
    var refresh = screen.CreateScreenAction("RefreshProductTable");
    var refreshStart = refresh.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var refreshData = refresh.CreateNode<OutSystems.Model.Logic.Nodes.IRefreshDataNode>().ConnectedBelow(refreshStart);
    refreshData.DataSource = getProducts;
    var ajaxRefresh = refresh.CreateNode<OutSystems.Model.Logic.Nodes.IAjaxRefreshNode>().ConnectedBelow(refreshData);
    ajaxRefresh.WidgetOrWebBlock = wrapper;
    refresh.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(ajaxRefresh);

    // Columns: CreateCellWidget on HeaderRow and DataRow (the generated docs list a CreateCell that does not exist).
    // List_SortColumn's Column is "{Entity}.[Attribute]".
    var columns = new[] {
        new[] { "Name", "{Product}.[Name]", "Name" },
        new[] { "Price", "{Product}.[Price]", "Price" },
        new[] { "Created On", "{Product}.[CreatedOn]", "CreatedOn" } };
    foreach (var column in columns) {
        var headerCell = table.HeaderRow.CreateCellWidget();
        headerCell.CreateWidget<OutSystems.Model.UI.Web.Widgets.ITextWidget>().Text = column[0];
        var sortInstance = headerCell.CreateWidget<OutSystems.Model.UI.Web.Widgets.IWebBlockInstanceWidget>();
        sortInstance.SourceBlock = sortColumn;
        sortInstance.SetArgumentValue(sortColumn.InputParameters.Named("Column"), "\"" + column[1] + "\"");
        sortInstance.OnNotify.Destination = refresh;

        var dataCell = table.DataRow.CreateCellWidget();
        dataCell.CreateWidget<OutSystems.Model.UI.Web.Widgets.IExpressionWidget>().SetValue("ProductTable.List.Current.Product." + column[2]);
    }

    var footer = wrapper.CreateWidget<OutSystems.Model.UI.Web.Widgets.IContainerWidget>();
    var counterInstance = footer.CreateWidget<OutSystems.Model.UI.Web.Widgets.IWebBlockInstanceWidget>();
    counterInstance.SourceBlock = counter;
    counterInstance.SetArgumentValue(counter.InputParameters.Named("StartIndex"), "List_Navigation_GetStartIndex(ProductTable.Id, True)");
    counterInstance.SetArgumentValue(counter.InputParameters.Named("TotalRowCount"), "GetProducts.Count");
    counterInstance.SetArgumentValue(counter.InputParameters.Named("LineCount"), "ProductTable.LineCount");

    var navigationInstance = footer.CreateWidget<OutSystems.Model.UI.Web.Widgets.IWebBlockInstanceWidget>();
    navigationInstance.SourceBlock = navigation;
    navigationInstance.SetArgumentValue(navigation.InputParameters.Named("ListWidgetId"), "ProductTable.Id");
    navigationInstance.SetArgumentValue(navigation.InputParameters.Named("LineCount"), "ProductTable.LineCount");
    navigationInstance.SetArgumentValue(navigation.InputParameters.Named("TotalRowCount"), "GetProducts.Count");
    navigationInstance.SetArgumentValue(navigation.InputParameters.Named("MaxPageNumbers"), "5");
    navigationInstance.OnNotify.Destination = refresh;
}
