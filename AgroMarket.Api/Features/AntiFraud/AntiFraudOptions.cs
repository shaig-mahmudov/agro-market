namespace AgroMarket.Api.Features.AntiFraud;

public sealed class AntiFraudOptions
{
    public const string SectionName = "AntiFraud";

    public int MaxConcurrentPendingOrdersPerBuyer { get; set; } = 5;
    public decimal FirstOrderValueAlertThreshold { get; set; } = 500m;
    public decimal AbnormalOrderMultiplier { get; set; } = 3.0m;
    public int OtpDistinctPhonesPerIpPerHour { get; set; } = 5;
    public int DisputesIn30DaysThreshold { get; set; } = 3;
    public int HighVarianceOrdersIn30DaysThreshold { get; set; } = 3;
    public int FarmerRejectionsIn14DaysThreshold { get; set; } = 4;
    public int ReviewBurstCount { get; set; } = 3;
    public int ReviewBurstWindowMinutes { get; set; } = 30;
    public decimal PriceAnomalyLowRatio { get; set; } = 0.25m;
    public decimal PriceAnomalyHighRatio { get; set; } = 4.0m;
}
