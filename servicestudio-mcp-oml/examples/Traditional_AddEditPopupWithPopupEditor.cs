// Create a Traditional Web screen Products with a New Product link that opens a popup screen Product_PopupEditor to create a Product
// Context: TRADITIONAL WEB module that references RichWidgets (Popup_Editor, Popup_Editor_Notify, Popup_Editor_Close) and OutSystemsUIWeb (LayoutPopup). The module has a web flow named MainFlow and a server entity named Product (Id, Name Text(100) mandatory).
//
// NOTE — the popup pattern Service Studio's scaffolding produces: the popup is a screen of its own with the
// LayoutPopup layout. The screen behind it has a link to the popup screen and, next to it, a RichWidgets
// Popup_Editor block bound to the link's Id. On save, the popup calls Popup_Editor_Notify (the block's OnNotify
// runs on the screen behind, here to refresh the list) and then Popup_Editor_Close.
// The standard Traditional template does not reference Popup_Editor_Notify, and applyModelApiCode cannot add a
// dependency: ask the user to add it in Manage Dependencies, or close the popup without notifying.

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var mainFlow = eSpace.WebFlows.Named("MainFlow");
    var product = eSpace.Entities.OfType<OutSystems.Model.Data.IServerEntity>().Named("Product");
    var richWidgets = eSpace.References.Named("RichWidgets");
    var popupEditor = richWidgets.WebFlows.Named("RichWidgets").Nodes.OfType<OutSystems.Model.UI.Web.IWebBlockSignature>().Named("Popup_Editor");
    var popupNotify = richWidgets.ServerActions.Named("Popup_Editor_Notify");
    var popupClose = richWidgets.ServerActions.Named("Popup_Editor_Close");
    var layoutPopup = eSpace.References.Named("OutSystemsUIWeb").WebFlows.Named("Layouts").Nodes.OfType<OutSystems.Model.UI.Web.IWebBlockSignature>().Named("LayoutPopup");

    var popup = mainFlow.CreateScreen("Product_PopupEditor");
    // A node created in a UI flow starts at one fixed spot, on top of the previous one: place it beside the others.
    var rightmostNode = mainFlow.Nodes.OfType<OutSystems.Model.IFlowNode>().Where(n => n != popup).OrderBy(n => n.HorizontalPosition).LastOrDefault();
    if (rightmostNode != null) popup.ToTheRightOf(rightmostNode);
    // Marked as a frequent destination: it is reached through the Popup_Editor block, not a direct link.
    popup.IsFrequentDestination = true;
    var productId = popup.CreateInputParameter("ProductId");
    productId.DataType = product.IdentifierType;
    productId.IsMandatory = false;

    var prep = popup.CreatePreparation();
    var prepStart = prep.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var getProduct = prep.CreateNode<OutSystems.Model.Logic.Nodes.IAggregateNode>("GetProductById").ConnectedBelow(prepStart);
    getProduct.AsDatabaseAggregate.CreateSource(product);
    getProduct.AsDatabaseAggregate.CreateFilter("Product.Id = ProductId");
    getProduct.SetMaxRecords("1");
    prep.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(getProduct);

    // The popup screen swaps the default layout for LayoutPopup.
    popup.Widgets.OfType<OutSystems.Model.UI.Web.Widgets.IWebBlockInstanceWidget>().Single().Delete();
    var popupLayout = popup.CreateWidget<OutSystems.Model.UI.Web.Widgets.IWebBlockInstanceWidget>();
    popupLayout.SourceBlock = layoutPopup;
    var popupContent = popupLayout.PlaceholdersContent.Single(p => p.Placeholder.Name == "MainContent");

    var form = popupContent.CreateWidget<ServiceStudio.Plugin.Widgets.IForm>("ProductForm");
    form.SetSourceRecord("GetProductById.List.Current");
    var nameRow = form.CreateWidget<OutSystems.Model.UI.Web.Widgets.IContainerWidget>();
    var nameLabel = nameRow.CreateWidget<ServiceStudio.Plugin.Widgets.ILabel>();
    nameLabel.SetValue("\"Name\"");
    var nameInput = nameRow.CreateWidget<OutSystems.Model.UI.Web.Widgets.IInputWidget>("Product_Name");
    nameInput.SetVariable("ProductForm.Record.Product.Name");
    nameInput.SetMandatory("True");
    nameInput.MaxLength = 100;
    nameLabel.TargetWidget = nameInput;

    // Save: notify the screen behind, then close the popup.
    var save = popup.CreateScreenAction("Save");
    var saveStart = save.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var isValid = save.CreateNode<OutSystems.Model.Logic.Nodes.IIfNode>().ConnectedBelow(saveStart);
    isValid.SetCondition("ProductForm.Valid");
    isValid.FalseTarget = save.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ToTheRightOf(isValid);
    var createOrUpdate = save.CreateNode<OutSystems.Model.Logic.Nodes.IExecuteServerActionNode>("CreateOrUpdateProduct").Below(isValid);
    createOrUpdate.Action = product.CreateOrUpdateAction;
    createOrUpdate.SetArgumentValue(product.CreateOrUpdateAction.InputParameters.Named("Source"), "ProductForm.Record.Product");
    isValid.TrueTarget = createOrUpdate;
    var notify = save.CreateNode<OutSystems.Model.Logic.Nodes.IExecuteServerActionNode>("Popup_Editor_Notify").ConnectedBelow(createOrUpdate);
    notify.Action = popupNotify;
    notify.SetArgumentValue(popupNotify.InputParameters.Named("Argument"), "\"\"");
    var close = save.CreateNode<OutSystems.Model.Logic.Nodes.IExecuteServerActionNode>("Popup_Editor_Close").ConnectedBelow(notify);
    close.Action = popupClose;
    save.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(close);

    var cancel = popup.CreateScreenAction("Cancel");
    var cancelStart = cancel.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var cancelClose = cancel.CreateNode<OutSystems.Model.Logic.Nodes.IExecuteServerActionNode>("Popup_Editor_Close").ConnectedBelow(cancelStart);
    cancelClose.Action = popupClose;
    cancel.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(cancelClose);

    var buttonRow = form.CreateWidget<OutSystems.Model.UI.Web.Widgets.IContainerWidget>();
    var saveButton = buttonRow.CreateWidget<OutSystems.Model.UI.Web.Widgets.IButtonWidget>();
    saveButton.SetLabel("\"Save\"");
    saveButton.IsDefault = true;
    saveButton.OnClick.Destination = save;
    var cancelButton = buttonRow.CreateWidget<OutSystems.Model.UI.Web.Widgets.IButtonWidget>();
    cancelButton.SetLabel("\"Cancel\"");
    cancelButton.OnClick.Destination = cancel;

    var products = mainFlow.CreateScreen("Products");
    rightmostNode = mainFlow.Nodes.OfType<OutSystems.Model.IFlowNode>().Where(n => n != products).OrderBy(n => n.HorizontalPosition).LastOrDefault();
    if (rightmostNode != null) products.ToTheRightOf(rightmostNode);
    products.SetTitle("\"Products\"");
    var listPrep = products.CreatePreparation();
    var listStart = listPrep.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var getProducts = listPrep.CreateNode<OutSystems.Model.Logic.Nodes.IAggregateNode>("GetProducts").ConnectedBelow(listStart);
    getProducts.AsDatabaseAggregate.CreateSource(product);
    listPrep.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(getProducts);

    var layout = products.Widgets.OfType<OutSystems.Model.UI.Web.Widgets.IWebBlockInstanceWidget>().Single();
    var mainContent = layout.PlaceholdersContent.Single(p => p.Placeholder.Name == "MainContent");
    var wrapper = mainContent.CreateWidget<OutSystems.Model.UI.Web.Widgets.IContainerWidget>("Products_Wrapper");
    wrapper.CreateWidget<OutSystems.Model.UI.Web.Widgets.ITextWidget>().Text = "Products: ";
    wrapper.CreateWidget<OutSystems.Model.UI.Web.Widgets.IExpressionWidget>().SetValue("GetProducts.Count");

    var refresh = products.CreateScreenAction("RefreshProducts");
    var refreshStart = refresh.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var refreshData = refresh.CreateNode<OutSystems.Model.Logic.Nodes.IRefreshDataNode>().ConnectedBelow(refreshStart);
    refreshData.DataSource = getProducts;
    var ajaxRefresh = refresh.CreateNode<OutSystems.Model.Logic.Nodes.IAjaxRefreshNode>().ConnectedBelow(refreshData);
    ajaxRefresh.WidgetOrWebBlock = wrapper;
    refresh.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(ajaxRefresh);

    var actions = mainContent.CreateWidget<OutSystems.Model.UI.Web.Widgets.IContainerWidget>();
    var newLink = actions.CreateWidget<OutSystems.Model.UI.Web.Widgets.ILinkWidget>("NewProductLink");
    newLink.CreateWidget<OutSystems.Model.UI.Web.Widgets.ITextWidget>().Text = "New Product";
    newLink.OnClick.Destination = popup;
    newLink.OnClick.SetArgumentValue(productId, "NullIdentifier()");

    // The Popup_Editor block turns the link next to it into a popup opener.
    var popupInstance = actions.CreateWidget<OutSystems.Model.UI.Web.Widgets.IWebBlockInstanceWidget>();
    popupInstance.SourceBlock = popupEditor;
    popupInstance.SetArgumentValue(popupEditor.InputParameters.Named("LinkOrButtonWidgetId"), "NewProductLink.Id");
    popupInstance.SetArgumentValue(popupEditor.InputParameters.Named("Title"), "\"New Product\"");
    popupInstance.OnNotify.Destination = refresh;
}
