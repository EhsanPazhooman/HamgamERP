using System;
using System.IO;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;

namespace Hamgam.Party.Persistence;

// Internal candidate snapshot representation. A future transaction must persist
// this exact committed result, not reconstruct it from later relationship state.
public static class LifecycleOutcomeCodec
{
    private static void WriteString(BinaryWriter w, string s) { w.Write(s.Length); foreach (var c in s) w.Write((ushort)c); }
    private static string ReadString(BinaryReader r)
    {
        var count = r.ReadInt32(); if (count < 0 || count > (r.BaseStream.Length - r.BaseStream.Position) / 2) throw new InvalidDataException("Invalid string length.");
        var chars = new char[count]; for (var i = 0; i < count; i++) chars[i] = (char)r.ReadUInt16(); return new string(chars);
    }
    public static byte[] Encode(LifecycleOutcome value)
    {
        ArgumentNullException.ThrowIfNull(value);
        using var stream = new MemoryStream(); using var w = new BinaryWriter(stream);
        w.Write((byte)1); w.Write((int)value.Code); w.Write(value.Result is not null);
        if (value.Result is { } result)
        {
            var relationship = result.Relationship;
            WriteString(w, relationship.Id.Value); WriteString(w, relationship.Company.Value);
            switch (relationship.Party)
            {
                case PartyReference.Person person: w.Write((byte)1); WriteString(w, person.Id.Value); break;
                case PartyReference.Company company: w.Write((byte)2); WriteString(w, company.Id.Value); break;
                default: throw new InvalidDataException("Invalid party kind.");
            }
            w.Write((int)relationship.State); WriteString(w, result.Version.OpaqueValue); w.Write(relationship.History.Count);
            foreach (var fact in relationship.History) { w.Write((int)fact.State); WriteString(w, fact.Actor.Value); w.Write(fact.At.Ticks); w.Write((short)fact.At.Offset.TotalMinutes); }
        }
        return stream.ToArray();
    }
    public static LifecycleOutcome Decode(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        using var stream = new MemoryStream(bytes, false); using var r = new BinaryReader(stream);
        if (r.ReadByte() != 1) throw new InvalidDataException("Unknown outcome encoding.");
        var code = (LifecycleOutcomeCode)r.ReadInt32(); if (!Enum.IsDefined(code)) throw new InvalidDataException("Invalid outcome code.");
        VersionedRelationship? result = null;
        if (r.ReadBoolean())
        {
            var id = new CustomerRelationshipId(ReadString(r)); var company = new CompanyId(ReadString(r)); var kind = r.ReadByte(); var partyId = ReadString(r);
            PartyReference party = kind switch { 1 => new PartyReference.Person(new(partyId)), 2 => new PartyReference.Company(new(partyId)), _ => throw new InvalidDataException("Invalid party kind.") };
            var state = (CustomerRelationshipState)r.ReadInt32(); var version = new RelationshipVersion(ReadString(r)); var count = r.ReadInt32();
            if (count < 0 || count > (stream.Length - stream.Position) / 18) throw new InvalidDataException("Invalid history count.");
            var facts = new LifecycleChange[count];
            for (var i = 0; i < count; i++) { var factState = (CustomerRelationshipState)r.ReadInt32(); var actor = new ActorId(ReadString(r)); var ticks = r.ReadInt64(); var offset = r.ReadInt16(); facts[i] = new(factState, actor, new DateTimeOffset(ticks, TimeSpan.FromMinutes(offset))); }
            result = new(CustomerRelationship.Restore(id, party, company, state, facts), version);
        }
        if (stream.Position != stream.Length) throw new InvalidDataException("Trailing outcome data.");
        if ((code == LifecycleOutcomeCode.Success) != (result is not null)) throw new InvalidDataException("Outcome result mismatch.");
        return new(code, result);
    }
}
