namespace ResumeForge.Domain.Common;

/// <summary>A business rule was broken, e.g. a required field was empty. Safe to show to the user.</summary>
public class DomainValidationException : Exception
{
    public DomainValidationException() { }
    public DomainValidationException(string message) : base(message) { }
    public DomainValidationException(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>
/// The requested item doesn't exist <em>for the current user</em>. Also thrown when the item belongs to
/// someone else, so callers can't probe which IDs exist.
/// </summary>
public class NotFoundException : Exception
{
    public NotFoundException() { }
    public NotFoundException(string message) : base(message) { }
    public NotFoundException(string message, Exception innerException) : base(message, innerException) { }
}
