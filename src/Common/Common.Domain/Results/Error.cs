namespace Common.Domain.Results;

/// <summary>
///     A business error. Errors are values, not exceptions: expected failures travel through
///     <see cref="Result" /> instead of the exception pipeline.
///     <para>
///         What kind of error it is, is its type: <see cref="ValidationError" />,
///         <see cref="NotFoundError" /> or <see cref="ConflictError" />. The hierarchy is closed, so
///         these three are all there are, and an outer layer (e.g. the API) that translates an
///         error into a transport-specific result switches over them without a fallback. A fourth
///         kind then fails the build wherever it is not handled yet, instead of silently becoming
///         whatever the fallback was.
///     </para>
/// </summary>
/// <param name="Code">
///     Stable, machine-readable identifier, prefixed with the bounded context that owns it, e.g.
///     <c>Absences.Overlapping</c>.
/// </param>
/// <param name="Message">Human-readable description, shown in the UI.</param>
public closed record Error(string Code, string Message)
{
    public static Error Validation(string code, string message)
    {
        return new ValidationError(code, message);
    }

    public static Error NotFound(string code, string message)
    {
        return new NotFoundError(code, message);
    }

    public static Error Conflict(string code, string message)
    {
        return new ConflictError(code, message);
    }
}

/// <summary>The request itself is wrong: a value is missing or breaks a rule.</summary>
public sealed record ValidationError(string Code, string Message) : Error(Code, Message);

/// <summary>What the request refers to does not exist.</summary>
public sealed record NotFoundError(string Code, string Message) : Error(Code, Message);

/// <summary>The request is valid, but the current state does not allow it.</summary>
public sealed record ConflictError(string Code, string Message) : Error(Code, Message);
