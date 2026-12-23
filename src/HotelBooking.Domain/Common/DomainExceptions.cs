namespace HotelBooking.Domain.Common;

/// <summary>The request breaks a business rule. The message is safe to show to the client. Maps to 422.</summary>
public sealed class BusinessRuleException(string message) : Exception(message);

/// <summary>The record's current state doesn't allow the change. Maps to 409.</summary>
public sealed class InvalidStateException(string message) : Exception(message);
