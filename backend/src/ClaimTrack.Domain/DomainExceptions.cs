namespace ClaimTrack.Domain;

/// <summary>Base for every rule the domain refuses. The Api maps each subclass to one HTTP status.</summary>
public abstract class DomainException(string message) : Exception(message);

/// <summary>The claim's current status doesn't allow this action (Api: 409).</summary>
public sealed class InvalidTransitionException(string message) : DomainException(message);

/// <summary>
/// The input breaks a business rule, e.g. a negative reserve (Api: 422).
/// <c>Field</c> names the request field at fault (camelCase), so the Api can return a per-field error.
/// </summary>
public sealed class BusinessRuleException(string field, string message) : DomainException(message)
{
    public string Field { get; } = field;
}

/// <summary>This user may not do this, e.g. wrong role or not the assigned officer (Api: 403).</summary>
public sealed class NotAllowedException(string message) : DomainException(message);
