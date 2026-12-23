// Add a Traditional Web screen Product_Show that shows one Product record read-only, with a ShowRecord widget
// Context: TRADITIONAL WEB module with a web flow named MainFlow and a server entity named Product (Id, Name, Price, CreatedOn). The module's default layout block has the Title and MainContent placeholders.
//
// NOTE — the detail screen Service Studio's scaffolding builds: the record's Id as a mandatory input, an aggregate
// filtered by that Id in the Preparation, and a ShowRecord with one row per attribute (a label cell and a value cell
// bound to "<ShowRecord>.Record.<Entity>.<Attribute>"). Rows come from CreateRow() and cells from CreateCellWidget():
// CreateWidget does not exist on the ShowRecord or its rows, and the CreateCell listed in the generated docs does not
// exist either.

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var mainFlow = eSpace.WebFlows.Named("MainFlow");
    var product = eSpace.Entities.OfType<OutSystems.Model.Data.IServerEntity>().Named("Product");

    var screen = mainFlow.CreateScreen("Product_Show");
    // A node created in a UI flow starts at one fixed spot, on top of the previous one: place it beside the others.
    var rightmostNode = mainFlow.Nodes.OfType<OutSystems.Model.IFlowNode>().Where(n => n != screen).OrderBy(n => n.HorizontalPosition).LastOrDefault();
    if (rightmostNode != null) screen.ToTheRightOf(rightmostNode);
    screen.SetTitle("\"Product\"");
    var productId = screen.CreateInputParameter("ProductId");
    productId.DataType = product.IdentifierType;
    productId.IsMandatory = true;
    var layout = screen.Widgets.OfType<OutSystems.Model.UI.Web.Widgets.IWebBlockInstanceWidget>().Single();
    layout.PlaceholdersContent.Single(p => p.Placeholder.Name == "Title")
        .CreateWidget<OutSystems.Model.UI.Web.Widgets.ITextWidget>().Text = "Product";
    var mainContent = layout.PlaceholdersContent.Single(p => p.Placeholder.Name == "MainContent");

    var prep = screen.CreatePreparation();
    var prepStart = prep.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var getProduct = prep.CreateNode<OutSystems.Model.Logic.Nodes.IAggregateNode>("GetProductById").ConnectedBelow(prepStart);
    getProduct.AsDatabaseAggregate.CreateSource(product);
    getProduct.AsDatabaseAggregate.CreateFilter("Product.Id = ProductId");
    getProduct.SetMaxRecords("1");
    prep.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(getProduct);

    var show = mainContent.CreateWidget<OutSystems.Model.UI.Web.Widgets.IShowRecordWidget>("ProductShow");
    show.SetSourceRecord("GetProductById.List.Current");
    var fields = new[] {
        new[] { "Name", "ProductShow.Record.Product.Name" },
        new[] { "Price", "ProductShow.Record.Product.Price" },
        new[] { "Created On", "ProductShow.Record.Product.CreatedOn" } };
    foreach (var field in fields) {
        var row = show.CreateRow();
        row.CreateCellWidget().CreateWidget<OutSystems.Model.UI.Web.Widgets.ITextWidget>().Text = field[0];
        row.CreateCellWidget().CreateWidget<OutSystems.Model.UI.Web.Widgets.IExpressionWidget>().SetValue(field[1]);
    }
}
