namespace EcommerceApi.Models;

public enum OrderStatus
{
    PendingPayment = 0,
    Confirmed = 1,
    Processing = 2,
    Shipped = 3,
    Delivered = 4,
    Cancelled = 5,
    Refunded = 6,
    PaymentFailed = 7
}

public enum OrderPaymentStatus
{
    Pending = 0,
    Paid = 1,
    Failed = 2,
    Refunded = 3,
    PartialRefund = 4,
    RefundPending = 5
}

public enum PaymentRecordStatus
{
    Created = 0,
    Authorized = 1,
    Captured = 2,
    Failed = 3,
    Refunded = 4,
    PartialRefund = 5,
    RefundPending = 6
}

public enum RefundTransactionStatus
{
    Pending = 0,
    Processed = 1,
    Failed = 2,
    Uncertain = 3
}

public enum DiscountType
{
    Percentage = 0,
    FixedAmount = 1
}

public enum AddressType
{
    Home = 0,
    Work = 1,
    Other = 2
}
