// Add a DatabaseException branch to the existing exception handler of the Common flow, routing to a new DatabaseError screen
// Context: TRADITIONAL WEB module from the standard template. The Common flow already has its exception handler (OnException) with the branches AllExceptions -> InternalError and SecurityException -> NoPermission.
//
// NOTE — extend the handler that is already there: add one branch and leave the others untouched.
// Never call CreateOnExceptionHandler on a flow that has one (it fails with a duplicate key) and never delete the existing branches.
// Some older modules keep the handler on the theme instead of the flow; Service Studio flags that as deprecated.
// The module must end with a single handler.
// The error screen shows a fixed message: the exception details go to the error log through LogError,
// never to the user.
// To show a message to the user from a Traditional screen action, use the RichWidgets Feedback_Message action:
// the Message node (IMessageNode) exists only in Reactive.

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var common = eSpace.WebFlows.Named("Common");

    var databaseError = common.CreateScreen("DatabaseError");
    // A node created in a UI flow starts at one fixed spot, on top of the previous one: place it beside the others.
    var rightmostNode = common.Nodes.OfType<OutSystems.Model.IFlowNode>().Where(n => n != databaseError).OrderBy(n => n.HorizontalPosition).LastOrDefault();
    if (rightmostNode != null) databaseError.ToTheRightOf(rightmostNode);
    // The handler also runs for users who are not logged in, so the error screen must be public.
    databaseError.Roles.Add(eSpace.AnonymousRole);
    var mainContent = databaseError.Widgets.OfType<OutSystems.Model.UI.Web.Widgets.IWebBlockInstanceWidget>().Single()
        .PlaceholdersContent.Single(p => p.Placeholder.Name == "MainContent");
    mainContent.CreateWidget<OutSystems.Model.UI.Web.Widgets.ITextWidget>().Text = "A database error occurred. Please try again later.";

    var onException = common.OnExceptionHandler;
    var rightmost = onException.Nodes.OfType<OutSystems.Model.Logic.Nodes.IExceptionHandlerNode>()
        .OrderBy(n => n.HorizontalPosition).Last();
    var databaseException = onException.CreateNode<OutSystems.Model.Logic.Nodes.IExceptionHandlerNode>("DatabaseException")
        .ToTheRightOf(rightmost, 2000);
    databaseException.Exception = eSpace.DatabaseException;
    databaseException.LogError = true;

    var toDatabaseError = onException.CreateNode<OutSystems.Model.Logic.Nodes.IDestinationNode>().ConnectedBelow(databaseException);
    toDatabaseError.Destination = databaseError;
}
