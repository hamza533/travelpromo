using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Scalar.AspNetCore;
using TravelApp.Api.Authorization;
using TravelApp.Api.Endpoints;
using TravelApp.Api.ErrorHandling;
using TravelApp.Api.Services;
using TravelApp.Api.Webhooks;
using TravelApp.Application;
using TravelApp.Application.Common.Interfaces;
using TravelApp.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddAuthorization(options => options.AddTeamPolicies());
builder.Services.AddScoped<IAuthorizationHandler, TeamRequirementHandler>();
builder.Services.AddSingleton<IAuthorizationHandler, AccessKeyRequirementHandler>();
builder.Services.AddAccessKeyRateLimits();
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, TeamAuthorizationResultHandler>();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()));

builder.Services.AddOpenApi();

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(); // http://localhost:5000/scalar
}

app.UseMediaFiles(); // /media/** — before auth: Meta and the renderer fetch these anonymously
app.UseCors();
app.UseMiddleware<WebhookSignatureMiddleware>();
app.UseAuthentication();
app.UseRateLimiter(); // per access key; the app's own users aren't limited
app.UseAuthorization();
app.UseMiddleware<AccessKeyActivityMiddleware>();

app.MapHealthChecks("/health");

var api = app.MapGroup("/api");
api.MapAuthEndpoints();
api.MapBrandKitEndpoints();
api.MapSettingsEndpoints();
api.MapWhatsAppEndpoints();
api.MapWhatsAppInboxEndpoints();
api.MapAccessKeyEndpoints();
api.MapAccountEndpoints();
api.MapCampaignEndpoints();
api.MapPostEndpoints();
api.MapLibraryEndpoints();
api.MapFolderEndpoints();
api.MapSampleEndpoints();
api.MapMetaAccountEndpoints();
api.MapTeamEndpoints();
api.MapInsightsEndpoints();
api.MapWebhookEndpoints();
api.MapUploadEndpoints();

app.Run();
