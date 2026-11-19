// This command is intentionally fail-closed while trusted identity, server-bound
// Company, authorization and committed retry evidence are unavailable.
using Hamgam.Party.Domain;

public static class CustomerOrderCli
{
    public static int Run(string[] args, TextWriter output, string? idempotencyKey)
    {
        if (!args.Contains("--confirm-real-order", StringComparer.Ordinal))
        {
            output.WriteLine("BLOCKED: explicit --confirm-real-order is required; no order was created.");
            return 2;
        }
        var positions = args.Select((value, index) => (value, index)).Where(x => x.value == "--relationship").Select(x => x.index).ToArray();
        if (positions.Length != 1 || positions[0] + 1 >= args.Length || string.IsNullOrWhiteSpace(idempotencyKey))
        {
            output.WriteLine("BLOCKED: one relationship identifier and an idempotency key are required; no order was created.");
            return 2;
        }
        try { _ = new CustomerRelationshipId(args[positions[0] + 1]); }
        catch (ArgumentException)
        {
            output.WriteLine("BLOCKED: invalid relationship identifier; no order was created.");
            return 2;
        }
        output.WriteLine("BLOCKED: trusted identity, Company and authorization bindings and committed-retry verification are unavailable; no order was created.");
        return 1;
    }
}
