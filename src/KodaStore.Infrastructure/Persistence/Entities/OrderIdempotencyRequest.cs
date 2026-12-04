namespace KodaStore.Infrastructure.Persistence.Entities;

public sealed class OrderIdempotencyRequest
{
    private OrderIdempotencyRequest() { }

    public Guid UserId { get; private set; }
    public Guid Key { get; private set; }
    public string RequestHash { get; private set; } = string.Empty;
    public string Status { get; private set; } = string.Empty;
    public string? ResponseJson { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? CompleteAtUtc { get; private set; }

    public OrderIdempotencyRequest(Guid userId, Guid key, string requestHash)
    {
        UserId = userId;
        Key = key;
        RequestHash = requestHash;

        Status = "Processing";
        CreatedAtUtc = DateTimeOffset.UtcNow;
    }
    public void Complete(string responseJson)
    {
        ResponseJson = responseJson;
        Status = "Completed";
        CompleteAtUtc = DateTimeOffset.UtcNow;
    }
}