// Add a search box to the existing Products screen of a Reactive module, filtering the products by name
// Context: REACTIVE module. The screen Products in MainFlow lists Product records: a local variable StartIndex, the screen aggregate GetProducts (Start Index = StartIndex) and the ProductTable table inside the ProductTable_Wrapper container, with no search yet.
//
// NOTE — the keyword is a local variable used by a "like" filter on the aggregate. Search and Reset call a new
// screen action that optionally clears the keyword, goes back to the first page and refreshes the aggregate; the
// filters go above the table. Reactive_AddListScreen.cs builds the same search on a new screen.

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var screen = eSpace.MobileFlows.Named("MainFlow").Nodes.OfType<OutSystems.Model.UI.Mobile.IMobileScreen>().Named("Products");
    var getProducts = screen.ScreenAggregates.Single(a => a.Name == "GetProducts");
    var wrapper = screen.GetAllDescendantsOfType<ServiceStudio.Plugin.NRWidgets.IContainer>().Single(c => c.Name == "ProductTable_Wrapper");
    var table = wrapper.Widgets.OfType<ServiceStudio.Plugin.NRWidgets.ITableRecords>().Single(t => t.Name == "ProductTable");

    var searchKeyword = screen.CreateLocalVariable("SearchKeyword");
    searchKeyword.DataType = eSpace.TextType;
    getProducts.AsDatabaseAggregate.CreateFilter("Product.Name like \"%\" + SearchKeyword + \"%\"");

    var search = screen.CreateScreenAction("SearchProducts");
    var resetFilter = search.CreateInputParameter("ResetFilter");
    resetFilter.DataType = eSpace.BooleanType;
    var start = search.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var ifReset = search.CreateNode<OutSystems.Model.Logic.Nodes.IIfNode>().ConnectedBelow(start);
    ifReset.SetCondition("ResetFilter");
    var clear = search.CreateNode<OutSystems.Model.Logic.Nodes.IAssignNode>().ToTheRightOf(ifReset);
    clear.CreateAssignment("SearchKeyword", "\"\"");
    var firstPage = search.CreateNode<OutSystems.Model.Logic.Nodes.IAssignNode>().Below(ifReset);
    firstPage.CreateAssignment("StartIndex", "0");
    ifReset.TrueTarget = clear;
    ifReset.FalseTarget = firstPage;
    clear.Target = firstPage;
    var refreshData = search.CreateNode<OutSystems.Model.Logic.Nodes.IRefreshDataNode>().ConnectedBelow(firstPage);
    refreshData.DataSource = getProducts;
    search.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(refreshData);

    // A new widget goes to the end of its container: move the filters above the table.
    var filters = wrapper.CreateWidget<ServiceStudio.Plugin.NRWidgets.IContainer>("Filters_Wrapper");
    filters.MoveBeforeSibling(table);
    var searchLabel = filters.CreateWidget<ServiceStudio.Plugin.NRWidgets.ILabel>();
    searchLabel.Widgets.ToList().ForEach(w => w.Delete());
    searchLabel.CreateWidget<OutSystems.Model.UI.Mobile.Widgets.ITextWidget>().Text = "Search";
    var searchInput = filters.CreateWidget<ServiceStudio.Plugin.NRWidgets.IInput>("SearchInput");
    searchLabel.TargetWidget = searchInput;
    searchInput.SetVariable("SearchKeyword");
    var searchButton = filters.CreateWidget<ServiceStudio.Plugin.NRWidgets.IButton>();
    ((OutSystems.Model.UI.Mobile.Widgets.ITextWidget)searchButton.Widgets.First()).Text = "Search";
    searchButton.OnClick.Destination = search;
    searchButton.OnClick.SetArgumentValue(resetFilter, "False");
    var resetButton = filters.CreateWidget<ServiceStudio.Plugin.NRWidgets.IButton>();
    ((OutSystems.Model.UI.Mobile.Widgets.ITextWidget)resetButton.Widgets.First()).Text = "Reset";
    resetButton.OnClick.Destination = search;
    resetButton.OnClick.SetArgumentValue(resetFilter, "True");
}
