using MediatR;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Application.Common.Storage;

namespace TravelApp.Application.Features.Settings;

public sealed record GetStorageUsageQuery : IRequest<StorageUsageDto>;

internal sealed class GetStorageUsageHandler(ICurrentUser currentUser, StorageQuota quota)
    : IRequestHandler<GetStorageUsageQuery, StorageUsageDto>
{
    public async Task<StorageUsageDto> Handle(GetStorageUsageQuery request, CancellationToken cancellationToken) =>
        StorageUsageDto.From(await quota.GetUsageAsync(currentUser.AgencyId, cancellationToken));
}
