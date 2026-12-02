namespace Fairtax.Services;   // keep the same namespace as CartService

public enum OrderStatus
{
    Pending,
    Preparing,
    OutForDelivery,
    Delivered,
    Cancelled
}

public class OrderLine
{
    public int ProductId { get; set; }
    public string Name { get; set; } = "";
    public string Emoji { get; set; } = "";
    public decimal Price { get; set; }
    public string Unit { get; set; } = "";
    public int Quantity { get; set; }
    public decimal LineTotal => Price * Quantity;
}

public class Order
{
    public string Id { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Pending;

    public string CustomerName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Address { get; set; } = "";
    public string Municipality { get; set; } = "";
    public string Notes { get; set; } = "";

    public string DeliveryMethod { get; set; } = "";
    public string PaymentMethod { get; set; } = "";

    public decimal Subtotal { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal Total { get; set; }

    public List<OrderLine> Lines { get; set; } = new();

    public bool IsPickup => DeliveryMethod == "Self Pickup";
    public int ItemCount => Lines.Sum(l => l.Quantity);

    public string StatusText => Status switch
    {
        OrderStatus.Pending => "Pending",
        OrderStatus.Preparing => "Preparing",
        OrderStatus.OutForDelivery => IsPickup ? "Ready for pickup" : "Out for delivery",
        OrderStatus.Delivered => IsPickup ? "Picked up" : "Delivered",
        _ => "Cancelled"
    };

    public string StatusCss => Status.ToString().ToLowerInvariant();
}

/// <summary>
/// In-memory orders for the prototype. Orders are lost when the app closes.
/// Replace with a database (SQLite) later.
/// </summary>
public class OrderService
{
    private readonly List<Order> _orders = new();
    private int _counter;

    public event Action? OnChange;

    public IReadOnlyList<Order> All =>
        _orders.OrderByDescending(o => o.CreatedAt).ToList();

    public Order? Get(string id) =>
        _orders.FirstOrDefault(o => o.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    public Order Place(Order order)
    {
        order.Id = $"FT-{DateTime.Now:yyMMdd}-{++_counter:000}";
        order.CreatedAt = DateTime.Now;
        order.Status = OrderStatus.Pending;
        _orders.Add(order);
        OnChange?.Invoke();
        return order;
    }

    public void Cancel(string id)
    {
        var order = Get(id);
        if (order is { Status: OrderStatus.Pending })
        {
            order.Status = OrderStatus.Cancelled;
            OnChange?.Invoke();
        }
    }

    /// <summary>Prototype helper: moves an order to its next status.</summary>
    public void Advance(string id)
    {
        var order = Get(id);
        if (order is not null &&
            order.Status != OrderStatus.Delivered &&
            order.Status != OrderStatus.Cancelled)
        {
            order.Status++;
            OnChange?.Invoke();
        }
    }
}