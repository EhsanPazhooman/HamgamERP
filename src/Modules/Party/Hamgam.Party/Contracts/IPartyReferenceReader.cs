using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Domain;

namespace Hamgam.Party.Contracts;

// Implementations must check the current authoritative reference and its accessibility
// in the established Company scope; a typed identifier alone proves neither.
public interface IPartyReferenceReader
{
    ValueTask<bool> IsAccessibleAsync(PartyReference party, CompanyId effectiveCompany, CancellationToken cancellationToken);
}
