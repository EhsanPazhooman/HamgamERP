namespace Hamgam.ApiHost;

// These identifiers are opaque. Constructing one does not authenticate an actor
// or establish a Company; only a separately approved server boundary can do that.
internal sealed class ActorId
{
    internal ActorId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    internal string Value { get; }
}

internal sealed class CompanyId
{
    internal CompanyId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    internal string Value { get; }
}

// A successful result is an assertion by the trusted server-side resolver,
// not proof that the identifiers were authenticated or server-resolved.
internal sealed class EstablishedContext
{
    internal EstablishedContext(ActorId actor, CompanyId company)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(company);
        Actor = actor;
        Company = company;
    }

    internal ActorId Actor { get; }
    internal CompanyId Company { get; }
}

internal abstract class ContextResolution
{
    private ContextResolution() { }

    internal sealed class Success : ContextResolution
    {
        internal Success(EstablishedContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            Context = context;
        }

        internal EstablishedContext Context { get; }
    }

    internal sealed class Failure : ContextResolution { }
}

// Implementations must authenticate the actor and establish Company on the
// server. Resolution does not grant authorization or business eligibility.
// No implementation is registered until its trust source is approved.
internal interface ITrustedContextResolver
{
    ValueTask<ContextResolution> ResolveAsync(CancellationToken cancellationToken);
}
