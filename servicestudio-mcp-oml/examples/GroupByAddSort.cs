// Sort the groups of the GetPersons aggregate by their Count, largest first.
// Context: The module contains a server action named MyAction, which in turn contains an aggregate named GetPersons. There are two database entities: Person and Country.  Person has the following attributes: Id, Name, CountryId, BirthDate. CountryId is foreign key to the Country entity. Country has the following attribute: Id, Name. The aggregate uses both the Person and Country entities. The records are grouped by the Year (the person's birth year), and the aggregate has an aggregated attribute named Count that counts the persons of each group.

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var myAction = eSpace.ServerActions.Named("MyAction");
    var getPersons = myAction.Nodes.OfType<OutSystems.Model.Logic.Nodes.IAggregateNode>().Named("GetPersons");
    var sort = getPersons.AsDatabaseAggregate.CreateSortInGroupBy();
    sort.SetAttribute("Count");
    sort.SortDirection = Sort.Descending;
}
