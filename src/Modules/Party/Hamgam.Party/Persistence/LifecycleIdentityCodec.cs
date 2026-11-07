using System;
using System.IO;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;

namespace Hamgam.Party.Persistence;

// Versioned internal binary representation, not a public request or token format.
// Strings are encoded as exact UTF-16 code units, including isolated surrogates.
public static class LifecycleIdentityCodec
{
    private static void WriteString(BinaryWriter writer, string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        writer.Write(value.Length);
        foreach (var codeUnit in value) writer.Write((ushort)codeUnit);
    }
    public static byte[] Scope(CompanyId company, ActorId actor, string key, LifecycleRequest request)
    {
        ArgumentNullException.ThrowIfNull(company); ArgumentNullException.ThrowIfNull(actor); ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        using var stream = new MemoryStream(); using var writer = new BinaryWriter(stream);
        writer.Write((byte)1); WriteString(writer, company.Value); WriteString(writer, actor.Value);
        writer.Write(Operation(request.Target)); WriteString(writer, request.Id.Value); WriteString(writer, key);
        return stream.ToArray();
    }
    public static byte[] Request(LifecycleRequest request)
    {
        ArgumentNullException.ThrowIfNull(request); ArgumentNullException.ThrowIfNull(request.Id); ArgumentNullException.ThrowIfNull(request.ExpectedVersion);
        using var stream = new MemoryStream(); using var writer = new BinaryWriter(stream);
        writer.Write((byte)1); writer.Write(Operation(request.Target)); WriteString(writer, request.Id.Value);
        writer.Write((int)request.Target); WriteString(writer, request.ExpectedVersion.OpaqueValue);
        // No other material command payload exists for these two operations.
        return stream.ToArray();
    }
    private static byte Operation(CustomerRelationshipState target) => target switch
    {
        CustomerRelationshipState.Inactive => 1,
        CustomerRelationshipState.Active => 2,
        _ => throw new ArgumentOutOfRangeException(nameof(target))
    };
}
