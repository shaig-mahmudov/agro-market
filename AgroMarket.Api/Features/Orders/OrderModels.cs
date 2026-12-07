using AgroMarket.Api.Database.Entities;

namespace AgroMarket.Api.Features.Orders;

public sealed record OrderItemDto(
    Guid Id,
    Guid ProductId,
    string ProductTitleSnapshot,
    decimal UnitPriceApplied,
    decimal EstimatedWeightKg,
    decimal? ActualDeliveredWeightKg,
    decimal? RejectedWeightKg,
    string? ProofPhotoUrl);

public sealed record OrderReviewSummaryDto(
    Guid Id,
    decimal OverallRating,
    int QualityRating,
    int AccuracyRating,
    int PackagingRating,
    int DeliveryRating,
    int CommunicationRating,
    int ValueRating,
    string? Comment,
    string? FarmerReply,
    ReviewModerationStatus ModerationStatus,
    DateTimeOffset CreatedAt);

public sealed record OrderDto(
    Guid Id,
    Guid CheckoutGroupId,
    Guid RestaurantId,
    Guid FarmerId,
    string? FarmerName,
    string? FarmerTaxId,
    string? RestaurantName,
    string? RestaurantTaxId,
    Guid? DeliveryRunId,
    FulfillmentType FulfillmentType,
    OrderStatus Status,
    decimal EstimatedTotalAmount,
    decimal PlatformFeeAmount,
    decimal DeliveryFeeAmount,
    decimal FinalTotalAmount,
    PaymentMethod PaymentMethod,
    PaymentStatus PaymentStatus,
    string? DisputeNote,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? ConfirmedAt,
    DateTimeOffset? DeliveredAt,
    DateTimeOffset? CancelledAt,
    DateTimeOffset CreatedAt,
    IReadOnlyList<OrderItemDto> Items,
    bool HasRating = false,
    bool CanRate = false,
    OrderReviewSummaryDto? Review = null);

public sealed record CheckoutGroupDto(
    Guid Id,
    Guid RestaurantId,
    string? RestaurantName,
    string? RestaurantTaxId,
    string DeliveryAddress,
    DateOnly ScheduledDeliveryDate,
    DateTimeOffset CutoffAt,
    decimal TotalDeliveryFee,
    DateTimeOffset CreatedAt,
    IReadOnlyList<OrderDto> Orders);

public static class OrderMappings
{
    public static OrderDto ToOrderDto(Order order)
    {
        var hasRating = order.Review is not null;
        var deliveredAnchor = order.DeliveredAt ?? order.CreatedAt;
        var canRate = !hasRating
            && order.Status == OrderStatus.Delivered
            && DateTimeOffset.UtcNow <= deliveredAnchor.AddDays(14);

        var reviewSummary = order.Review is null
            ? null
            : new OrderReviewSummaryDto(
                order.Review.Id,
                order.Review.OverallRating,
                order.Review.QualityRating,
                order.Review.AccuracyRating,
                order.Review.PackagingRating,
                order.Review.DeliveryRating,
                order.Review.CommunicationRating,
                order.Review.ValueRating,
                order.Review.Comment,
                order.Review.FarmerReply,
                order.Review.ModerationStatus,
                order.Review.CreatedAt);

        return new(
            order.Id,
            order.CheckoutGroupId,
            order.RestaurantId,
            order.FarmerId,
            order.Farmer?.BusinessProfile?.BusinessName ?? order.Farmer?.FullName,
            order.Farmer?.BusinessProfile?.TaxId,
            order.Restaurant?.BusinessProfile?.BusinessName ?? order.Restaurant?.FullName,
            order.Restaurant?.BusinessProfile?.TaxId,
            order.DeliveryRunId,
            order.FulfillmentType,
            order.Status,
            order.EstimatedTotalAmount,
            order.PlatformFeeAmount,
            order.DeliveryFeeAmount,
            order.FinalTotalAmount,
            order.PaymentMethod,
            order.PaymentStatus,
            order.DisputeNote,
            order.ExpiresAt,
            order.ConfirmedAt,
            order.DeliveredAt,
            order.CancelledAt,
            order.CreatedAt,
            order.Items.Select(i => new OrderItemDto(
                i.Id,
                i.ProductId,
                i.ProductTitleSnapshot,
                i.UnitPriceApplied,
                i.EstimatedWeightKg,
                i.ActualDeliveredWeightKg,
                i.RejectedWeightKg,
                i.ProofPhotoUrl)).ToList(),
            hasRating,
            canRate,
            reviewSummary);
    }

    public static CheckoutGroupDto ToCheckoutGroupDto(CheckoutGroup group)
    {
        var firstOrderRestaurant = group.Restaurant ?? group.Orders.FirstOrDefault()?.Restaurant;
        return new(
            group.Id,
            group.RestaurantId,
            firstOrderRestaurant?.BusinessProfile?.BusinessName ?? firstOrderRestaurant?.FullName,
            firstOrderRestaurant?.BusinessProfile?.TaxId,
            group.DeliveryAddress,
            group.ScheduledDeliveryDate,
            group.CutoffAt,
            group.TotalDeliveryFee,
            group.CreatedAt,
            group.Orders.OrderBy(o => o.CreatedAt).Select(ToOrderDto).ToList());
    }
}
