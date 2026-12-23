// Add a search box to the existing Product_Table screen of a Traditional Web module, filtering the products by name
// Context: TRADITIONAL WEB module that references RichWidgets. The screen Product_Table in MainFlow (as built by Traditional_AddTableScreenWithSortAndPagination.cs) has the GetProducts aggregate in its Preparation and the ProductTable table inside the ProductTable_Wrapper container.
//
// NOTE — this is the search Service Studio's scaffolding builds: the keyword in a session variable (it survives
// navigation), a "like" filter on the aggregate, and a Filters_Wrapper with the input and the Search / Reset buttons
// above the table. Search and Reset call a new screen action, so the existing refresh action keeps its signature for
// the sort and page links that already call it. A Traditional button submits the page, which redraws the table.

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var screen = eSpace.WebFlows.Named("MainFlow").Nodes.OfType<OutSystems.Model.UI.Web.IWebScreen>().Named("Product_Table");
    var getProducts = screen.Preparation.Nodes.OfType<OutSystems.Model.Logic.Nodes.IAggregateNode>().Named("GetProducts");
    var wrapper = screen.GetAllDescendantsOfType<OutSystems.Model.UI.Web.Widgets.IContainerWidget>().Single(c => c.Name == "ProductTable_Wrapper");
    var table = wrapper.Widgets.OfType<OutSystems.Model.UI.Web.Widgets.ITableRecordsWidget>().Single(t => t.Name == "ProductTable");
    var resetStartIndex = eSpace.References.Named("RichWidgets").ServerActions.Named("List_Navigation_ResetStartIndex");

    var keyword = eSpace.CreateSessionVariable(false, "Product_Table_SearchKeyword");
    keyword.DataType = eSpace.TextType;
    getProducts.AsDatabaseAggregate.CreateFilter("Product.Name like \"%\" + Session.Product_Table_SearchKeyword + \"%\"");

    // Search and Reset: optionally clear the keyword, go back to the first page, then refresh the table.
    var search = screen.CreateScreenAction("SearchProductTable");
    var resetFilters = search.CreateInputParameter("ResetFilters");
    resetFilters.DataType = eSpace.BooleanType;
    var start = search.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var ifReset = search.CreateNode<OutSystems.Model.Logic.Nodes.IIfNode>().ConnectedBelow(start);
    ifReset.SetCondition("ResetFilters");
    var clear = search.CreateNode<OutSystems.Model.Logic.Nodes.IAssignNode>().ToTheRightOf(ifReset);
    clear.Label = "ClearFilters";
    clear.CreateAssignment("Session.Product_Table_SearchKeyword", "\"\"");
    var firstPage = search.CreateNode<OutSystems.Model.Logic.Nodes.IExecuteServerActionNode>("ResetStartIndex").Below(ifReset);
    firstPage.Action = resetStartIndex;
    firstPage.SetArgumentValue(resetStartIndex.InputParameters.Named("ListWidgetId"), "ProductTable.Id");
    ifReset.TrueTarget = clear;
    ifReset.FalseTarget = firstPage;
    clear.Target = firstPage;
    var refreshData = search.CreateNode<OutSystems.Model.Logic.Nodes.IRefreshDataNode>().ConnectedBelow(firstPage);
    refreshData.DataSource = getProducts;
    var ajaxRefresh = search.CreateNode<OutSystems.Model.Logic.Nodes.IAjaxRefreshNode>().ConnectedBelow(refreshData);
    ajaxRefresh.WidgetOrWebBlock = wrapper;
    search.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(ajaxRefresh);

    // A new widget goes to the end of its container: move the filters above the table.
    var filters = wrapper.CreateWidget<OutSystems.Model.UI.Web.Widgets.IContainerWidget>("Filters_Wrapper");
    filters.MoveBeforeSibling(table);
    var searchLabel = filters.CreateWidget<ServiceStudio.Plugin.Widgets.ILabel>();
    searchLabel.SetValue("\"Search\"");
    var searchInput = filters.CreateWidget<OutSystems.Model.UI.Web.Widgets.IInputWidget>("SearchInput");
    searchLabel.TargetWidget = searchInput;
    searchInput.SetVariable("Session.Product_Table_SearchKeyword");
    searchInput.MaxLength = 100;
    var searchButton = filters.CreateWidget<OutSystems.Model.UI.Web.Widgets.IButtonWidget>();
    searchButton.SetLabel("\"Search\"");
    searchButton.IsDefault = true;
    searchButton.OnClick.Destination = search;
    searchButton.OnClick.SetArgumentValue(resetFilters, "False");
    var resetButton = filters.CreateWidget<OutSystems.Model.UI.Web.Widgets.IButtonWidget>();
    resetButton.SetLabel("\"Reset\"");
    resetButton.OnClick.Destination = search;
    resetButton.OnClick.SetArgumentValue(resetFilters, "True");
}
