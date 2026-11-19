using System.Security.Cryptography;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Application.Common.WhatsApp;
using TravelApp.Domain.WhatsApp;

namespace TravelApp.Application.Features.WhatsApp;

/// <summary>
/// The WhatsApp Business connection card. <see cref="SignupAvailable"/>: Meta's signup popup is set
/// up on the server; <see cref="TestNumberAvailable"/>: a development test number can be connected.
/// </summary>
public sealed record WhatsAppConnectionDto(
    bool Connected,
    string? DisplayPhoneNumber,
    string? VerifiedName,
    WhatsAppAccountMode? Mode,
    DateTimeOffset? ConnectedAt,
    string? LastError,
    bool SignupAvailable,
    string? AppId,
    string? SignupConfigId,
    bool TestNumberAvailable,
    bool CanSyncPhoneApp);

internal static class ConnectionMapping
{
    public static async Task<WhatsAppConnectionDto> ToDtoAsync(IApplicationDbContext db, WhatsAppOptions o, Guid agencyId, CancellationToken ct)
    {
        // The connected number, else the most recent one (to show why it stopped).
        var a = await db.WhatsAppAccounts.AsNoTracking().Where(x => x.AgencyId == agencyId)
            .OrderByDescending(x => x.Status == WhatsAppAccountStatus.Connected).ThenByDescending(x => x.ConnectedAt)
            .FirstOrDefaultAsync(ct);
        var connected = a?.IsConnected == true;
        return new WhatsAppConnectionDto(
            connected,
            connected ? a!.DisplayPhoneNumber : null,
            connected ? a!.VerifiedName : null,
            connected ? a!.Mode : null,
            connected ? a!.ConnectedAt : null,
            a?.LastError,
            o.SignupAvailable,
            o.SignupAvailable ? o.AppId : null,
            o.SignupAvailable ? o.SignupConfigId : null,
            o.Dev.IsConfigured,
            connected && a!.Mode == WhatsAppAccountMode.Coexistence && a.HistorySyncedAt is null);
    }

    /// <summary>
    /// The account record for this number. A different number gets its own record (the old one is
    /// disconnected), so earlier chats and approved follow-ups stay with the number they belong to.
    /// </summary>
    public static async Task<WhatsAppAccount> AccountForNumberAsync(IApplicationDbContext db, Guid agencyId, Guid userId, string phoneNumberId,
        DateTimeOffset now, CancellationToken ct)
    {
        var accounts = await db.WhatsAppAccounts.Where(a => a.AgencyId == agencyId).ToListAsync(ct);
        var same = accounts.FirstOrDefault(a => a.PhoneNumberId == phoneNumberId);
        var others = accounts.Where(a => a != same && a.IsConnected).ToList();
        if (others.Count > 0)
        {
            foreach (var other in others) other.Disconnect(now);
            await db.SaveChangesAsync(ct); // before the new one exists: one connected number per agency
        }
        if (same is not null) return same;
        var created = WhatsAppAccount.Connect(agencyId, userId, now);
        db.WhatsAppAccounts.Add(created);
        return created;
    }
}

public sealed record GetWhatsAppConnectionQuery : IRequest<WhatsAppConnectionDto>;

internal sealed class GetWhatsAppConnectionHandler(IApplicationDbContext db, ICurrentUser currentUser, IOptions<WhatsAppOptions> options)
    : IRequestHandler<GetWhatsAppConnectionQuery, WhatsAppConnectionDto>
{
    public Task<WhatsAppConnectionDto> Handle(GetWhatsAppConnectionQuery request, CancellationToken cancellationToken) =>
        ConnectionMapping.ToDtoAsync(db, options.Value, currentUser.AgencyId, cancellationToken);
}

// ── Connect through Meta's signup popup (Owner) ───────────────────────────────

/// <summary>
/// What the signup popup returned. The code is valid for about 30 seconds, so the page posts it
/// straight away. <see cref="PhoneApp"/>: the business keeps using the WhatsApp Business phone app.
/// </summary>
public sealed record CompleteWhatsAppSignupCommand(string Code, string WabaId, string PhoneNumberId, string? BusinessId, bool PhoneApp)
    : IRequest<WhatsAppConnectionDto>;

internal sealed class CompleteWhatsAppSignupValidator : AbstractValidator<CompleteWhatsAppSignupCommand>
{
    public CompleteWhatsAppSignupValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.WabaId).NotEmpty().Matches("^[0-9]{5,30}$").WithMessage("WhatsApp didn't say which business account was connected.");
        RuleFor(x => x.PhoneNumberId).NotEmpty().Matches("^[0-9]{5,30}$").WithMessage("WhatsApp didn't say which number was connected.");
        RuleFor(x => x.BusinessId).Matches("^[0-9]{5,30}$").When(x => !string.IsNullOrEmpty(x.BusinessId));
    }
}

internal sealed class CompleteWhatsAppSignupHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IWhatsAppClient client,
    ITokenProtector protector,
    IOptions<WhatsAppOptions> options,
    TimeProvider time,
    ILogger<CompleteWhatsAppSignupHandler> logger) : IRequestHandler<CompleteWhatsAppSignupCommand, WhatsAppConnectionDto>
{
    public async Task<WhatsAppConnectionDto> Handle(CompleteWhatsAppSignupCommand request, CancellationToken cancellationToken)
    {
        if (!options.Value.SignupAvailable) throw new ConflictException("WhatsApp signup isn't set up on this server yet.");

        var (token, expiresAt) = await client.ExchangeSignupCodeAsync(request.Code, cancellationToken);
        var phone = await client.GetPhoneNumberAsync(request.PhoneNumberId, token, cancellationToken);
        await client.SubscribeAppAsync(request.WabaId, token, cancellationToken);

        var account = await AccountFor(request.PhoneNumberId, cancellationToken);
        var mode = request.PhoneApp ? WhatsAppAccountMode.Coexistence : WhatsAppAccountMode.EmbeddedSignup;
        var now = time.GetUtcNow();
        account.Attach(mode, request.BusinessId, request.WabaId, request.PhoneNumberId, phone.DisplayPhoneNumber, phone.VerifiedName, phone.QualityRating,
            protector.Protect(token), expiresAt, currentUser.UserId, now);

        // A number moved to the platform must be registered before it can send; phone-app numbers already are.
        if (!request.PhoneApp)
        {
            var pin = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
            try
            {
                await client.RegisterNumberAsync(request.PhoneNumberId, token, pin, cancellationToken);
                account.SetRegistrationPin(protector.Protect(pin));
            }
            catch (UpstreamServiceException ex)
            {
                // Already-registered numbers answer with an error; the connection still works.
                logger.LogWarning(ex, "Registering WhatsApp number {PhoneNumberId} failed", request.PhoneNumberId);
                account.RecordError("WhatsApp didn't confirm the number is ready to send. If replies fail, reconnect.");
            }
        }
        await db.SaveChangesAsync(cancellationToken);
        return await ConnectionMapping.ToDtoAsync(db, options.Value, currentUser.AgencyId, cancellationToken);
    }

    private Task<WhatsAppAccount> AccountFor(string phoneNumberId, CancellationToken ct) =>
        ConnectionMapping.AccountForNumberAsync(db, currentUser.AgencyId, currentUser.UserId, phoneNumberId, time.GetUtcNow(), ct);
}

// ── Connect the development test number (Owner) ───────────────────────────────

public sealed record ConnectWhatsAppTestNumberCommand : IRequest<WhatsAppConnectionDto>;

internal sealed class ConnectWhatsAppTestNumberHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IWhatsAppClient client,
    ITokenProtector protector,
    IOptions<WhatsAppOptions> options,
    TimeProvider time) : IRequestHandler<ConnectWhatsAppTestNumberCommand, WhatsAppConnectionDto>
{
    public async Task<WhatsAppConnectionDto> Handle(ConnectWhatsAppTestNumberCommand request, CancellationToken cancellationToken)
    {
        var dev = options.Value.Dev;
        if (!dev.IsConfigured) throw new ConflictException("No test number is set up on this server.");

        // Another agency may already use the test number (one number can only route to one agency).
        var taken = await db.WhatsAppAccounts.AnyAsync(a => a.PhoneNumberId == dev.PhoneNumberId && a.AgencyId != currentUser.AgencyId
                                                            && a.Status == WhatsAppAccountStatus.Connected, cancellationToken);
        if (taken) throw new ConflictException("The test number is connected to another agency. Disconnect it there first.");

        var phone = await client.GetPhoneNumberAsync(dev.PhoneNumberId!, dev.AccessToken!, cancellationToken);
        await client.SubscribeAppAsync(dev.WabaId!, dev.AccessToken!, cancellationToken);

        var account = await ConnectionMapping.AccountForNumberAsync(db, currentUser.AgencyId, currentUser.UserId, dev.PhoneNumberId!, time.GetUtcNow(), cancellationToken);
        account.Attach(WhatsAppAccountMode.DevConfig, null, dev.WabaId!, dev.PhoneNumberId!, phone.DisplayPhoneNumber, phone.VerifiedName, phone.QualityRating,
            protector.Protect(dev.AccessToken!), null, currentUser.UserId, time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return await ConnectionMapping.ToDtoAsync(db, options.Value, currentUser.AgencyId, cancellationToken);
    }
}

// ── Disconnect / phone-app history (Owner) ────────────────────────────────────

public sealed record DisconnectWhatsAppCommand : IRequest<WhatsAppConnectionDto>;

internal sealed class DisconnectWhatsAppHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IWhatsAppClient client,
    ITokenProtector protector,
    IOptions<WhatsAppOptions> options,
    TimeProvider time,
    ILogger<DisconnectWhatsAppHandler> logger) : IRequestHandler<DisconnectWhatsAppCommand, WhatsAppConnectionDto>
{
    public async Task<WhatsAppConnectionDto> Handle(DisconnectWhatsAppCommand request, CancellationToken cancellationToken)
    {
        var account = await db.WhatsAppAccounts.SingleOrDefaultAsync(a => a.AgencyId == currentUser.AgencyId && a.Status == WhatsAppAccountStatus.Connected, cancellationToken);
        if (account is { IsConnected: true })
        {
            // The test number is shared configuration: leave its subscription alone.
            if (account.Mode != WhatsAppAccountMode.DevConfig)
            {
                try
                {
                    await client.UnsubscribeAppAsync(account.WabaId, protector.Unprotect(account.ProtectedAccessToken), cancellationToken);
                }
                catch (Exception ex) when (ex is UpstreamServiceException or System.Security.Cryptography.CryptographicException)
                {
                    logger.LogWarning(ex, "Unsubscribing WhatsApp account {WabaId} failed; disconnecting anyway", account.WabaId);
                }
            }
            account.Disconnect(time.GetUtcNow());
            await db.SaveChangesAsync(cancellationToken);
        }
        return await ConnectionMapping.ToDtoAsync(db, options.Value, currentUser.AgencyId, cancellationToken);
    }
}

/// <summary>Coexistence: imports the phone app's contacts and up to 180 days of chats (once, within 24 hours of connecting).</summary>
public sealed record SyncWhatsAppPhoneAppCommand : IRequest<WhatsAppConnectionDto>;

internal sealed class SyncWhatsAppPhoneAppHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    WhatsAppSending sending,
    IWhatsAppClient client,
    IOptions<WhatsAppOptions> options,
    TimeProvider time) : IRequestHandler<SyncWhatsAppPhoneAppCommand, WhatsAppConnectionDto>
{
    public async Task<WhatsAppConnectionDto> Handle(SyncWhatsAppPhoneAppCommand request, CancellationToken cancellationToken)
    {
        var account = await db.WhatsAppAccounts.SingleOrDefaultAsync(a => a.AgencyId == currentUser.AgencyId && a.Status == WhatsAppAccountStatus.Connected, cancellationToken)
            ?? throw new ConflictException("Connect your WhatsApp number first.");
        if (account.Mode != WhatsAppAccountMode.Coexistence) throw new ConflictException("Only numbers that stay on the WhatsApp Business app have chats to import.");
        if (account.HistorySyncedAt is not null) throw new ConflictException("Your phone-app chats were already imported.");
        if (time.GetUtcNow() - account.ConnectedAt > TimeSpan.FromHours(24))
            throw new ConflictException("WhatsApp only allows importing chats within 24 hours of connecting. Reconnect to try again.");

        var (_, sender) = await sending.SenderForAsync(account.Id, cancellationToken);
        await client.RequestPhoneAppSyncAsync(account.PhoneNumberId, sender.AccessToken, cancellationToken);
        account.MarkHistorySynced(time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return await ConnectionMapping.ToDtoAsync(db, options.Value, currentUser.AgencyId, cancellationToken);
    }
}
