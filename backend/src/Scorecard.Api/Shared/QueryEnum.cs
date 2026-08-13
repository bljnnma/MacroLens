namespace Scorecard.Api.Shared;

/// <summary>
/// Parses an enum out of a query string the way the API writes one out.
///
/// Responses serialize enums as camelCase ("forex", "dollarIndex"), but minimal
/// APIs bind an enum parameter with the case-SENSITIVE Enum.TryParse. The API
/// therefore could not consume the values it emits: ?market=forex answered 400
/// and only ?market=Forex worked. Endpoints take the raw string and come through
/// here so the query contract matches the JSON contract.
/// </summary>
public static class QueryEnum
{
    /// <summary>
    /// Absent or blank yields null — the parameter is optional. An unrecognised
    /// value is a caller error and returns false rather than silently falling
    /// back to a default, which would answer a question nobody asked.
    /// </summary>
    public static bool TryParse<T>(string? value, out T? parsed) where T : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            parsed = null;
            return true;
        }

        // IsDefined guards the numeric form: TryParse happily accepts "99" for
        // any enum and would hand back a value no switch arm covers.
        if (Enum.TryParse<T>(value, ignoreCase: true, out var result) && Enum.IsDefined(result))
        {
            parsed = result;
            return true;
        }

        parsed = null;
        return false;
    }

    public static IResult Rejected<T>(string name, string? value) where T : struct, Enum =>
        Results.BadRequest(new
        {
            error = $"Unknown {name} '{value}'.",
            allowed = Enum.GetNames<T>().Select(Camel)
        });

    private static string Camel(string name) =>
        name.Length == 0 ? name : char.ToLowerInvariant(name[0]) + name[1..];
}
