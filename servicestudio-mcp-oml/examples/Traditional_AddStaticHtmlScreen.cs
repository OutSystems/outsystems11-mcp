// Add a Traditional Web screen StatusPage with static content: an image, an HTML card in an Expression, a style sheet and a script, with no entity
// Context: TRADITIONAL WEB module with a web flow named MainFlow and an image named Logo. The module's default layout block has the Title and MainContent placeholders.
//
// NOTE — rich static content without data: the HTML goes in an Expression widget with EscapeContent = false. The Expression
// holds an OutSystems text literal, so write the HTML attributes with single quotes; a double quote inside the HTML ends the
// literal and TrueChange reports "Invalid Expression". The style sheet and the script are plain strings on the screen
// (screen.StyleSheet, screen.JavaScript); the script is emitted verbatim, so never put user data in it. Traditional has an
// image widget (IImageWidget, bound to a module image) even though the generated docs do not list it.

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var mainFlow = eSpace.WebFlows.Named("MainFlow");

    var screen = mainFlow.CreateScreen("StatusPage");
    // A node created in a UI flow starts at one fixed spot, on top of the previous one: place it beside the others.
    var rightmostNode = mainFlow.Nodes.OfType<OutSystems.Model.IFlowNode>().Where(n => n != screen).OrderBy(n => n.HorizontalPosition).LastOrDefault();
    if (rightmostNode != null) screen.ToTheRightOf(rightmostNode);
    screen.SetTitle("\"Status\"");
    var layout = screen.Widgets.OfType<OutSystems.Model.UI.Web.Widgets.IWebBlockInstanceWidget>().Single();
    layout.PlaceholdersContent.Single(p => p.Placeholder.Name == "Title")
        .CreateWidget<OutSystems.Model.UI.Web.Widgets.ITextWidget>().Text = "Status";
    var mainContent = layout.PlaceholdersContent.Single(p => p.Placeholder.Name == "MainContent");

    mainContent.CreateWidget<OutSystems.Model.UI.Web.Widgets.IImageWidget>().Image = eSpace.Images.Named("Logo");

    var card = mainContent.CreateWidget<OutSystems.Model.UI.Web.Widgets.IExpressionWidget>("StatusCard");
    card.EscapeContent = false;
    card.SetValue("\"<div class='status-card'><h2>All systems operational</h2><p id='status-time'></p></div>\"");

    screen.StyleSheet = ".status-card { padding: 16px; border: 1px solid #ccc; border-radius: 8px; }";
    screen.JavaScript = "window.addEventListener('load', function () { document.getElementById('status-time').textContent = new Date().toLocaleTimeString(); });";
}
