using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Domain.Users;

namespace TravelApp.Application.Features.Account;

public sealed record AccountDto(Guid UserId, string Email, string FullName, string AgencyName, TeamRole Role);

// ── Get ───────────────────────────────────────────────────────────────────────

public sealed record GetAccountQuery : IRequest<AccountDto>;

internal sealed class GetAccountHandler(IApplicationDbContext db, ICurrentUser currentUser) : IRequestHandler<GetAccountQuery, AccountDto>
{
    public async Task<AccountDto> Handle(GetAccountQuery request, CancellationToken cancellationToken) =>
        await db.AgencyUsers.AsNoTracking()
            .Where(u => u.Id == currentUser.UserId)
            .Join(db.Agencies, u => u.AgencyId, a => a.Id, (u, a) => new AccountDto(u.Id, u.Email, u.FullName, a.Name, u.Role))
            .SingleOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException(nameof(User), currentUser.UserId);
}

// ── Update name ───────────────────────────────────────────────────────────────

public sealed record UpdateAccountCommand(string FullName) : IRequest<AccountDto>;

internal sealed class UpdateAccountValidator : AbstractValidator<UpdateAccountCommand>
{
    public UpdateAccountValidator() => RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
}

internal sealed class UpdateAccountHandler(IApplicationDbContext db, ICurrentUser currentUser, ISender sender)
    : IRequestHandler<UpdateAccountCommand, AccountDto>
{
    public async Task<AccountDto> Handle(UpdateAccountCommand request, CancellationToken cancellationToken)
    {
        var user = await db.AgencyUsers.SingleOrDefaultAsync(u => u.Id == currentUser.UserId, cancellationToken)
            ?? throw new NotFoundException(nameof(User), currentUser.UserId);
        user.Rename(request.FullName);
        await db.SaveChangesAsync(cancellationToken);
        return await sender.Send(new GetAccountQuery(), cancellationToken);
    }
}

// ── Change password ───────────────────────────────────────────────────────────

public sealed record ChangePasswordCommand(string CurrentPassword, string NewPassword) : IRequest;

internal sealed class ChangePasswordValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty();
        RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(8)
            .NotEqual(x => x.CurrentPassword).WithMessage("Choose a password different from the current one.");
    }
}

internal sealed class ChangePasswordHandler(IIdentityService identity, ICurrentUser currentUser) : IRequestHandler<ChangePasswordCommand>
{
    public async Task Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        var failures = await identity.ChangePasswordAsync(currentUser.UserId, request.CurrentPassword, request.NewPassword, cancellationToken);
        if (failures.Count == 0) return;

        throw new ValidationException(failures.Select(f => f.Code == "PasswordMismatch"
            ? new ValidationFailure(nameof(request.CurrentPassword), "The current password is incorrect.")
            : new ValidationFailure(nameof(request.NewPassword), f.Description)));
    }
}
