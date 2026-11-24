using System;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Party.Persistence;
using Hamgam.Product.Domain;
using Hamgam.Product.Persistence;
using Hamgam.Inventory.Domain;
using Hamgam.Inventory.Persistence;
using Xunit;

public class MasterDisplayNameTests
{
    [Fact]
    public void ProductAndWarehouseNamesRoundTripWithoutChangingIdentity()
    {
        var company = new CompanyId("company");
        var product = new Product(new ProductId("product"), company, ProductKind.Good, "کالای نمونه");
        var warehouse = new Warehouse(new WarehouseId("warehouse"), company, "انبار نمونه");
        Assert.Equal(product.DisplayName, new ProductRow(product).ToDomain().DisplayName);
        Assert.Equal(warehouse.DisplayName, new WarehouseRow(warehouse).ToDomain().DisplayName);
        Assert.Null(new Product(new ProductId("old"), company, ProductKind.Good).DisplayName);
    }

    [Fact]
    public void RelationshipNameSurvivesLifecycleTransition()
    {
        var relationship = new CustomerRelationship(new("relationship"), new PartyReference.Person(new("person")), new("company"), "مشتری نمونه");
        Assert.Equal("مشتری نمونه", relationship.Inactivate(new("actor"), TimeProvider.System).DisplayName);
    }
}
