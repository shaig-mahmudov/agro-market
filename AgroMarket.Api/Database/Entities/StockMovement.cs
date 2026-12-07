namespace AgroMarket.Api.Database.Entities;

public sealed class StockMovement
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public Guid? OrderId { get; set; }
    public Guid? ActorUserId { get; set; }
    public StockMovementType MovementType { get; set; }
    public decimal DeltaKg { get; set; }
    public decimal BalanceBeforeKg { get; set; }
    public decimal BalanceAfterKg { get; set; }
    public string? Reason { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Product Product { get; set; } = null!;
    public Order? Order { get; set; }
    public User? ActorUser { get; set; }
}
