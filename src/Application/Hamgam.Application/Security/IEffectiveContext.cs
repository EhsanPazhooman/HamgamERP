using Hamgam.Foundation.Contracts;

namespace Hamgam.Application.Security;

// An assertion made by an approved trusted boundary, not authentication or authorization.
// No provider or Host integration is supplied by this preparation.
public interface IEffectiveContext
{
    ActorId Actor { get; }
    CompanyId Company { get; }
}
