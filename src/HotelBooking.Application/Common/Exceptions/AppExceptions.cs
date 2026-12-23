namespace HotelBooking.Application.Common.Exceptions;

/// <summary>Base for expected failures whose message is safe to show to the client.</summary>
public abstract class AppException(string message, Exception? innerException = null)
    : Exception(message, innerException);

/// <summary>Maps to 401.</summary>
public sealed class UnauthorizedException(string message) : AppException(message);

/// <summary>Maps to 403.</summary>
public sealed class ForbiddenException(string message) : AppException(message);

/// <summary>Maps to 404.</summary>
public sealed class NotFoundException(string message) : AppException(message);

/// <summary>The request clashes with the current state of the data. Maps to 409.</summary>
public sealed class ConflictException(string message, Exception? innerException = null)
    : AppException(message, innerException);

/// <summary>A well-formed request that breaks a business rule. Maps to 422.</summary>
public sealed class BusinessRuleException(string message) : AppException(message);
