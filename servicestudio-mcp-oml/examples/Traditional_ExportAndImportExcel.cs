// Add a Traditional Web screen Products_Excel that exports the Product records to an Excel file and imports them back from an uploaded one
// Context: TRADITIONAL WEB module with a web flow named MainFlow and a server entity named Product (Id, Name, Price). The module's default layout block has the Title and MainContent placeholders.
//
// NOTE — a Record List To Excel node's output is the Excel file itself, referenced by the node's name, like any
// other node output. The node must select at least one column, or validation fails. To return the file from a
// server action instead, assign it to a Binary Data output parameter (see AddServerActionWithAggregate.cs).
// Excel To Record List reads a sheet into a list whose record type names the entity; each row is then saved
// with the entity's CreateOrUpdate action. The export includes the Id, so importing the same file updates the
// existing records instead of creating copies; rows without an Id are created.

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var mainFlow = eSpace.WebFlows.Named("MainFlow");
    var product = eSpace.Entities.OfType<OutSystems.Model.Data.IServerEntity>().Named("Product");

    var screen = mainFlow.CreateScreen("Products_Excel");
    // A node created in a UI flow starts at one fixed spot, on top of the previous one: place it beside the others.
    var rightmostNode = mainFlow.Nodes.OfType<OutSystems.Model.IFlowNode>().Where(n => n != screen).OrderBy(n => n.HorizontalPosition).LastOrDefault();
    if (rightmostNode != null) screen.ToTheRightOf(rightmostNode);
    screen.SetTitle("\"Products\"");
    var layout = screen.Widgets.OfType<OutSystems.Model.UI.Web.Widgets.IWebBlockInstanceWidget>().Single();
    layout.PlaceholdersContent.Single(p => p.Placeholder.Name == "Title")
        .CreateWidget<OutSystems.Model.UI.Web.Widgets.ITextWidget>().Text = "Products";
    var mainContent = layout.PlaceholdersContent.Single(p => p.Placeholder.Name == "MainContent");

    // Export: fetch the records, turn them into an Excel file and download it.
    var export = screen.CreateScreenAction("ExportToExcel");
    var exportStart = export.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var getProducts = export.CreateNode<OutSystems.Model.Logic.Nodes.IAggregateNode>("GetProducts").ConnectedBelow(exportStart);
    getProducts.AsDatabaseAggregate.CreateSource(product);
    var toExcel = export.CreateNode<OutSystems.Model.Logic.Nodes.IRecordListToExcelNode>("ProductsToExcel").ConnectedBelow(getProducts);
    toExcel.SetRecordList("GetProducts.List");
    toExcel.AddAttributeSelection("Product.Id");
    toExcel.AddAttributeSelection("Product.Name");
    toExcel.AddAttributeSelection("Product.Price");
    var download = export.CreateNode<OutSystems.Model.Logic.Nodes.IDownloadNode>().ConnectedBelow(toExcel);
    download.SetFileContent("ProductsToExcel");
    download.SetFileName("\"Products.xlsx\"");

    var exportButton = mainContent.CreateWidget<OutSystems.Model.UI.Web.Widgets.IButtonWidget>();
    exportButton.SetLabel("\"Export to Excel\"");
    exportButton.OnClick.Destination = export;

    // Import: read the uploaded sheet into a list of Product and save each row.
    var import = screen.CreateScreenAction("ImportFromExcel");
    var importStart = import.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var fileSelected = import.CreateNode<OutSystems.Model.Logic.Nodes.IIfNode>().ConnectedBelow(importStart);
    fileSelected.SetCondition("Trim(ExcelUpload.Filename) <> \"\"");
    fileSelected.Label = "File selected?";
    fileSelected.FalseTarget = import.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ToTheRightOf(fileSelected);

    var fromExcel = import.CreateNode<OutSystems.Model.Logic.Nodes.IExcelToRecordListNode>("ProductsFromExcel").Below(fileSelected);
    fromExcel.DataType = eSpace.GetOrCreateListType(eSpace.GetOrCreateAnonymousStructure(new Tuple<string, ITypeSignature>("Product", product)));
    fromExcel.SetFileContent("ExcelUpload.Content");
    // The sheet name must match the uploaded file; a wrong name fails only at runtime.
    fromExcel.SetSheetName("\"Sheet1\"");
    fileSelected.TrueTarget = fromExcel;

    // For Each links are set by hand: CycleTarget enters the body, the body loops back, Target exits.
    var forEach = import.CreateNode<OutSystems.Model.Logic.Nodes.IForEachNode>().ConnectedBelow(fromExcel);
    forEach.SetRecordList("ProductsFromExcel");
    var save = import.CreateNode<OutSystems.Model.Logic.Nodes.IExecuteServerActionNode>("CreateOrUpdateProduct").ToTheRightOf(forEach);
    save.Action = product.CreateOrUpdateAction;
    save.SetArgumentValue(product.CreateOrUpdateAction.InputParameters.Named("Source"), "ProductsFromExcel.Current.Product");
    forEach.CycleTarget = save;
    save.Target = forEach;
    forEach.Target = import.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().Below(forEach);

    mainContent.CreateWidget<OutSystems.Model.UI.Web.Widgets.IInputFilenameWidget>("ExcelUpload");
    var importButton = mainContent.CreateWidget<OutSystems.Model.UI.Web.Widgets.IButtonWidget>();
    importButton.SetLabel("\"Import from Excel\"");
    importButton.OnClick.Destination = import;
}
