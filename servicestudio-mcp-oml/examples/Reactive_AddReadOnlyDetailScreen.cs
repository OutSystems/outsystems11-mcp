// Add a Reactive screen ProductView that shows one Product record read-only
// Context: REACTIVE module with a UI flow named MainFlow and a server entity named Product (Id, Name, Price, CreatedOn). The module's default layout block has the Title and MainContent placeholders.
//
// NOTE — Reactive has no ShowRecord widget: fetch the record with a screen aggregate filtered by the Id input and
// show each attribute as a label and an expression. The If shows a message once the fetch ends with no record.

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var mainFlow = eSpace.MobileFlows.Named("MainFlow");
    var product = eSpace.Entities.OfType<OutSystems.Model.Data.IServerEntity>().Named("Product");

    var screen = mainFlow.CreateScreen("ProductView");
    // A node created in a UI flow starts at one fixed spot, on top of the previous one: place it beside the others.
    var rightmostNode = mainFlow.Nodes.OfType<OutSystems.Model.IFlowNode>().Where(n => n != screen).OrderBy(n => n.HorizontalPosition).LastOrDefault();
    if (rightmostNode != null) screen.ToTheRightOf(rightmostNode);
    var productId = screen.CreateInputParameter("ProductId");
    productId.DataType = product.IdentifierType;
    productId.IsMandatory = true;
    var layout = screen.Widgets.OfType<OutSystems.Model.UI.Mobile.Widgets.IMobileBlockInstanceWidget>().Single();
    layout.PlaceholdersContent.Single(p => p.Placeholder.Name == "Title")
        .CreateWidget<OutSystems.Model.UI.Mobile.Widgets.ITextWidget>().Text = "Product";
    var mainContent = layout.PlaceholdersContent.Single(p => p.Placeholder.Name == "MainContent");

    var getProduct = screen.CreateScreenAggregate(false, "GetProductById");
    getProduct.AsDatabaseAggregate.CreateSource(product);
    getProduct.AsDatabaseAggregate.CreateFilter("Product.Id = ProductId");
    getProduct.SetMaxRecords("1");

    var found = mainContent.CreateWidget<OutSystems.Model.UI.Mobile.Widgets.IIfWidget>();
    found.SetCondition("GetProductById.IsDataFetched and GetProductById.List.Empty");
    found.TrueBranch.CreateWidget<OutSystems.Model.UI.Mobile.Widgets.ITextWidget>().Text = "Product not found.";
    var fields = new[] {
        new[] { "Name", "GetProductById.List.Current.Product.Name" },
        new[] { "Price", "GetProductById.List.Current.Product.Price" },
        new[] { "Created On", "GetProductById.List.Current.Product.CreatedOn" } };
    foreach (var field in fields) {
        var row = found.FalseBranch.CreateWidget<ServiceStudio.Plugin.NRWidgets.IContainer>();
        row.CreateWidget<ServiceStudio.Plugin.NRWidgets.IContainer>()
            .CreateWidget<OutSystems.Model.UI.Mobile.Widgets.ITextWidget>().Text = field[0];
        row.CreateWidget<ServiceStudio.Plugin.NRWidgets.IContainer>()
            .CreateWidget<ServiceStudio.Plugin.NRWidgets.IExpression>().SetValue(field[1]);
    }
}
