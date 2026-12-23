// Create a Traditional Web email ProductsReport that lists products in a table, and a server action SendProductsReport that sends it
// Context: TRADITIONAL WEB module with a web flow named Emails and a server entity named Product (Id, Name, Price).
//
// NOTE — a Traditional email cannot take a list input: setting a list type on its input parameter is refused.
// Pass the list as JSON text instead: JSON Serialize in the action that sends the email, JSON Deserialize in the
// email's Preparation. CreateEmail creates no Preparation (CreatePreparation adds one), and the Subject is
// mandatory: without it, validation fails.

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var product = eSpace.Entities.OfType<OutSystems.Model.Data.IServerEntity>().Named("Product");
    var productList = eSpace.GetOrCreateListType(eSpace.GetOrCreateAnonymousStructure(new Tuple<string, ITypeSignature>("Product", product)));

    var emails = eSpace.WebFlows.Named("Emails");
    var email = emails.CreateEmail("ProductsReport");
    // A node created in a UI flow starts at one fixed spot, on top of the previous one: place it beside the others.
    var rightmostNode = emails.Nodes.OfType<OutSystems.Model.IFlowNode>().Where(n => n != email).OrderBy(n => n.HorizontalPosition).LastOrDefault();
    if (rightmostNode != null) email.ToTheRightOf(rightmostNode);
    email.SetSubject("\"Products report\"");
    var productsJson = email.CreateInputParameter("ProductsJSON");
    productsJson.DataType = eSpace.TextType;

    // The email turns the JSON back into a list of Product before rendering.
    var prep = email.CreatePreparation();
    var prepStart = prep.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var deserialize = prep.CreateNode<OutSystems.Model.Logic.Nodes.IJSONDeserializeNode>("DeserializeProducts").ConnectedBelow(prepStart);
    deserialize.DataType = productList;
    deserialize.SetJSONString("ProductsJSON");
    prep.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(deserialize);

    email.CreateWidget<OutSystems.Model.UI.Web.Widgets.ITextWidget>().Text = "Current products";
    var table = email.CreateWidget<OutSystems.Model.UI.Web.Widgets.ITableRecordsWidget>("ProductTable");
    table.SetSourceRecordList("DeserializeProducts.Data");
    foreach (var attribute in new[] { "Name", "Price" }) {
        table.HeaderRow.CreateCellWidget().CreateWidget<OutSystems.Model.UI.Web.Widgets.ITextWidget>().Text = attribute;
        table.DataRow.CreateCellWidget().CreateWidget<OutSystems.Model.UI.Web.Widgets.IExpressionWidget>().SetValue("ProductTable.List.Current.Product." + attribute);
    }

    // The sender fetches the products and passes them as JSON.
    var action = eSpace.CreateServerAction("SendProductsReport");
    var to = action.CreateInputParameter("To");
    to.DataType = eSpace.EmailType;
    to.IsMandatory = true;
    var start = action.CreateNode<OutSystems.Model.Logic.Nodes.IStartNode>();
    var getProducts = action.CreateNode<OutSystems.Model.Logic.Nodes.IAggregateNode>("GetProducts").ConnectedBelow(start);
    getProducts.AsDatabaseAggregate.CreateSource(product);
    var serialize = action.CreateNode<OutSystems.Model.Logic.Nodes.IJSONSerializeNode>("SerializeProducts").ConnectedBelow(getProducts);
    serialize.SetData("GetProducts.List");
    var send = action.CreateNode<OutSystems.Model.Logic.Nodes.ISendEmailNode>("ProductsReport").ConnectedBelow(serialize);
    send.Email = email;
    send.SetTo("To");
    send.SetArgumentValue(productsJson, "SerializeProducts.JSON");
    action.CreateNode<OutSystems.Model.Logic.Nodes.IEndNode>().ConnectedBelow(send);
}
