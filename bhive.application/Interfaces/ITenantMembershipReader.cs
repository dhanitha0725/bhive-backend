using bhive.application.DTOs.UserDtos;

namespace bhive.application.Interfaces;

public interface ITenantMembershipReader
{
    Task<bool> IsActiveOwnerAsync(
        ExternalIdentityDto identity, Guid tenantId, CancellationToken cancellationToken);
}
