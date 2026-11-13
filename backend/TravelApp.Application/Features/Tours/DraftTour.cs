using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common.Interfaces;

namespace TravelApp.Application.Features.Tours;

/// <summary>
/// Drafts tour details from free-text notes with AI. Nothing is saved: the draft prefills the
/// form, and the user reviews it (prices especially) before generating content.
/// </summary>
public sealed record DraftTourCommand(string Prompt) : IRequest<TourDraft>;

internal sealed class DraftTourValidator : AbstractValidator<DraftTourCommand>
{
    public DraftTourValidator() =>
        RuleFor(x => x.Prompt).NotEmpty().MinimumLength(20).WithMessage("Describe the tour in a sentence or two (at least 20 characters).")
            .MaximumLength(6000);
}

internal sealed class DraftTourHandler(IApplicationDbContext db, ICurrentUser currentUser, IWorkflowDispatcher dispatcher)
    : IRequestHandler<DraftTourCommand, TourDraft>
{
    public async Task<TourDraft> Handle(DraftTourCommand request, CancellationToken cancellationToken)
    {
        var preferences = await db.Agencies.AsNoTracking()
            .Where(a => a.Id == currentUser.AgencyId)
            .Select(a => new { a.Preferences.CaptionLanguage, a.Preferences.DefaultCurrency })
            .SingleAsync(cancellationToken);

        var ownModel = await db.AgencyAiSettings.AsNoTracking()
            .AnyAsync(s => s.AgencyId == currentUser.AgencyId && s.UseForDrafts, cancellationToken);

        return await dispatcher.DraftTourAsync(
            new TourDraftWorkflowRequest(request.Prompt.Trim(), preferences.CaptionLanguage, preferences.DefaultCurrency, currentUser.AgencyId, ownModel),
            cancellationToken);
    }
}
