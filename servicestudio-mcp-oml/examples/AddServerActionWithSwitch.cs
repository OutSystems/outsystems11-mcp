// Add a server action GetPriorityLabel that returns a label for a priority, using a Switch node
// Context: any module (Traditional, Reactive or Mobile).
//
// NOTE — a Switch checks its conditions in order and follows the first one that is true; put the most
// specific condition first. Every condition needs its Target, and OtherwiseTarget covers the case where
// none is true. A condition's Label can only be set after its Target.

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var getPriorityLabel = eSpace.CreateServerAction("GetPriorityLabel");
    var priority = getPriorityLabel.CreateInputParameter("Priority");
    priority.DataType = eSpace.IntegerType;
    var label = getPriorityLabel.CreateOutputParameter("Label");
    label.DataType = eSpace.TextType;

    var start = getPriorityLabel.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var switchNode = getPriorityLabel.CreateNode<OutSystems.Model.Logic.Nodes.ISwitchNode>().ConnectedBelow(start);
    var end = getPriorityLabel.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().Below(switchNode, 4000);

    var setHigh = getPriorityLabel.CreateNode<OutSystems.Model.Logic.Nodes.IAssignNode>().Below(switchNode, 2000);
    setHigh.HorizontalPosition -= 1600;
    setHigh.CreateAssignment("Label", "\"High\"");
    setHigh.Target = end;
    var high = switchNode.CreateCondition();
    high.SetValue("Priority >= 3");
    high.Target = setHigh;
    high.Label = "High";

    var setMedium = getPriorityLabel.CreateNode<OutSystems.Model.Logic.Nodes.IAssignNode>().Below(switchNode, 2000);
    setMedium.CreateAssignment("Label", "\"Medium\"");
    setMedium.Target = end;
    var medium = switchNode.CreateCondition();
    medium.SetValue("Priority = 2");
    medium.Target = setMedium;
    medium.Label = "Medium";

    var setLow = getPriorityLabel.CreateNode<OutSystems.Model.Logic.Nodes.IAssignNode>().Below(switchNode, 2000);
    setLow.HorizontalPosition += 1600;
    setLow.CreateAssignment("Label", "\"Low\"");
    setLow.Target = end;
    switchNode.OtherwiseTarget = setLow;
}
