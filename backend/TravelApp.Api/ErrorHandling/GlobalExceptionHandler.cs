using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TravelApp.Application.Common;
using TravelApp.Application.Common.Exceptions;
using TravelApp.Domain.Common;

namespace TravelApp.Api.ErrorHandling;

/// <summary>Translates application/domain exceptions into RFC 9457 ProblemDetails responses.</summary>
internal sealed class GlobalExceptionHandler(IProblemDetailsService problemDetailsService, ILogger<GlobalExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // Every detail is written for customers: technical text (tool names, codes, raw upstream
        // messages) never reaches the app. The original exception is still logged below.
        var (status, title, detail) = exception switch
        {
            ValidationException => (StatusCodes.Status400BadRequest, "Please check the form", "Some fields need your attention."),
            // Malformed JSON / unbindable parameters from minimal-API binding.
            BadHttpRequestException e => (e.StatusCode, "Please check the form", "Some of the information sent wasn't valid. Please check the form and try again."),
            UnauthorizedException => (StatusCodes.Status401Unauthorized, "Please sign in", "Your session has ended. Please sign in again."),
            NotFoundException e => (StatusCodes.Status404NotFound, "Not found", e.Message),
            StorageQuotaExceededException e => (StatusCodes.Status409Conflict, "Storage full", e.Message),
            // Our own rule messages are written for customers already: shown as they are.
            ConflictException e => (StatusCodes.Status409Conflict, "Can't do that right now", e.Message),
            ForbiddenException e => (StatusCodes.Status403Forbidden, "Not allowed", e.Message),
            DomainException e => (StatusCodes.Status409Conflict, "Can't do that right now", e.Message),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "Changed elsewhere",
                "Someone else changed this at the same time. Reload the page and try again."),
            UpstreamServiceException e => (StatusCodes.Status502BadGateway, "Couldn't finish that", FriendlyErrors.For(e.Message)!),
            _ => (StatusCodes.Status500InternalServerError, "Something went wrong", FriendlyErrors.Fallback(ErrorArea.General)),
        };

        if (status >= StatusCodes.Status500InternalServerError || exception is UpstreamServiceException)
            logger.LogError(exception, "Request failed with {Status}", status);
        else if (exception is NotFoundException notFound)
            logger.LogInformation("Not found: {Resource} {Key}", notFound.Resource, notFound.Key);

        var problem = new ProblemDetails { Status = status, Title = title, Detail = detail };
        if (exception is ValidationException validation)
        {
            problem.Extensions["errors"] = validation.Errors
                .GroupBy(e => JsonNamingPolicy.CamelCase.ConvertName(e.PropertyName))
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
        }
        if (exception is StorageQuotaExceededException storage)
        {
            // A stable code lets the UI show the storage meter / "manage storage" link instead of a generic error.
            problem.Extensions["code"] = "storage_full";
            problem.Extensions["usedBytes"] = storage.UsedBytes;
            problem.Extensions["quotaBytes"] = storage.QuotaBytes;
        }

        httpContext.Response.StatusCode = status;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }
}
