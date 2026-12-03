using System.Net.Http.Json;

namespace Fairtax.Services;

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
    public string Emoji { get; set; } = "🌱";
    public decimal Price { get; set; }
    public string Unit { get; set; } = "";
    public int Quantity { get; set; }
    public decimal LineTotal => Price * Quantity;
}

public class Order
{
    public int DbId { get; set; }
    public string Id { get; set; } = "";
    public int UserId { get; set; }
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

public class OrderService
{
    private readonly HttpClient _http;
    private readonly List<Order> _orders = new();
    private readonly Dictionary<int, List<Order>> _ordersByUserId = new();

    public event Action? OnChange;

    public OrderService(IHttpClientFactory httpClientFactory)
    {
        _http = httpClientFactory.CreateClient("FarmApi");
    }

    public IReadOnlyList<Order> All =>
        _orders.OrderByDescending(o => o.CreatedAt).ToList();

    public IReadOnlyList<Order> ForUser(int userId) =>
        _ordersByUserId.TryGetValue(userId, out var orders)
            ? orders.OrderByDescending(order => order.CreatedAt).ToList()
            : Array.Empty<Order>();

    public Order? Get(string id) =>
        _orders.FirstOrDefault(order => order.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) ??
        _ordersByUserId.Values
            .SelectMany(orders => orders)
            .FirstOrDefault(order => order.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    // Fetch all orders from SQL Server API (for Admin / Farmer dashboard)
    public async Task<string?> LoadAllOrdersAsync()
    {
        try
        {
            using var response = await _http.GetAsync("api/orders");
            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                return string.IsNullOrWhiteSpace(error)
                    ? $"Could not load orders (HTTP {(int)response.StatusCode})."
                    : $"Could not load orders: {error.Trim('"')}";
            }

            var apiOrders = await response.Content.ReadFromJsonAsync<List<ApiOrderResponse>>();
            if (apiOrders is null)
            {
                return "The server returned an empty order response.";
            }

            _orders.Clear();
            foreach (var order in apiOrders)
            {
                _orders.Add(MapFromApi(order));
            }

            OnChange?.Invoke();
            return null;
        }
        catch (HttpRequestException ex)
        {
            return $"Could not connect to the orders server: {ex.Message}";
        }
        catch (System.Text.Json.JsonException ex)
        {
            return $"The orders server returned invalid data: {ex.Message}";
        }
    }

    // Fetch orders for a specific logged-in user without replacing the seller's order list.
    public async Task<string?> LoadUserOrdersAsync(int userId)
    {
        try
        {
            using var response = await _http.GetAsync($"api/orders/user/{userId}");
            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                return string.IsNullOrWhiteSpace(error)
                    ? $"Could not load your orders (HTTP {(int)response.StatusCode})."
                    : $"Could not load your orders: {error.Trim('"')}";
            }

            var apiOrders = await response.Content.ReadFromJsonAsync<List<ApiOrderResponse>>();
            if (apiOrders is null)
            {
                return "The server returned an empty order response.";
            }

            _ordersByUserId[userId] = apiOrders.Select(MapFromApi).ToList();
            OnChange?.Invoke();
            return null;
        }
        catch (HttpRequestException ex)
        {
            return $"Could not connect to the orders server: {ex.Message}";
        }
        catch (System.Text.Json.JsonException ex)
        {
            return $"The orders server returned invalid data: {ex.Message}";
        }
    }

    // Save a new order to SQL Server via POST /api/orders
    public async Task<(bool Success, Order? SavedOrder, string ErrorMessage)> PlaceAsync(Order order)
    {
        var payload = new
        {
            UserId = order.UserId,
            CustomerName = order.CustomerName,
            CustomerEmail = order.Email,
            CustomerPhone = order.Phone,
            DeliveryMethod = order.DeliveryMethod,
            DeliveryAddress = string.IsNullOrWhiteSpace(order.Address) ? null : order.Address,
            Municipality = string.IsNullOrWhiteSpace(order.Municipality) ? null : order.Municipality,
            DeliveryNotes = string.IsNullOrWhiteSpace(order.Notes) ? null : order.Notes,
            PaymentMethod = order.PaymentMethod,
            Subtotal = order.Subtotal,
            DeliveryFee = order.DeliveryFee,
            TotalAmount = order.Total,
            Items = order.Lines.Select(l => new
            {
                ProductId = l.ProductId,
                ProductName = l.Name,
                UnitPrice = l.Price,
                Unit = l.Unit,
                Quantity = l.Quantity
            }).ToList()
        };

        try
        {
            var response = await _http.PostAsJsonAsync("api/orders", payload);
            if (!response.IsSuccessStatusCode)
            {
                var err = await response.Content.ReadAsStringAsync();
                return (false, null, err.Trim('"'));
            }

            var created = await response.Content.ReadFromJsonAsync<OrderCreatedResult>();
            order.DbId = created?.OrderId ?? 0;
            order.Id = $"FT-{DateTime.Now:yyMMdd}-{order.DbId:000}";
            order.CreatedAt = DateTime.Now;
            order.Status = OrderStatus.Pending;

            _orders.Add(order);
            if (!_ordersByUserId.TryGetValue(order.UserId, out var userOrders))
            {
                userOrders = new List<Order>();
                _ordersByUserId[order.UserId] = userOrders;
            }

            userOrders.Add(order);
            OnChange?.Invoke();

            return (true, order, "");
        }
        catch (Exception ex)
        {
            return (false, null, $"Could not connect to server: {ex.Message}");
        }
    }

    public async Task CancelAsync(string id)
    {
        var order = Get(id);
        if (order is { Status: OrderStatus.Pending })
        {
            var response = await _http.PutAsJsonAsync($"api/orders/{order.DbId}/status", new { Status = "Cancelled" });
            if (response.IsSuccessStatusCode)
            {
                order.Status = OrderStatus.Cancelled;
                OnChange?.Invoke();
            }
        }
    }

    public async Task AdvanceAsync(string id)
    {
        var order = Get(id);
        if (order is not null &&
            order.Status != OrderStatus.Delivered &&
            order.Status != OrderStatus.Cancelled)
        {
            var nextStatus = order.Status + 1;
            string dbStatus = nextStatus switch
            {
                OrderStatus.Preparing => "Confirmed",
                OrderStatus.OutForDelivery => "Out for Delivery",
                OrderStatus.Delivered => "Completed",
                _ => "Pending"
            };

            var response = await _http.PutAsJsonAsync($"api/orders/{order.DbId}/status", new { Status = dbStatus });
            if (response.IsSuccessStatusCode)
            {
                order.Status = nextStatus;
                OnChange?.Invoke();
            }
        }
    }

    private static Order MapFromApi(ApiOrderResponse o)
    {
        return new Order
        {
            DbId = o.Id,
            Id = $"FT-{o.CreatedAt:yyMMdd}-{o.Id:000}",
            UserId = o.UserId,
            CustomerName = o.CustomerName ?? "",
            Email = o.CustomerEmail ?? "",
            Phone = o.CustomerPhone ?? "",
            DeliveryMethod = o.DeliveryMethod ?? "",
            Address = o.DeliveryAddress ?? "",
            Municipality = o.Municipality ?? "",
            Notes = o.DeliveryNotes ?? "",
            PaymentMethod = o.PaymentMethod ?? "",
            Subtotal = o.Subtotal,
            DeliveryFee = o.DeliveryFee,
            Total = o.TotalAmount,
            CreatedAt = o.CreatedAt.ToLocalTime(),
            Status = o.OrderStatus switch
            {
                "Confirmed" => OrderStatus.Preparing,
                "Out for Delivery" => OrderStatus.OutForDelivery,
                "Completed" => OrderStatus.Delivered,
                "Cancelled" => OrderStatus.Cancelled,
                _ => OrderStatus.Pending
            },
            Lines = o.Items?.Select(i => new OrderLine
            {
                ProductId = i.ProductId,
                Name = i.ProductName,
                Price = i.UnitPrice,
                Unit = i.Unit,
                Quantity = i.Quantity
            }).ToList() ?? new()
        };
    }

    private class OrderCreatedResult
    {
        public int OrderId { get; set; }
    }

    private class ApiOrderResponse
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string? CustomerName { get; set; }
        public string? CustomerEmail { get; set; }
        public string? CustomerPhone { get; set; }
        public string? DeliveryMethod { get; set; }
        public string? DeliveryAddress { get; set; }
        public string? Municipality { get; set; }
        public string? DeliveryNotes { get; set; }
        public string? PaymentMethod { get; set; }
        public decimal Subtotal { get; set; }
        public decimal DeliveryFee { get; set; }
        public decimal TotalAmount { get; set; }
        public string? OrderStatus { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<ApiOrderItemResponse>? Items { get; set; }
    }

    private class ApiOrderItemResponse
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = "";
        public decimal UnitPrice { get; set; }
        public string Unit { get; set; } = "";
        public int Quantity { get; set; }
    }
}
