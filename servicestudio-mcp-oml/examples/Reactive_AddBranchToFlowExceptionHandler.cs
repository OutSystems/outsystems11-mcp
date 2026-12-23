// Add a BusinessException branch to the existing exception handler of the Common flow of a Reactive module, showing its message as a warning
// Context: REACTIVE module from the standard template. The Common flow already has its exception handler (OnException) with the branches SecurityException, AllExceptions and CommunicationException.
//
// NOTE — extend the handler that is already there: add one branch and leave the others untouched.
// Never call CreateOnExceptionHandler on a flow that has one (it fails with a duplicate key) and never delete the existing branches.
// A Reactive handler runs in the browser, so the branch shows a Message and ends, and the user stays on the screen;
// the Traditional handler sends the user to an error screen instead (Traditional_AddBranchToFlowExceptionHandler.cs).
// A BusinessException raised in a screen or client action and not handled there reaches this branch.

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var common = eSpace.MobileFlows.Named("Common");
    var businessException = eSpace.UserExceptions.FirstOrDefault(u => u.Name == "BusinessException")
        ?? eSpace.CreateUserException("BusinessException");

    var onException = common.OnExceptionHandler;
    var rightmost = onException.Nodes.OfType<OutSystems.Model.Logic.Nodes.IExceptionHandlerNode>()
        .OrderBy(n => n.HorizontalPosition).Last();
    var handler = onException.CreateNode<OutSystems.Model.Logic.Nodes.IExceptionHandlerNode>("BusinessException")
        .ToTheRightOf(rightmost, 2000);
    handler.Exception = businessException;
    handler.LogError = false;

    var message = onException.CreateNode<OutSystems.Model.Logic.Nodes.IMessageNode>().ConnectedBelow(handler);
    message.SetMessage("BusinessException.ExceptionMessage");
    message.Type = OutSystems.Model.Enumerations.MessageType.Warning;
    onException.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(message);
}
