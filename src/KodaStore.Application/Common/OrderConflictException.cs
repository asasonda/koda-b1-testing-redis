namespace KodaStore.Application.Common;

public sealed class OrderConflictException : Exception
{
    public OrderConflictException(string message) : base(message) { }
}