namespace AgroMarket.Api.Database.Entities;

public sealed class FraudAlert
{
    public Guid Id { get; set; }
    public string RuleCode { get; set; } = string.Empty;
    public FraudAlertCategory Category { get; set; }
    public FraudAlertSeverity Severity { get; set; }
    public Guid? SubjectUserId { get; set; }
    public Guid? RelatedOrderId { get; set; }
    public Guid? RelatedProductId { get; set; }
    public Guid? RelatedReviewId { get; set; }
    public string Summary { get; set; } = string.Empty;
    public string? MetadataJson { get; set; }
    public FraudAlertStatus Status { get; set; } = FraudAlertStatus.Open;
    public Guid? ResolvedByUserId { get; set; }
    public string? ResolutionNote { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ResolvedAt { get; set; }

    public User? SubjectUser { get; set; }
    public User? ResolvedByUser { get; set; }
}
