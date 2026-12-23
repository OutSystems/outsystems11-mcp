// Create a Reactive popup block ProductPopup that edits a Product, and open it from the Products screen with an Add product button
// Context: REACTIVE module with a UI flow named MainFlow, a server entity named Product (Id, Name, Price), a server action ProductCreateOrUpdate with an input parameter Source (Product), and a screen Products in MainFlow that lists products with the screen aggregate GetProducts (as built by Reactive_AddListScreen.cs). The module's default layout block has the MainContent placeholder.
//
// NOTE — a Reactive popup is a block whose content sits in a Popup widget shown by a Boolean input (SetShowPopup).
// The block does not close itself: it triggers events, and the screen that owns it sets its own variable to False.
// On OnSaved the owner also refreshes its listing: a screen aggregate does not reload by itself after a save.
// Declare only the events the block triggers; an event that is never triggered raises "Unused Block Event".

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var mainFlow = eSpace.MobileFlows.Named("MainFlow");
    var product = eSpace.Entities.OfType<OutSystems.Model.Data.IServerEntity>().Named("Product");

    var productPopup = mainFlow.CreateBlock("ProductPopup");
    // A node created in a UI flow starts at one fixed spot, on top of the previous one: place it beside the others.
    var rightmostNode = mainFlow.Nodes.OfType<OutSystems.Model.IFlowNode>().Where(n => n != productPopup).OrderBy(n => n.HorizontalPosition).LastOrDefault();
    if (rightmostNode != null) productPopup.ToTheRightOf(rightmostNode);
    var isPopupOpen = productPopup.CreateInputParameter("IsPopupOpen");
    isPopupOpen.DataType = eSpace.BooleanType;
    var productId = productPopup.CreateInputParameter("ProductId");
    productId.DataType = product.IdentifierType;
    // Events are mandatory by default: the owner must handle both.
    var onClose = productPopup.CreateEvent("OnClose");
    var onSaved = productPopup.CreateEvent("OnSaved");

    var getProductById = productPopup.CreateScreenAggregate(false, "GetProductById");
    getProductById.SetMaxRecords("1");
    getProductById.AsDatabaseAggregate.CreateSource(product);
    getProductById.AsDatabaseAggregate.CreateFilter("Product.Id = ProductId");

    // The aggregate runs when the block first renders; fetch again when the owner passes another ProductId.
    var onParametersChanged = productPopup.CreateScreenAction("OnParametersChanged");
    var changedStart = onParametersChanged.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var refreshProduct = onParametersChanged.CreateNode<OutSystems.Model.Logic.Nodes.IRefreshDataNode>().ConnectedBelow(changedStart);
    refreshProduct.DataSource = getProductById;
    onParametersChanged.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(refreshProduct);
    productPopup.OnParametersChanged.Destination = onParametersChanged;

    var cancelOnClick = productPopup.CreateScreenAction("CancelOnClick");
    var cancelStart = cancelOnClick.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var triggerOnClose = cancelOnClick.CreateNode<OutSystems.Model.Logic.Nodes.ITriggerNode>("OnClose").ConnectedBelow(cancelStart);
    triggerOnClose.Event = onClose;
    cancelOnClick.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(triggerOnClose);

    // Save through a server action: calling the entity's CreateOrUpdate from a screen action raises a security warning.
    var productCreateOrUpdate = eSpace.ServerActions.Named("ProductCreateOrUpdate");
    var saveOnClick = productPopup.CreateScreenAction("SaveOnClick");
    var saveStart = saveOnClick.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var saveProduct = saveOnClick.CreateNode<OutSystems.Model.Logic.Nodes.IExecuteServerActionNode>("ProductCreateOrUpdate").ConnectedBelow(saveStart);
    saveProduct.Action = productCreateOrUpdate;
    saveProduct.SetArgumentValue(productCreateOrUpdate.InputParameters.Named("Source"), "GetProductById.List.Current.Product");
    var triggerOnSaved = saveOnClick.CreateNode<OutSystems.Model.Logic.Nodes.ITriggerNode>("OnSaved").ConnectedBelow(saveProduct);
    triggerOnSaved.Event = onSaved;
    saveOnClick.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(triggerOnSaved);

    var popup = productPopup.CreateWidget<ServiceStudio.Plugin.NRWidgets.IPopup>();
    popup.SetShowPopup("IsPopupOpen");
    popup.CreateWidget<OutSystems.Model.UI.Mobile.Widgets.ITextWidget>().Text = "Product";
    foreach (var field in new[] { "Name", "Price" }) {
        var fieldLabel = popup.CreateWidget<ServiceStudio.Plugin.NRWidgets.ILabel>();
        fieldLabel.Widgets.ToList().ForEach(w => w.Delete());
        fieldLabel.CreateWidget<OutSystems.Model.UI.Mobile.Widgets.ITextWidget>().Text = field;
        var fieldInput = popup.CreateWidget<ServiceStudio.Plugin.NRWidgets.IInput>(field + "Input");
        fieldInput.SetVariable("GetProductById.List.Current.Product." + field);
        fieldLabel.TargetWidget = fieldInput;
    }
    var cancelLink = popup.CreateWidget<ServiceStudio.Plugin.NRWidgets.ILink>();
    ((OutSystems.Model.UI.Mobile.Widgets.ITextWidget)cancelLink.Widgets.First()).Text = "Cancel";
    cancelLink.OnClick.Destination = cancelOnClick;
    var saveButton = popup.CreateWidget<ServiceStudio.Plugin.NRWidgets.IButton>();
    ((OutSystems.Model.UI.Mobile.Widgets.ITextWidget)saveButton.Widgets.First()).Text = "Save";
    saveButton.OnClick.Destination = saveOnClick;

    // The owner screen keeps the open state and the product to edit, closes the popup on both events and
    // refreshes the listing after a save.
    var productsScreen = mainFlow.Nodes.OfType<OutSystems.Model.UI.Mobile.IMobileScreen>().Named("Products");
    var showProductPopup = productsScreen.CreateLocalVariable("ShowProductPopup");
    showProductPopup.DataType = eSpace.BooleanType;
    var selectedProductId = productsScreen.CreateLocalVariable("SelectedProductId");
    selectedProductId.DataType = product.IdentifierType;

    var addProductOnClick = productsScreen.CreateScreenAction("AddProductOnClick");
    var addStart = addProductOnClick.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var openPopup = addProductOnClick.CreateNode<OutSystems.Model.Logic.Nodes.IAssignNode>().ConnectedBelow(addStart);
    openPopup.CreateAssignment("SelectedProductId", "NullIdentifier()");
    openPopup.CreateAssignment("ShowProductPopup", "True");
    addProductOnClick.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(openPopup);

    var closeProductPopup = productsScreen.CreateScreenAction("CloseProductPopup");
    var closeStart = closeProductPopup.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var closePopup = closeProductPopup.CreateNode<OutSystems.Model.Logic.Nodes.IAssignNode>().ConnectedBelow(closeStart);
    closePopup.CreateAssignment("ShowProductPopup", "False");
    closeProductPopup.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(closePopup);

    var productPopupOnSaved = productsScreen.CreateScreenAction("ProductPopupOnSaved");
    var savedStart = productPopupOnSaved.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var closeAfterSave = productPopupOnSaved.CreateNode<OutSystems.Model.Logic.Nodes.IAssignNode>().ConnectedBelow(savedStart);
    closeAfterSave.CreateAssignment("ShowProductPopup", "False");
    var refreshProducts = productPopupOnSaved.CreateNode<OutSystems.Model.Logic.Nodes.IRefreshDataNode>().ConnectedBelow(closeAfterSave);
    refreshProducts.DataSource = productsScreen.ScreenAggregates.Named("GetProducts");
    productPopupOnSaved.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(refreshProducts);

    var layout = productsScreen.Widgets.OfType<OutSystems.Model.UI.Mobile.Widgets.IMobileBlockInstanceWidget>().Single();
    var mainContent = layout.PlaceholdersContent.Single(p => p.Placeholder.Name == "MainContent");
    var addButton = mainContent.CreateWidget<ServiceStudio.Plugin.NRWidgets.IButton>();
    ((OutSystems.Model.UI.Mobile.Widgets.ITextWidget)addButton.Widgets.First()).Text = "Add product";
    addButton.OnClick.Destination = addProductOnClick;

    var popupInstance = mainContent.CreateWidget<OutSystems.Model.UI.Mobile.Widgets.IMobileBlockInstanceWidget>();
    popupInstance.SourceBlock = productPopup;
    popupInstance.SetArgumentValue(isPopupOpen, "ShowProductPopup");
    popupInstance.SetArgumentValue(productId, "SelectedProductId");
    popupInstance.EventHandlers.Single(e => e.Event.Name == "OnClose").Handler = closeProductPopup;
    popupInstance.EventHandlers.Single(e => e.Event.Name == "OnSaved").Handler = productPopupOnSaved;
}
