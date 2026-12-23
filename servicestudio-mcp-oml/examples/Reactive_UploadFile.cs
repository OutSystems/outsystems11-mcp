// Add a Reactive screen DocumentUpload that uploads a file and saves it as a Document, checking that a file was chosen, the number of documents and the file size
// Context: REACTIVE module that references the BinaryData extension (BinaryDataSize). The module has a UI flow named MainFlow and a server entity named Document (Id, FileName Text, FileContent Binary Data). The module's default layout block has the Title and MainContent placeholders.
//
// NOTE — an upload must be limited on the server: the server action DocumentCreate refuses an empty choice, a sixth
// document and a file over 5 MB, and returns the reason; the screen shows it in a Message. Set the Upload's Accept
// first (setting it recreates the widgets inside), then replace its default grey image with a text, and bind the
// file with SetFileContent / SetFileName. Reactive sends the file to the server action encoded in base64, about a
// third larger; a request over the server's size limit fails with HTTP 413 before DocumentCreate runs, so the
// user sees the generic error instead of the size message.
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

    var mainFlow = eSpace.MobileFlows.Named("MainFlow");
    var screen = mainFlow.CreateScreen("DocumentUpload");
    // A node created in a UI flow starts at one fixed spot, on top of the previous one: place it beside the others.
    var rightmostNode = mainFlow.Nodes.OfType<OutSystems.Model.IFlowNode>().Where(n => n != screen).OrderBy(n => n.HorizontalPosition).LastOrDefault();
    if (rightmostNode != null) screen.ToTheRightOf(rightmostNode);
    var newFileName = screen.CreateLocalVariable("NewFileName");
    newFileName.DataType = eSpace.TextType;
    var newFileContent = screen.CreateLocalVariable("NewFileContent");
    newFileContent.DataType = eSpace.BinaryDataType;
    var layout = screen.Widgets.OfType<OutSystems.Model.UI.Mobile.Widgets.IMobileBlockInstanceWidget>().Single();
    layout.PlaceholdersContent.Single(p => p.Placeholder.Name == "Title")
        .CreateWidget<OutSystems.Model.UI.Mobile.Widgets.ITextWidget>().Text = "Upload Document";
    var mainContent = layout.PlaceholdersContent.Single(p => p.Placeholder.Name == "MainContent");

    var upload = mainContent.CreateWidget<ServiceStudio.Plugin.NRWidgets.IUpload>("DocumentFile");
    upload.Accept = ServiceStudio.Plugin.NRWidgets.Enumerations.Accept.Any;
    upload.Widgets.ToList().ForEach(w => w.Delete());
    upload.CreateWidget<OutSystems.Model.UI.Mobile.Widgets.ITextWidget>().Text = "Choose a file";
    upload.SetFileContent("NewFileContent");
    upload.SetFileName("NewFileName");
    mainContent.CreateWidget<ServiceStudio.Plugin.NRWidgets.IExpression>().SetValue("NewFileName");

    var saveDocument = screen.CreateScreenAction("SaveDocument");
    var saveStart = saveDocument.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var callCreate = saveDocument.CreateNode<OutSystems.Model.Logic.Nodes.IExecuteServerActionNode>("DocumentCreate").ConnectedBelow(saveStart);
    callCreate.Action = create;
    callCreate.SetArgumentValue(fileName, "NewFileName");
    callCreate.SetArgumentValue(fileContent, "NewFileContent");
    var saved = saveDocument.CreateNode<OutSystems.Model.Logic.Nodes.IIfNode>().ConnectedBelow(callCreate);
    saved.SetCondition("DocumentCreate.ErrorMessage = \"\"");
    saved.Label = "Saved?";
    var success = saveDocument.CreateNode<OutSystems.Model.Logic.Nodes.IMessageNode>().Below(saved);
    success.SetMessage("\"Document saved.\"");
    success.Type = OutSystems.Model.Enumerations.MessageType.Success;
    saved.TrueTarget = success;
    // A Reactive screen keeps its variables between clicks: clear the file so a second click does not save it again.
    var clear = saveDocument.CreateNode<OutSystems.Model.Logic.Nodes.IAssignNode>().ConnectedBelow(success);
    clear.CreateAssignment("NewFileName", "\"\"");
    clear.CreateAssignment("NewFileContent", "NullBinary()");
    saveDocument.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(clear);
    var failure = saveDocument.CreateNode<OutSystems.Model.Logic.Nodes.IMessageNode>().ToTheRightOf(saved);
    failure.SetMessage("DocumentCreate.ErrorMessage");
    failure.Type = OutSystems.Model.Enumerations.MessageType.Error;
    saved.FalseTarget = failure;
    saveDocument.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(failure);

    var saveButton = mainContent.CreateWidget<ServiceStudio.Plugin.NRWidgets.IButton>();
    ((OutSystems.Model.UI.Mobile.Widgets.ITextWidget)saveButton.Widgets.First()).Text = "Save";
    saveButton.OnClick.Destination = saveDocument;
}
