// Create a Reactive screen Products that lists Product records in a table with search, sortable columns, pagination and a link to the detail screen
// Context: REACTIVE module that references OutSystemsUI (Pagination block). The module has a UI flow named MainFlow, a server entity named Product (Id, Name, Price, CreatedOn), and a screen ProductDetail with an input parameter ProductId. The module's default layout block has the Title and MainContent placeholders.
//
// NOTE — the table pattern Service Studio's scaffolding produces in Reactive: TableRecords with HeaderCell / RowCell
// columns, an OnSort screen action that toggles " DESC", and the OutSystemsUI Pagination block driven by the
// StartIndex / MaxRecords local variables. The aggregate fetches At Start; actions refresh it with Refresh Data.

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var mainFlow = eSpace.MobileFlows.Named("MainFlow");
    var product = eSpace.Entities.OfType<OutSystems.Model.Data.IServerEntity>().Named("Product");
    var productDetail = mainFlow.Nodes.OfType<OutSystems.Model.UI.Mobile.IMobileScreen>().Named("ProductDetail");
    var pagination = eSpace.References.Named("OutSystemsUI").MobileFlows.Named("Navigation")
        .Nodes.OfType<OutSystems.Model.UI.Mobile.IMobileBlockSignature>().Named("Pagination");

    // CreateScreen already adds the module's default layout block: the content goes in its placeholders.
    var screen = mainFlow.CreateScreen("Products");
    // A node created in a UI flow starts at one fixed spot, on top of the previous one: place it beside the others.
    var rightmostNode = mainFlow.Nodes.OfType<OutSystems.Model.IFlowNode>().Where(n => n != screen).OrderBy(n => n.HorizontalPosition).LastOrDefault();
    if (rightmostNode != null) screen.ToTheRightOf(rightmostNode);
    var layout = screen.Widgets.OfType<OutSystems.Model.UI.Mobile.Widgets.IMobileBlockInstanceWidget>().Single();
    var title = layout.PlaceholdersContent.Single(p => p.Placeholder.Name == "Title");
    title.CreateWidget<OutSystems.Model.UI.Mobile.Widgets.ITextWidget>().Text = "Products";
    var mainContent = layout.PlaceholdersContent.Single(p => p.Placeholder.Name == "MainContent");

    var searchKeyword = screen.CreateLocalVariable("SearchKeyword");
    searchKeyword.DataType = eSpace.TextType;
    // The dynamic sort reads this text; the default order and its direction go here, not in SortDirection.
    var tableSort = screen.CreateLocalVariable("TableSort");
    tableSort.DataType = eSpace.TextType;
    tableSort.SetDefaultValue("\"{Product}.[CreatedOn] DESC\"");
    var startIndex = screen.CreateLocalVariable("StartIndex");
    startIndex.DataType = eSpace.IntegerType;
    var maxRecords = screen.CreateLocalVariable("MaxRecords");
    maxRecords.DataType = eSpace.IntegerType;
    maxRecords.SetDefaultValue("10");

    var getProducts = screen.CreateScreenAggregate(false, "GetProducts");
    getProducts.SetMaxRecords("MaxRecords");
    getProducts.SetStartIndex("StartIndex");
    getProducts.AsDatabaseAggregate.CreateSource(product);
    getProducts.AsDatabaseAggregate.CreateFilter("Product.Name like \"%\" + SearchKeyword + \"%\"");
    var sort = getProducts.AsDatabaseAggregate.CreateSort();
    sort.SetAttribute("TableSort");
    sort.IsDynamic = true;

    // Search and Reset: back to the first page, optionally clearing the keyword, then refresh.
    var refreshProducts = screen.CreateScreenAction("RefreshProducts");
    var resetFilter = refreshProducts.CreateInputParameter("ResetFilter");
    resetFilter.DataType = eSpace.BooleanType;
    var refreshStart = refreshProducts.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var ifReset = refreshProducts.CreateNode<OutSystems.Model.Logic.Nodes.IIfNode>().ConnectedBelow(refreshStart);
    ifReset.SetCondition("ResetFilter");
    var clearKeyword = refreshProducts.CreateNode<OutSystems.Model.Logic.Nodes.IAssignNode>().ToTheRightOf(ifReset);
    clearKeyword.CreateAssignment("SearchKeyword", "\"\"");
    ifReset.TrueTarget = clearKeyword;
    var firstPage = refreshProducts.CreateNode<OutSystems.Model.Logic.Nodes.IAssignNode>().Below(ifReset);
    firstPage.CreateAssignment("StartIndex", "0");
    ifReset.FalseTarget = firstPage;
    clearKeyword.Target = firstPage;
    var refreshOnSearch = refreshProducts.CreateNode<OutSystems.Model.Logic.Nodes.IRefreshDataNode>().ConnectedBelow(firstPage);
    refreshOnSearch.DataSource = getProducts;
    refreshProducts.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(refreshOnSearch);

    // A second click on the same column flips the direction; any sort change goes back to the first page.
    var onSort = screen.CreateScreenAction("ProductTableOnSort");
    var sortBy = onSort.CreateInputParameter("SortBy");
    sortBy.DataType = eSpace.TextType;
    var sortStart = onSort.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var ifSameColumn = onSort.CreateNode<OutSystems.Model.Logic.Nodes.IIfNode>().ConnectedBelow(sortStart);
    ifSameColumn.SetCondition("TableSort = SortBy and SortBy <> \"\"");
    var sortDescending = onSort.CreateNode<OutSystems.Model.Logic.Nodes.IAssignNode>().ToTheRightOf(ifSameColumn);
    sortDescending.CreateAssignment("TableSort", "SortBy + \" DESC\"");
    ifSameColumn.TrueTarget = sortDescending;
    var sortAscending = onSort.CreateNode<OutSystems.Model.Logic.Nodes.IAssignNode>().Below(ifSameColumn);
    sortAscending.CreateAssignment("TableSort", "SortBy");
    ifSameColumn.FalseTarget = sortAscending;
    var sortFirstPage = onSort.CreateNode<OutSystems.Model.Logic.Nodes.IAssignNode>().ConnectedBelow(sortAscending);
    sortFirstPage.CreateAssignment("StartIndex", "0");
    sortDescending.Target = sortFirstPage;
    var refreshOnSort = onSort.CreateNode<OutSystems.Model.Logic.Nodes.IRefreshDataNode>().ConnectedBelow(sortFirstPage);
    refreshOnSort.DataSource = getProducts;
    onSort.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(refreshOnSort);

    var onNavigate = screen.CreateScreenAction("OnPaginationNavigate");
    var newStartIndex = onNavigate.CreateInputParameter("NewStartIndex");
    newStartIndex.DataType = eSpace.IntegerType;
    var navigateStart = onNavigate.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var setStartIndex = onNavigate.CreateNode<OutSystems.Model.Logic.Nodes.IAssignNode>().ConnectedBelow(navigateStart);
    setStartIndex.CreateAssignment("StartIndex", "NewStartIndex");
    var refreshOnNavigate = onNavigate.CreateNode<OutSystems.Model.Logic.Nodes.IRefreshDataNode>().ConnectedBelow(setStartIndex);
    refreshOnNavigate.DataSource = getProducts;
    onNavigate.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(refreshOnNavigate);

    var wrapper = mainContent.CreateWidget<ServiceStudio.Plugin.NRWidgets.IContainer>("ProductTable_Wrapper");

    var filters = wrapper.CreateWidget<ServiceStudio.Plugin.NRWidgets.IContainer>("Filters_Wrapper");
    var searchLabel = filters.CreateWidget<ServiceStudio.Plugin.NRWidgets.ILabel>();
    searchLabel.Widgets.ToList().ForEach(w => w.Delete());
    searchLabel.CreateWidget<OutSystems.Model.UI.Mobile.Widgets.ITextWidget>().Text = "Search";
    var searchInput = filters.CreateWidget<ServiceStudio.Plugin.NRWidgets.IInput>("SearchInput");
    searchLabel.TargetWidget = searchInput;
    searchInput.SetVariable("SearchKeyword");
    var searchButton = filters.CreateWidget<ServiceStudio.Plugin.NRWidgets.IButton>();
    ((OutSystems.Model.UI.Mobile.Widgets.ITextWidget)searchButton.Widgets.First()).Text = "Search";
    searchButton.OnClick.Destination = refreshProducts;
    searchButton.OnClick.SetArgumentValue(resetFilter, "False");
    var resetButton = filters.CreateWidget<ServiceStudio.Plugin.NRWidgets.IButton>();
    ((OutSystems.Model.UI.Mobile.Widgets.ITextWidget)resetButton.Widgets.First()).Text = "Reset";
    resetButton.OnClick.Destination = refreshProducts;
    resetButton.OnClick.SetArgumentValue(resetFilter, "True");

    var table = wrapper.CreateWidget<ServiceStudio.Plugin.NRWidgets.ITableRecords>("ProductTable");
    table.SetSource("GetProducts.List");
    table.OnSort.Destination = onSort;
    table.OnSort.SetArgumentValue(sortBy, "ClickedColumn");

    var columns = new[] {
        new[] { "Name", "Product.Name" },
        new[] { "Price", "Product.Price" },
        new[] { "Created On", "Product.CreatedOn" } };
    foreach (var column in columns) {
        var headerCell = table.HeaderRow.CreateWidget<ServiceStudio.Plugin.NRWidgets.IHeaderCell>();
        headerCell.SetSortAttribute(column[1]);
        headerCell.SetSource("GetProducts.List");
        headerCell.CreateWidget<OutSystems.Model.UI.Mobile.Widgets.ITextWidget>().Text = column[0];
    }

    // The Name column links to the detail screen; a new Link comes with a default text, removed first.
    var nameCell = table.Row.CreateWidget<ServiceStudio.Plugin.NRWidgets.IRowCell>();
    var detailLink = nameCell.CreateWidget<ServiceStudio.Plugin.NRWidgets.ILink>();
    detailLink.Widgets.ToList().ForEach(w => w.Delete());
    detailLink.CreateWidget<ServiceStudio.Plugin.NRWidgets.IExpression>().SetValue("GetProducts.List.Current.Product.Name");
    detailLink.OnClick.Destination = productDetail;
    detailLink.OnClick.SetArgumentValue(productDetail.InputParameters.Named("ProductId"), "GetProducts.List.Current.Product.Id");
    table.Row.CreateWidget<ServiceStudio.Plugin.NRWidgets.IRowCell>()
        .CreateWidget<ServiceStudio.Plugin.NRWidgets.IExpression>().SetValue("GetProducts.List.Current.Product.Price");
    table.Row.CreateWidget<ServiceStudio.Plugin.NRWidgets.IRowCell>()
        .CreateWidget<ServiceStudio.Plugin.NRWidgets.IExpression>().SetValue("GetProducts.List.Current.Product.CreatedOn");

    var paginationInstance = wrapper.CreateWidget<OutSystems.Model.UI.Mobile.Widgets.IMobileBlockInstanceWidget>();
    paginationInstance.SourceBlock = pagination;
    paginationInstance.SetArgumentValue(pagination.InputParameters.Named("TotalCount"), "GetProducts.Count");
    paginationInstance.SetArgumentValue(pagination.InputParameters.Named("MaxRecords"), "MaxRecords");
    paginationInstance.SetArgumentValue(pagination.InputParameters.Named("StartIndex"), "StartIndex");
    var onNavigateHandler = paginationInstance.EventHandlers.Single(e => e.Event.Name == "OnNavigate");
    onNavigateHandler.Handler = onNavigate;
    onNavigateHandler.SetArgumentValue(newStartIndex, "NewStartIndex");
}
