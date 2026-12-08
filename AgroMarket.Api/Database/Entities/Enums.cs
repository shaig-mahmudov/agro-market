namespace AgroMarket.Api.Database.Entities;

public enum UserRole
{
    Farmer = 0,
    Restaurant = 1,
    Driver = 2,
    Admin = 3
}

public enum DeliveryRunStatus
{
    Planned = 0,
    PickingUp = 1,
    InTransit = 2,
    Completed = 3
}

public enum FulfillmentType
{
    PlatformCourier = 0,
    FarmerDelivery = 1,
    BuyerPickup = 2
}

public enum OrderStatus
{
    Pending = 0,
    Confirmed = 1,
    PickedUp = 2,
    InTransit = 3,
    DeliveredPendingApproval = 4,
    Delivered = 5,
    Disputed = 6,
    Cancelled = 7
}

public enum PaymentMethod
{
    CashOnDelivery = 0,
    BankTransfer = 1,
    WeeklyInvoice = 2
}

public enum PaymentStatus
{
    Unpaid = 0,
    Paid = 1,
    Disputed = 2
}

public enum ReviewModerationStatus
{
    Published = 0,
    Flagged = 1,
    Hidden = 2
}

public enum StockMovementType
{
    CheckoutReserve = 0,
    OrderRejectRestore = 1,
    OrderExpiryRestore = 2,
    DeliveryVarianceAdjust = 3,
    ManualAdjustment = 4,
    AutoPause = 5,
    AutoReactivate = 6,
    ScheduledRestock = 7
}

public enum StockStatus
{
    InStock = 0,
    LowStock = 1,
    OutOfStock = 2,
    AutoPaused = 3
}

public enum FraudAlertCategory
{
    Auth = 0,
    Order = 1,
    Review = 2,
    Inventory = 3,
    Delivery = 4,
    Profile = 5
}

public enum FraudAlertSeverity
{
    Low = 0,
    Medium = 1,
    High = 2,
    Critical = 3
}

public enum FraudAlertStatus
{
    Open = 0,
    Investigating = 1,
    Resolved = 2,
    Dismissed = 3
}

public enum BuyerType
{
    Restaurant = 0,
    Market = 1,
    Wholesaler = 2,
    Individual = 3,
    Other = 4
}

public enum BuyerRequestStatus
{
    Open = 0,
    Fulfilled = 1,
    Cancelled = 2,
    Expired = 3
}

public enum BuyerRequestOfferStatus
{
    Pending = 0,
    Accepted = 1,
    Rejected = 2,
    Withdrawn = 3
}
