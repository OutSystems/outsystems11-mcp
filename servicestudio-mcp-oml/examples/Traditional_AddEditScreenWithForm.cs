// Create a Traditional Web screen Product_Edit that creates or edits a Product record in a form and saves it
// Context: TRADITIONAL WEB module that references RichWidgets (Feedback_Message). The module has a web flow named MainFlow and a server entity named Product (Id, Name Text(100) mandatory, Price Decimal, IsActive Boolean). The module's default layout block has the MainContent placeholder.
//
// NOTE — the edit screen pattern Service Studio's scaffolding produces: an optional ProductId input, an
// aggregate in the Preparation that fetches the record (an empty record when ProductId is null, so the same
// screen creates and edits), a Form bound to that record with one Label + input row per attribute, and a Save
// screen action that checks the form, calls the entity's CreateOrUpdate action and comes back to the screen.
// The older EditRecord widget is built differently: edit.CreateRow() → row.CreateCellWidget() → the widgets,
// with each input's ValidationParent set to the EditRecord.

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var mainFlow = eSpace.WebFlows.Named("MainFlow");
    var product = eSpace.Entities.OfType<OutSystems.Model.Data.IServerEntity>().Named("Product");
    var feedbackMessage = eSpace.References.Named("RichWidgets").ServerActions.Named("Feedback_Message");

    var screen = mainFlow.CreateScreen("Product_Edit");
    // A node created in a UI flow starts at one fixed spot, on top of the previous one: place it beside the others.
    var rightmostNode = mainFlow.Nodes.OfType<OutSystems.Model.IFlowNode>().Where(n => n != screen).OrderBy(n => n.HorizontalPosition).LastOrDefault();
    if (rightmostNode != null) screen.ToTheRightOf(rightmostNode);
    screen.SetTitle("If(GetProductById.List.Current.Product.Id = NullIdentifier(), \"New Product\", \"Edit Product\")");
    var productId = screen.CreateInputParameter("ProductId");
    productId.DataType = product.IdentifierType;
    productId.IsMandatory = false;

    // The Preparation fetches the record to edit; with no ProductId the form starts empty.
    var prep = screen.CreatePreparation();
    var prepStart = prep.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var getProduct = prep.CreateNode<OutSystems.Model.Logic.Nodes.IAggregateNode>("GetProductById").ConnectedBelow(prepStart);
    getProduct.AsDatabaseAggregate.CreateSource(product);
    getProduct.AsDatabaseAggregate.CreateFilter("Product.Id = ProductId");
    getProduct.SetMaxRecords("1");
    prep.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(getProduct);

    var layout = screen.Widgets.OfType<OutSystems.Model.UI.Web.Widgets.IWebBlockInstanceWidget>().Single();
    var mainContent = layout.PlaceholdersContent.Single(p => p.Placeholder.Name == "MainContent");
    var form = mainContent.CreateWidget<ServiceStudio.Plugin.Widgets.IForm>("ProductForm");
    form.SetSourceRecord("GetProductById.List.Current");

    // Each input's MaxLength matches the attribute's Length (37 for Decimal), or TrueChange warns.
    var nameRow = form.CreateWidget<OutSystems.Model.UI.Web.Widgets.IContainerWidget>();
    var nameLabel = nameRow.CreateWidget<ServiceStudio.Plugin.Widgets.ILabel>();
    nameLabel.SetValue("\"Name\"");
    var nameInput = nameRow.CreateWidget<OutSystems.Model.UI.Web.Widgets.IInputWidget>("Product_Name");
    nameInput.SetVariable("ProductForm.Record.Product.Name");
    nameInput.SetMandatory("True");
    nameInput.MaxLength = 100;
    nameLabel.TargetWidget = nameInput;

    var priceRow = form.CreateWidget<OutSystems.Model.UI.Web.Widgets.IContainerWidget>();
    var priceLabel = priceRow.CreateWidget<ServiceStudio.Plugin.Widgets.ILabel>();
    priceLabel.SetValue("\"Price\"");
    var priceInput = priceRow.CreateWidget<OutSystems.Model.UI.Web.Widgets.IInputWidget>("Product_Price");
    priceInput.SetVariable("ProductForm.Record.Product.Price");
    priceInput.MaxLength = 37;
    priceLabel.TargetWidget = priceInput;

    var activeRow = form.CreateWidget<OutSystems.Model.UI.Web.Widgets.IContainerWidget>();
    var activeLabel = activeRow.CreateWidget<ServiceStudio.Plugin.Widgets.ILabel>();
    activeLabel.SetValue("\"Is Active\"");
    var activeInput = activeRow.CreateWidget<OutSystems.Model.UI.Web.Widgets.ICheckBoxWidget>("Product_IsActive");
    activeInput.SetVariable("ProductForm.Record.Product.IsActive");
    activeLabel.TargetWidget = activeInput;

    // Save: only a valid form is saved; then a message, and back to the screen showing the saved record.
    var save = screen.CreateScreenAction("Save");
    var saveStart = save.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var isValid = save.CreateNode<OutSystems.Model.Logic.Nodes.IIfNode>().ConnectedBelow(saveStart);
    isValid.SetCondition("ProductForm.Valid");
    isValid.FalseTarget = save.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ToTheRightOf(isValid);
    var createOrUpdate = save.CreateNode<OutSystems.Model.Logic.Nodes.IExecuteServerActionNode>("CreateOrUpdateProduct").Below(isValid);
    createOrUpdate.Action = product.CreateOrUpdateAction;
    createOrUpdate.SetArgumentValue(product.CreateOrUpdateAction.InputParameters.Named("Source"), "ProductForm.Record.Product");
    isValid.TrueTarget = createOrUpdate;
    var feedback = save.CreateNode<OutSystems.Model.Logic.Nodes.IExecuteServerActionNode>("Feedback_Message").ConnectedBelow(createOrUpdate);
    feedback.Action = feedbackMessage;
    feedback.SetArgumentValue(feedbackMessage.InputParameters.Named("MessageText"), "\"Product saved.\"");
    feedback.SetArgumentValue(feedbackMessage.InputParameters.Named("MessageType"), "Entities.MessageType.Success");
    var backToScreen = save.CreateNode<OutSystems.Model.Logic.Nodes.IDestinationNode>().ConnectedBelow(feedback);
    backToScreen.Destination = screen;
    backToScreen.SetArgumentValue(productId, "CreateOrUpdateProduct.Id");

    var buttonRow = form.CreateWidget<OutSystems.Model.UI.Web.Widgets.IContainerWidget>();
    var saveButton = buttonRow.CreateWidget<OutSystems.Model.UI.Web.Widgets.IButtonWidget>();
    saveButton.SetLabel("\"Save\"");
    saveButton.IsDefault = true;
    saveButton.OnClick.Destination = save;
}
