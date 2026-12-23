// Add a server action GetLatestOrder that returns the most recent Order, and whether there is one
// Context: TRADITIONAL WEB or REACTIVE module with a server entity named Order (Id, CustomerName, CreatedOn).
//
// NOTE — "get the latest" is a descending sort plus Max Records 1, so only one row is read. The second sort, by Id,
// decides between orders created at the same moment. With no orders, List.Current is an empty record: check Found.
// The aggregate has no filter, so it keeps its name; with a filter, read the name back (see patterns-by-element.md).

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var order = eSpace.Entities.OfType<OutSystems.Model.Data.IServerEntity>().Named("Order");

    var getLatest = eSpace.CreateServerAction("GetLatestOrder");
    var latestOrder = getLatest.CreateOutputParameter("LatestOrder");
    latestOrder.DataType = eSpace.GetOrCreateAnonymousStructure(new Tuple<string, ITypeSignature>("Order", order));
    var found = getLatest.CreateOutputParameter("Found");
    found.DataType = eSpace.BooleanType;

    var start = getLatest.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var getOrders = getLatest.CreateNode<OutSystems.Model.Logic.Nodes.IAggregateNode>("GetOrders").ConnectedBelow(start);
    getOrders.AsDatabaseAggregate.CreateSource(order);
    var newestFirst = getOrders.AsDatabaseAggregate.CreateSort();
    newestFirst.SetAttribute("Order.CreatedOn");
    newestFirst.SortDirection = Sort.Descending;
    var tieBreak = getOrders.AsDatabaseAggregate.CreateSort();
    tieBreak.SetAttribute("Order.Id");
    tieBreak.SortDirection = Sort.Descending;
    getOrders.SetMaxRecords("1");

    var assign = getLatest.CreateNode<OutSystems.Model.Logic.Nodes.IAssignNode>().ConnectedBelow(getOrders);
    assign.CreateAssignment("Found", "not " + getOrders.Name + ".List.Empty");
    assign.CreateAssignment("LatestOrder", getOrders.Name + ".List.Current");
    getLatest.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(assign);
}
