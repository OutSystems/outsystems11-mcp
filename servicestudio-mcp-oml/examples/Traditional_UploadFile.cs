// Add a Traditional Web screen DocumentUpload that uploads a file and saves it as a Document, checking that a file was chosen, the number of documents and the file size
// Context: TRADITIONAL WEB module that references RichWidgets (Feedback_Message) and the BinaryData extension (BinaryDataSize). The module has a web flow named MainFlow and a server entity named Document (Id, FileName Text, FileContent Binary Data). The module's default layout block has the MainContent placeholder.
//
// NOTE — an upload must be limited on the server: the server action DocumentCreate refuses an empty choice, a sixth
// document and a file over 5 MB, and returns the reason; the screen shows it with Feedback_Message. The Upload widget
// (IInputFilenameWidget) has no variable: read the file from "<Upload>.Content" and "<Upload>.Filename". A
// Traditional button submits the page, which carries the file.
// The document count is read before the insert, so two uploads at the same moment can both pass it; for a hard
// limit, lock a record shared by those uploads (Get<Entity>ForUpdate) before counting.

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var document = eSpace.Entities.OfType<OutSystems.Model.Data.IServerEntity>().Named("Document");
    var binaryDataSize = eSpace.References.Named("BinaryData").ServerActions.Named("BinaryDataSize");
    var feedbackMessage = eSpace.References.Named("RichWidgets").ServerActions.Named("Feedback_Message");

    // All checks run on the server, where the user cannot bypass them; nothing is saved unless all pass.
    var create = eSpace.CreateServerAction("DocumentCreate");
    var fileName = create.CreateInputParameter("FileName");
    fileName.DataType = eSpace.TextType;
    var fileContent = create.CreateInputParameter("FileContent");
    fileContent.DataType = eSpace.BinaryDataType;
    var errorMessage = create.CreateOutputParameter("ErrorMessage");
    errorMessage.DataType = eSpace.TextType;
    var newDocument = create.CreateLocalVariable("NewDocument");
    newDocument.DataType = eSpace.GetOrCreateAnonymousStructure(new Tuple<string, ITypeSignature>("Document", document));

    var start = create.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var noFile = create.CreateNode<OutSystems.Model.Logic.Nodes.IIfNode>().ConnectedBelow(start);
    noFile.SetCondition("Trim(FileName) = \"\"");
    noFile.Label = "No file?";
    var noFileError = create.CreateNode<OutSystems.Model.Logic.Nodes.IAssignNode>().ToTheRightOf(noFile);
    noFileError.CreateAssignment("ErrorMessage", "\"Choose a file.\"");
    noFile.TrueTarget = noFileError;
    create.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(noFileError);

    // Count is the total of matching records even with Max Records 1, so no file is loaded.
    var getDocuments = create.CreateNode<OutSystems.Model.Logic.Nodes.IAggregateNode>("GetDocuments").Below(noFile);
    getDocuments.AsDatabaseAggregate.CreateSource(document);
    getDocuments.SetMaxRecords("1");
    noFile.FalseTarget = getDocuments;
    var tooMany = create.CreateNode<OutSystems.Model.Logic.Nodes.IIfNode>().ConnectedBelow(getDocuments);
    tooMany.SetCondition("GetDocuments.Count >= 5");
    tooMany.Label = "Too many documents?";
    var tooManyError = create.CreateNode<OutSystems.Model.Logic.Nodes.IAssignNode>().ToTheRightOf(tooMany);
    tooManyError.CreateAssignment("ErrorMessage", "\"You can keep at most 5 documents.\"");
    tooMany.TrueTarget = tooManyError;
    create.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(tooManyError);

    var size = create.CreateNode<OutSystems.Model.Logic.Nodes.IExecuteServerActionNode>("BinaryDataSize").Below(tooMany);
    size.Action = binaryDataSize;
    size.SetArgumentValue(binaryDataSize.InputParameters.Named("BinaryData"), "FileContent");
    tooMany.FalseTarget = size;
    var tooBig = create.CreateNode<OutSystems.Model.Logic.Nodes.IIfNode>().ConnectedBelow(size);
    tooBig.SetCondition("BinaryDataSize.Size > 5 * 1024 * 1024");
    tooBig.Label = "Larger than 5 MB?";
    var tooBigError = create.CreateNode<OutSystems.Model.Logic.Nodes.IAssignNode>().ToTheRightOf(tooBig);
    tooBigError.CreateAssignment("ErrorMessage", "\"The file is larger than 5 MB.\"");
    tooBig.TrueTarget = tooBigError;
    create.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(tooBigError);

    var fill = create.CreateNode<OutSystems.Model.Logic.Nodes.IAssignNode>().Below(tooBig);
    fill.CreateAssignment("NewDocument.Document.FileName", "FileName");
    fill.CreateAssignment("NewDocument.Document.FileContent", "FileContent");
    tooBig.FalseTarget = fill;
    var save = create.CreateNode<OutSystems.Model.Logic.Nodes.IExecuteServerActionNode>("CreateDocument").ConnectedBelow(fill);
    save.Action = document.CreateAction;
    save.SetArgumentValue(document.CreateAction.InputParameters.Named("Source"), "NewDocument.Document");
    create.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(save);

    var mainFlow = eSpace.WebFlows.Named("MainFlow");
    var screen = mainFlow.CreateScreen("DocumentUpload");
    // A node created in a UI flow starts at one fixed spot, on top of the previous one: place it beside the others.
    var rightmostNode = mainFlow.Nodes.OfType<OutSystems.Model.IFlowNode>().Where(n => n != screen).OrderBy(n => n.HorizontalPosition).LastOrDefault();
    if (rightmostNode != null) screen.ToTheRightOf(rightmostNode);
    screen.SetTitle("\"Upload Document\"");
    var mainContent = screen.Widgets.OfType<OutSystems.Model.UI.Web.Widgets.IWebBlockInstanceWidget>().Single()
        .PlaceholdersContent.Single(p => p.Placeholder.Name == "MainContent");
    var fileLabel = mainContent.CreateWidget<ServiceStudio.Plugin.Widgets.ILabel>();
    fileLabel.SetValue("\"File\"");
    fileLabel.TargetWidget = mainContent.CreateWidget<OutSystems.Model.UI.Web.Widgets.IInputFilenameWidget>("DocumentFile");

    var saveDocument = screen.CreateScreenAction("SaveDocument");
    var saveStart = saveDocument.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var callCreate = saveDocument.CreateNode<OutSystems.Model.Logic.Nodes.IExecuteServerActionNode>("DocumentCreate").ConnectedBelow(saveStart);
    callCreate.Action = create;
    callCreate.SetArgumentValue(fileName, "DocumentFile.Filename");
    callCreate.SetArgumentValue(fileContent, "DocumentFile.Content");
    var saved = saveDocument.CreateNode<OutSystems.Model.Logic.Nodes.IIfNode>().ConnectedBelow(callCreate);
    saved.SetCondition("DocumentCreate.ErrorMessage = \"\"");
    saved.Label = "Saved?";
    var success = saveDocument.CreateNode<OutSystems.Model.Logic.Nodes.IExecuteServerActionNode>("Feedback_Message").Below(saved);
    success.Action = feedbackMessage;
    success.SetArgumentValue(feedbackMessage.InputParameters.Named("MessageText"), "\"Document saved.\"");
    success.SetArgumentValue(feedbackMessage.InputParameters.Named("MessageType"), "Entities.MessageType.Success");
    saved.TrueTarget = success;
    saveDocument.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(success);
    var failure = saveDocument.CreateNode<OutSystems.Model.Logic.Nodes.IExecuteServerActionNode>("Feedback_Message2").ToTheRightOf(saved);
    failure.Action = feedbackMessage;
    failure.SetArgumentValue(feedbackMessage.InputParameters.Named("MessageText"), "DocumentCreate.ErrorMessage");
    failure.SetArgumentValue(feedbackMessage.InputParameters.Named("MessageType"), "Entities.MessageType.Error");
    saved.FalseTarget = failure;
    saveDocument.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(failure);

    var saveButton = mainContent.CreateWidget<OutSystems.Model.UI.Web.Widgets.IButtonWidget>();
    saveButton.SetLabel("\"Save\"");
    saveButton.OnClick.Destination = saveDocument;
}
