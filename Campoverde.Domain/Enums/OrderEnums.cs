namespace Campoverde.Domain.Enums;

public enum OrderStatus
{
    New,
    Confirmed,
    Paid,
    Delivered,
    Cancelled,
}

public enum OrderSource
{
    Web,
    InStore,
}

public enum DeliveryMethod
{
    Pickup,
    Delivery,
}
