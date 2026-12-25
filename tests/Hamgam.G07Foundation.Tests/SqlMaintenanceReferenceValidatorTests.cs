using System.Data;
using System.Data.Common;
using Hamgam.Application.Sales;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;
using Microsoft.Extensions.Configuration;
using Xunit;

public sealed class SqlMaintenanceReferenceValidatorTests
{
    private sealed class InvalidTransaction : DbTransaction
    {
        public override IsolationLevel IsolationLevel => IsolationLevel.Serializable;
        protected override DbConnection? DbConnection => null;
        public override void Commit() => throw new NotSupportedException();
        public override void Rollback() => throw new NotSupportedException();
    }
    [Fact] public async Task MissingOrNonSqlConnectionCannotBeUsedForOwnerValidation()
    {
        await using var tx = new InvalidTransaction();
        var order = new CustomerOrder(new("order"), new("company"), new("relationship"), new("CO-000001"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => new SqlCustomerOrderMaintenanceReferenceValidator(null).ValidateAsync(tx, order, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidOperationException>(() => new SqlCustomerOrderMaintenanceReferenceValidator(null).ValidateAcceptanceAsync(tx, order, TestContext.Current.CancellationToken));
    }
    [Fact] public async Task DevelopmentUnitBindingRequiresExplicitApprovalAndASharedSqlTransaction()
    {
        const string p="CheckpointA:DevelopmentUom:";
        var values=new Dictionary<string,string?> { [p+"Enabled"]="true",[p+"OwnerApproved"]="false",[p+"CompanyId"]="c",[p+"ProductId"]="p",[p+"UomId"]="u" };
        IConfiguration Config()=>new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        Assert.False(DevelopmentCustomerOrderUnitValidator.TryLoad(Config(),false,out _,out _));
        Assert.False(DevelopmentCustomerOrderUnitValidator.TryLoad(Config(),true,out _,out _));
        values[p+"OwnerApproved"]="true"; values[p+"UomId"]="";
        Assert.False(DevelopmentCustomerOrderUnitValidator.TryLoad(Config(),true,out _,out _));
        values[p+"UomId"]="u";
        Assert.True(DevelopmentCustomerOrderUnitValidator.TryLoad(Config(),true,out var validator,out _));
        await using var tx=new InvalidTransaction();
        var line=new CustomerOrderLine(new("l"),new("p"),new(1,new("u")));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>validator!.ValidateAsync(tx,new("c"),line,TestContext.Current.CancellationToken));
    }
    [Fact] public async Task DerivedSalesGuardRequiresOwnerTransactionAndDoesNotApproveCommitment()
    {
        var source=new CustomerOrder(new("order"),new("company"),new("relationship"),new("CO-000001"))
            .AddLine(new(new("line"),new("product"),new Quantity(1,new("unit"))))
            .Accept(new("actor"),DateTimeOffset.UnixEpoch);
        var draft=SalesOrderDraft.Derive(new("sales"),new("company"),new("number"),source,
            new Dictionary<CustomerOrderLineId,SalesOrderLineId> { [new("line")]=new("sales-line") },
            new Dictionary<CustomerOrderLineId,MonetaryAmount> { [new("line")]=new(100,new("IRR")) });
        var guard=new SqlSalesDraftReferenceValidator(new SqlCustomerOrderMaintenanceReferenceValidator(null));
        await using var tx=new InvalidTransaction();
        await Assert.ThrowsAsync<InvalidOperationException>(()=>guard.ValidateAsync(tx,SalesMaterialAction.Derive,draft,TestContext.Current.CancellationToken));
        Assert.False(await guard.ValidateAsync(tx,SalesMaterialAction.Commit,draft,TestContext.Current.CancellationToken));
    }
}
