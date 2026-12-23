// Create a Traditional Web block ProductModal with an OutSystems UI Web modal, and a screen Products_Modal that opens it and handles its CLOSE event
// Context: TRADITIONAL WEB module that references OutSystemsUIWeb (Content/Modal and the ToggleModal action). The module has the web flows MainFlow and Common.
//
// NOTE — the modal lives in a block of its own: the block opens the modal in its Preparation when its ShowModal
// input is True (ToggleModal on the Modal instance's Id), and its Close link toggles it again and triggers a
// CLOSE event. The screen keeps ShowModal in a local variable, flips it in Ajax screen actions and refreshes the
// container that holds the block. A block event is mandatory: every instance must handle it.
// When the module does not reference OutSystemsUIWeb, use the RichWidgets popup instead
// (Traditional_AddEditPopupWithPopupEditor.cs).

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var outSystemsUIWeb = eSpace.References.Named("OutSystemsUIWeb");
    var modalBlock = outSystemsUIWeb.WebFlows.Named("Content").Nodes.OfType<OutSystems.Model.UI.Web.IWebBlockSignature>().Named("Modal");
    var toggleModal = outSystemsUIWeb.ServerActions.Named("ToggleModal");

    // The block: opens the modal when ShowModal is True, and raises CLOSE when the user closes it.
    var common = eSpace.WebFlows.Named("Common");
    var block = common.CreateBlock("ProductModal");
    // A node created in a UI flow starts at one fixed spot, on top of the previous one: place it beside the others.
    var rightmostNode = common.Nodes.OfType<OutSystems.Model.IFlowNode>().Where(n => n != block).OrderBy(n => n.HorizontalPosition).LastOrDefault();
    if (rightmostNode != null) block.ToTheRightOf(rightmostNode);
    var showModal = block.CreateInputParameter("ShowModal");
    showModal.DataType = eSpace.BooleanType;
    var closeEvent = block.CreateEvent("CLOSE");

    var modal = block.CreateWidget<OutSystems.Model.UI.Web.Widgets.IWebBlockInstanceWidget>("ModalWidget");
    modal.SourceBlock = modalBlock;
    modal.PlaceholdersContent.Single(p => p.Placeholder.Name == "Title")
        .CreateWidget<OutSystems.Model.UI.Web.Widgets.ITextWidget>().Text = "Product details";
    modal.PlaceholdersContent.Single(p => p.Placeholder.Name == "Content")
        .CreateWidget<OutSystems.Model.UI.Web.Widgets.ITextWidget>().Text = "Modal content goes here.";

    var prep = block.CreatePreparation();
    var prepStart = prep.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var isShown = prep.CreateNode<OutSystems.Model.Logic.Nodes.IIfNode>().ConnectedBelow(prepStart);
    isShown.SetCondition("ShowModal");
    isShown.FalseTarget = prep.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ToTheRightOf(isShown);
    var open = prep.CreateNode<OutSystems.Model.Logic.Nodes.IExecuteServerActionNode>("ToggleModal").Below(isShown);
    open.Action = toggleModal;
    open.SetArgumentValue(toggleModal.InputParameters.Named("WidgetId"), "ModalWidget.Id");
    isShown.TrueTarget = open;
    prep.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(open);

    var close = block.CreateScreenAction("CloseModal");
    var closeStart = close.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var hide = close.CreateNode<OutSystems.Model.Logic.Nodes.IExecuteServerActionNode>("ToggleModal").ConnectedBelow(closeStart);
    hide.Action = toggleModal;
    hide.SetArgumentValue(toggleModal.InputParameters.Named("WidgetId"), "ModalWidget.Id");
    var trigger = close.CreateNode<OutSystems.Model.Logic.Nodes.ITriggerNode>("CLOSE").ConnectedBelow(hide);
    trigger.Event = closeEvent;
    close.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(trigger);

    // Only links take an Ajax method; a button's OnClick has no Method.
    var closeLink = modal.PlaceholdersContent.Single(p => p.Placeholder.Name == "Footer")
        .CreateWidget<OutSystems.Model.UI.Web.Widgets.ILinkWidget>();
    closeLink.CreateWidget<OutSystems.Model.UI.Web.Widgets.ITextWidget>().Text = "Close";
    closeLink.OnClick.Destination = close;
    closeLink.OnClick.Method = Method.Ajax;

    // The screen: opens and closes the modal by changing ShowModal and refreshing the block's container.
    var mainFlow = eSpace.WebFlows.Named("MainFlow");
    var screen = mainFlow.CreateScreen("Products_Modal");
    rightmostNode = mainFlow.Nodes.OfType<OutSystems.Model.IFlowNode>().Where(n => n != screen).OrderBy(n => n.HorizontalPosition).LastOrDefault();
    if (rightmostNode != null) screen.ToTheRightOf(rightmostNode);
    screen.SetTitle("\"Products\"");
    var screenShowModal = screen.CreateLocalVariable("ShowModal");
    screenShowModal.DataType = eSpace.BooleanType;

    var layout = screen.Widgets.OfType<OutSystems.Model.UI.Web.Widgets.IWebBlockInstanceWidget>().Single();
    var mainContent = layout.PlaceholdersContent.Single(p => p.Placeholder.Name == "MainContent");
    var modalContainer = mainContent.CreateWidget<OutSystems.Model.UI.Web.Widgets.IContainerWidget>("ModalContainer");
    var instance = modalContainer.CreateWidget<OutSystems.Model.UI.Web.Widgets.IWebBlockInstanceWidget>();
    instance.SourceBlock = block;
    instance.SetArgumentValue(showModal, "ShowModal");

    var openModal = screen.CreateScreenAction("OpenModal");
    var openStart = openModal.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var setShown = openModal.CreateNode<OutSystems.Model.Logic.Nodes.IAssignNode>().ConnectedBelow(openStart);
    setShown.CreateAssignment("ShowModal", "True");
    var refreshOnOpen = openModal.CreateNode<OutSystems.Model.Logic.Nodes.IAjaxRefreshNode>().ConnectedBelow(setShown);
    refreshOnOpen.WidgetOrWebBlock = modalContainer;
    openModal.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(refreshOnOpen);

    var onModalClose = screen.CreateScreenAction("OnModalClose");
    var onCloseStart = onModalClose.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var setHidden = onModalClose.CreateNode<OutSystems.Model.Logic.Nodes.IAssignNode>().ConnectedBelow(onCloseStart);
    setHidden.CreateAssignment("ShowModal", "False");
    var refreshOnClose = onModalClose.CreateNode<OutSystems.Model.Logic.Nodes.IAjaxRefreshNode>().ConnectedBelow(setHidden);
    refreshOnClose.WidgetOrWebBlock = modalContainer;
    onModalClose.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(refreshOnClose);
    instance.EventHandlers.Single(e => e.Event.Name == "CLOSE").Handler = onModalClose;

    var openLink = mainContent.CreateWidget<OutSystems.Model.UI.Web.Widgets.ILinkWidget>();
    openLink.CreateWidget<OutSystems.Model.UI.Web.Widgets.ITextWidget>().Text = "Open details";
    openLink.OnClick.Destination = openModal;
    openLink.OnClick.Method = Method.Ajax;
}
