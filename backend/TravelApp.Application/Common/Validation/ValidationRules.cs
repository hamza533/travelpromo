using FluentValidation;

namespace TravelApp.Application.Common.Validation;

internal static class ValidationRules
{
    public const string HexColorPattern = "^#[0-9A-Fa-f]{6}$";

    public static IRuleBuilderOptions<T, string?> MustBeAbsoluteHttpUrl<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(value => value is null || IsAbsoluteHttpUrl(value))
            .WithMessage("Enter a full web address, starting with https://");

    private static bool IsAbsoluteHttpUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
