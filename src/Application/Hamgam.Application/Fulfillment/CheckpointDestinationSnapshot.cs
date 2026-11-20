using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Inventory;
using Hamgam.Fulfillment.Domain;

namespace Hamgam.Application.Fulfillment;

// A destination is a transactional value, not a claim that Party master data
// has a particular address. Both typed fields are retained as immutable values.
public sealed class CheckpointDestinationSnapshot : IFulfillmentDestinationCompleteness
{
    private sealed record ContextValue(int Schema,string Context);
    private sealed record AddressValue(int Schema,string Locality,string FullAddress);
    public static FulfillmentDestination Create(string context,string locality,string fullAddress)
    {
        if(!Valid(context) || !Valid(locality) || !Valid(fullAddress)) throw new ArgumentException("Destination context, locality and full address are required.");
        return new(JsonSerializer.SerializeToUtf8Bytes(new ContextValue(1,context)),JsonSerializer.SerializeToUtf8Bytes(new AddressValue(1,locality,fullAddress)));
    }
    public ValueTask<bool?> IsCompleteAsync(FulfillmentDestination destination,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        try {
            var context=JsonSerializer.Deserialize<ContextValue>(destination.Context.ToArray());
            var address=JsonSerializer.Deserialize<AddressValue>(destination.Address.ToArray());
            return ValueTask.FromResult<bool?>(context?.Schema==1 && address?.Schema==1 && Valid(context.Context) && Valid(address.Locality) && Valid(address.FullAddress));
        } catch(JsonException) { return ValueTask.FromResult<bool?>(false); }
    }
    private static bool Valid(string? value)=>!string.IsNullOrWhiteSpace(value) && !value.Any(c=>char.IsControl(c) && c is not '\r' and not '\n' and not '\t');
}
