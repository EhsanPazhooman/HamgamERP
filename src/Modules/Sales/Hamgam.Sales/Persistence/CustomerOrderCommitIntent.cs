using System;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;

namespace Hamgam.Sales.Persistence;

// Inactive input for a proposed material change, not evidence of commit or authorization.
internal enum CustomerOrderMaterialOperation { Accept, Reject }

internal sealed class CustomerOrderCommitIntent
{
    internal CustomerOrderCommitIntent(CompanyId company, CustomerOrderId orderId,
        CustomerOrderVersion expectedVersion, CustomerOrderMaterialOperation operation,
        CustomerOrderRecordSet resultingRecords)
    {
        ArgumentNullException.ThrowIfNull(company);
        ArgumentNullException.ThrowIfNull(orderId);
        ArgumentNullException.ThrowIfNull(expectedVersion);
        ArgumentNullException.ThrowIfNull(resultingRecords);
        if (string.IsNullOrWhiteSpace(expectedVersion.OpaqueValue))
            throw new ArgumentException("Expected version is required.", nameof(expectedVersion));

        // The existing mapper and snapshot validate records and their actual decision fact.
        var snapshot = CustomerOrderRecordMapper.Restore(resultingRecords);
        if (snapshot.Company != company || snapshot.Id != orderId)
            throw new ArgumentException("Record identity does not match the commit target.", nameof(resultingRecords));
        if (operation == CustomerOrderMaterialOperation.Accept && snapshot.State != CustomerOrderState.Accepted ||
            operation == CustomerOrderMaterialOperation.Reject && snapshot.State != CustomerOrderState.Rejected ||
            operation is not CustomerOrderMaterialOperation.Accept and not CustomerOrderMaterialOperation.Reject)
            throw new ArgumentException("Operation does not match the recorded decision.", nameof(operation));

        Company = company;
        OrderId = orderId;
        ExpectedVersion = expectedVersion;
        Operation = operation;
        ResultingRecords = resultingRecords;
    }

    internal CompanyId Company { get; }
    internal CustomerOrderId OrderId { get; }
    internal CustomerOrderVersion ExpectedVersion { get; }
    internal CustomerOrderMaterialOperation Operation { get; }
    internal CustomerOrderRecordSet ResultingRecords { get; }
}
