using System.Data;
using System.Data.Common;
using Hamgam.Sales.Domain;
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
}
