using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.MetaAccounts;

namespace TravelApp.Application.Features.MetaAccounts;

/// <summary>
/// Stores (or refreshes) a Page connection with its access token encrypted at rest.
/// Today the token is supplied directly (e.g. from Graph API Explorer); the Facebook Login
/// OAuth code exchange added with the meta-integrations UI will call this same slice.
/// </summary>
public sealed record ConnectMetaAccountCommand(
    string FacebookPageId,
    string PageName,
    string? InstagramBusinessAccountId,
    string? AdAccountId,
    string AccessToken,
    DateTimeOffset? TokenExpiresAt) : IRequest<MetaAccountDto>;

internal sealed class ConnectMetaAccountValidator : AbstractValidator<ConnectMetaAccountCommand>
{
    public ConnectMetaAccountValidator()
    {
        // Plain messages: these show next to the manual-connection form fields.
        RuleFor(x => x.FacebookPageId).NotEmpty().WithMessage("Enter the Page number.")
            .Matches(@"^\d+$").WithMessage("The Page number has digits only.").MaximumLength(64);
        RuleFor(x => x.PageName).NotEmpty().WithMessage("Enter the Page name.").MaximumLength(200);
        RuleFor(x => x.InstagramBusinessAccountId).Matches(@"^\d+$").WithMessage("The Instagram account number has digits only.").MaximumLength(64);
        RuleFor(x => x.AdAccountId).Matches(@"^act_\d+$").WithMessage("The ad account number has digits only.").MaximumLength(64);
        RuleFor(x => x.AccessToken).NotEmpty().WithMessage("Paste the connection key.").MaximumLength(4096).WithMessage("This connection key is too long.");
    }
}

internal sealed class ConnectMetaAccountHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    ITokenProtector tokenProtector,
    TimeProvider time) : IRequestHandler<ConnectMetaAccountCommand, MetaAccountDto>
{
    public async Task<MetaAccountDto> Handle(ConnectMetaAccountCommand request, CancellationToken cancellationToken)
    {
        var account = await MetaAccountUpsert.UpsertAsync(db, currentUser.AgencyId, request.FacebookPageId, request.PageName,
            request.InstagramBusinessAccountId, request.AdAccountId, tokenProtector.Protect(request.AccessToken), request.TokenExpiresAt,
            facebookUserId: null, time.GetUtcNow(), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return MetaAccountDto.From(account);
    }
}

/// <summary>Connect a new Page or refresh an existing one (shared by the manual form and Facebook Login).</summary>
internal static class MetaAccountUpsert
{
    public static async Task<MetaAccount> UpsertAsync(
        IApplicationDbContext db,
        Guid agencyId,
        string pageId,
        string pageName,
        string? instagramId,
        string? adAccountId,
        string protectedToken,
        DateTimeOffset? tokenExpiresAt,
        string? facebookUserId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var account = await db.MetaAccounts.SingleOrDefaultAsync(m => m.AgencyId == agencyId && m.FacebookPageId == pageId, cancellationToken);
        if (account is null)
        {
            account = MetaAccount.Connect(agencyId, pageId, pageName, instagramId, adAccountId, protectedToken, tokenExpiresAt, now);
            db.MetaAccounts.Add(account);
        }
        else
        {
            account.Refresh(pageName, instagramId, adAccountId, protectedToken, tokenExpiresAt, now);
        }
        account.SetFacebookUser(facebookUserId ?? account.FacebookUserId);
        return account;
    }
}
