// Add a unique index to the existing ProductPrice entity so that a product has at most one price per start date
// Context: The module has a server entity named ProductPrice (Id, ProductId → Product, ValidFrom Date, Amount).
//
// NOTE — a foreign key with Delete Rule Protect or Delete already gets an automatic index (AutoIndex_<Attribute>,
// not unique); a second index on that foreign key alone is a validation error. A unique index over several
// attributes enforces a business rule in the database; its description states the rule.

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var productPrice = eSpace.Entities.OfType<OutSystems.Model.Data.IServerEntity>().Named("ProductPrice");

    var index = productPrice.CreateIndex("ProductValidFrom");
    index.Unique = true;
    index.Description = "A product has one price per start date.";
    index.AddAttribute(productPrice.Attributes.Named("ProductId"));
    index.AddAttribute(productPrice.Attributes.Named("ValidFrom"));
}
