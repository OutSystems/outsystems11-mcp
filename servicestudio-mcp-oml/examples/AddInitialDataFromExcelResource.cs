// Load the initial Order records from an Excel resource when the module is published, only while the Order table is empty
// Context: TRADITIONAL WEB or REACTIVE module with a server entity named Order (Id, CustomerName, CreatedOn) and a resource Orders.xlsx whose sheet "Orders" has the columns CustomerName and CreatedOn.
//
// NOTE — what Service Studio builds when a spreadsheet is imported into an entity: a timer that runs on each publish
// calls a server action that reads the sheet and creates each row, but only while the table is empty, so a new
// publish does not duplicate the data. Max Records 1 is enough to know whether the table is empty. A resource named
// Orders.xlsx is read as Resources.Orders_xlsx.Content, and the sheet name must match the file: a wrong name fails
// only at runtime.

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var order = eSpace.Entities.OfType<OutSystems.Model.Data.IServerEntity>().Named("Order");

    var bootstrap = eSpace.CreateServerAction("BootstrapOrders");
    bootstrap.Description = "Loads the orders from the Orders.xlsx resource when the Order table is empty.";
    var start = bootstrap.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var getOrders = bootstrap.CreateNode<OutSystems.Model.Logic.Nodes.IAggregateNode>("GetOrders").ConnectedBelow(start);
    getOrders.AsDatabaseAggregate.CreateSource(order);
    getOrders.SetMaxRecords("1");
    var isEmpty = bootstrap.CreateNode<OutSystems.Model.Logic.Nodes.IIfNode>().ConnectedBelow(getOrders);
    isEmpty.SetCondition("GetOrders.List.Empty");
    isEmpty.Label = "No orders yet?";
    isEmpty.FalseTarget = bootstrap.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ToTheRightOf(isEmpty);

    var fromExcel = bootstrap.CreateNode<OutSystems.Model.Logic.Nodes.IExcelToRecordListNode>("ConvertFromExcel").Below(isEmpty);
    fromExcel.DataType = eSpace.GetOrCreateListType(eSpace.GetOrCreateAnonymousStructure(new Tuple<string, ITypeSignature>("Order", order)));
    fromExcel.SetFileContent("Resources.Orders_xlsx.Content");
    fromExcel.SetSheetName("\"Orders\"");
    isEmpty.TrueTarget = fromExcel;

    // For Each links are set by hand: CycleTarget enters the body, the body loops back, Target exits.
    var forEach = bootstrap.CreateNode<OutSystems.Model.Logic.Nodes.IForEachNode>().ConnectedBelow(fromExcel);
    forEach.SetRecordList("ConvertFromExcel");
    var create = bootstrap.CreateNode<OutSystems.Model.Logic.Nodes.IExecuteServerActionNode>("CreateOrder").ToTheRightOf(forEach);
    create.Action = order.CreateAction;
    create.SetArgumentValue(order.CreateAction.InputParameters.Named("Source"), "ConvertFromExcel.Current.Order");
    forEach.CycleTarget = create;
    create.Target = forEach;
    forEach.Target = bootstrap.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().Below(forEach);

    var timer = eSpace.CreateTimer("BootstrapOrders");
    timer.Action = bootstrap;
    timer.Description = "Loads the initial orders when the module is published.";
    timer.Schedule = "WhenPublished";
}
