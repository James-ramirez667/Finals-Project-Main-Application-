using System.Net.Http.Json;
using System.Text.Json;

namespace Main_Application.Services;

public enum OrderStatus
{
    Pending,
    Accepted,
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
    public byte[]? Picture { get; set; }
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
        OrderStatus.Accepted => "Accepted",
        OrderStatus.Preparing => "Preparing",
        OrderStatus.OutForDelivery => "Out for Delivery",
        OrderStatus.Delivered => "Delivered",
        OrderStatus.Cancelled => "Cancelled",
        _ => "Pending"
    };

    public string StatusCss => Status switch
    {
        OrderStatus.Pending => "pending",
        OrderStatus.Accepted => "accepted",
        OrderStatus.Preparing => "preparing",
        OrderStatus.OutForDelivery => "shipping",
        OrderStatus.Delivered => "delivered",
        OrderStatus.Cancelled => "cancelled",
        _ => "pending"
    };

    public string StatusDescription => Status switch
    {
        OrderStatus.Pending => "Waiting for the seller to review and accept your order.",
        OrderStatus.Accepted => "The seller accepted your order and scheduled harvest prep.",
        OrderStatus.Preparing => "Your fresh produce is being harvested, packed, and checked.",
        OrderStatus.OutForDelivery => "Your order is on the way to your delivery address.",
        OrderStatus.Delivered => "Order delivered and completed.",
        OrderStatus.Cancelled => "This order was cancelled.",
        _ => "Order received."
    };
}

public class OrderService : IDisposable
{
    private readonly HttpClient _http;
    private readonly List<Order> _orders = new();
    private CancellationTokenSource? _refreshCts;
    private int? _trackedUserId;
    private bool _trackAllOrders;
    private int? _trackedSellerUserId;
    public event Action? OnChange;

    public OrderService(IHttpClientFactory httpClientFactory)
    {
        _http = httpClientFactory.CreateClient("FarmApi");
        StartAutoRefresh(TimeSpan.FromSeconds(10));
    }

    private void StartAutoRefresh(TimeSpan interval)
    {
        _refreshCts = new CancellationTokenSource();
        var token = _refreshCts.Token;

        _ = Task.Run(async () =>
        {
            using var timer = new PeriodicTimer(interval);
            try
            {
                while (await timer.WaitForNextTickAsync(token))
                {
                    if (_trackedSellerUserId is int sellerId)
                    {
                        await LoadSellerOrdersAsync(sellerId);
                    }
                    else if (_trackAllOrders)
                    {
                        await LoadAllOrdersAsync();
                    }
                    else if (_trackedUserId is int userId)
                    {
                        await LoadUserOrdersAsync(userId);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // App closes
            }
        }, token);
    }

    public IReadOnlyList<Order> All =>
        _orders.OrderByDescending(o => o.CreatedAt).ToList();

    public Order? Get(string id) =>
        _orders.FirstOrDefault(o => o.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    public async Task<string?> LoadAllOrdersAsync()
    {
        _trackAllOrders = true;
        _trackedUserId = null;
        _trackedSellerUserId = null;

        try
        {
            var apiOrders = await _http.GetFromJsonAsync<List<ApiOrderResponse>>("api/orders");
            if (apiOrders is null)
            {
                return "The server returned no order data.";
            }

            _orders.Clear();
            foreach (var o in apiOrders)
            {
                _orders.Add(MapFromApi(o));
            }
            OnChange?.Invoke();
            return null;
        }
        catch (Exception ex)
        {
            return $"Could not load orders: {ex.Message}";
        }
    }

    public async Task<string?> LoadSellerOrdersAsync(int sellerUserId)
    {
        _trackAllOrders = false;
        _trackedUserId = null;
        _trackedSellerUserId = sellerUserId;

        try
        {
            var response = await _http.GetAsync($"api/orders/seller/{sellerUserId}");
            if (!response.IsSuccessStatusCode)
            {
                return $"Could not load seller orders (HTTP {(int)response.StatusCode}).";
            }

            var apiOrders = await response.Content.ReadFromJsonAsync<List<ApiOrderResponse>>() ?? new List<ApiOrderResponse>();

            _orders.Clear();
            foreach (var apiOrder in apiOrders)
            {
                _orders.Add(MapFromApi(apiOrder));
            }

            OnChange?.Invoke();
            return null;
        }
        catch (Exception ex)
        {
            return $"Could not connect to server: {ex.Message}";
        }
    }

    public async Task<(bool Success, string Message)> UpdateOrderStatusAsync(string orderId, string newStatus)
    {
        int numericId = 0;

        if (!int.TryParse(orderId, out numericId))
        {
            var lastSegment = orderId.Split('-').LastOrDefault();
            if (!int.TryParse(lastSegment, out numericId))
            {
                return (false, $"Could not read order number from '{orderId}'.");
            }
        }

        try
        {
            var response = await _http.PutAsJsonAsync($"api/orders/{numericId}/status", new { Status = newStatus });
            if (!response.IsSuccessStatusCode)
            {
                var err = await response.Content.ReadAsStringAsync();
                return (false, string.IsNullOrWhiteSpace(err) ? $"Server error ({(int)response.StatusCode})." : err);
            }

            var localOrder = _orders.FirstOrDefault(o => o.Id == orderId);
            if (localOrder is not null)
            {
                localOrder.Status = newStatus switch
                {
                    "Accepted" => OrderStatus.Accepted,
                    "Preparing" => OrderStatus.Preparing,
                    "Out for Delivery" => OrderStatus.OutForDelivery,
                    "Delivered" => OrderStatus.Delivered,
                    "Cancelled" => OrderStatus.Cancelled,
                    _ => OrderStatus.Pending
                };
                OnChange?.Invoke();
            }

            return (true, $"Order #{orderId} updated to {newStatus}.");
        }
        catch (Exception ex)
        {
            return (false, $"Connection error: {ex.Message}");
        }
    }

    public async Task<string?> LoadUserOrdersAsync(int userId)
    {
        _trackAllOrders = false;
        _trackedUserId = userId;

        try
        {
            var apiOrders = await _http.GetFromJsonAsync<List<ApiOrderResponse>>($"api/orders/user/{userId}");
            if (apiOrders is null)
            {
                return "The server returned no order data.";
            }

            _orders.Clear();
            foreach (var o in apiOrders)
            {
                _orders.Add(MapFromApi(o));
            }
            OnChange?.Invoke();
            return null;
        }
        catch (Exception ex)
        {
            return $"Could not load orders: {ex.Message}";
        }
    }
    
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
            CustomerName = FirstAvailable(o.CustomerName, o.Name),
            Email = FirstAvailable(o.CustomerEmail, o.Email),
            Phone = FirstAvailable(o.CustomerPhone, o.Phone),
            DeliveryMethod = FirstAvailable(o.DeliveryMethod, o.DeliveryOption),
            Address = FirstAvailable(o.DeliveryAddress, o.Address),
            Municipality = FirstAvailable(o.Municipality, o.MunicipalityName),
            Notes = FirstAvailable(o.DeliveryNotes, o.Notes),
            PaymentMethod = o.PaymentMethod ?? "",
            Subtotal = o.Subtotal,
            DeliveryFee = o.DeliveryFee,
            Total = o.TotalAmount,
            CreatedAt = o.CreatedAt.ToLocalTime(),
            Status = o.OrderStatus switch
            {
                "Accepted" => OrderStatus.Accepted,
                "Preparing" => OrderStatus.Preparing,
                "Out for Delivery" or "Shipped" => OrderStatus.OutForDelivery,
                "Delivered" or "Completed" => OrderStatus.Delivered,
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

    public void Dispose()
    {
        _refreshCts?.Cancel();
        _refreshCts?.Dispose();
    }

    private static string FirstAvailable(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? "";

    private static void PreserveExistingDetails(Order refreshed, Order previous)
    {
        refreshed.CustomerName = FirstAvailable(refreshed.CustomerName, previous.CustomerName);
        refreshed.Email = FirstAvailable(refreshed.Email, previous.Email);
        refreshed.Phone = FirstAvailable(refreshed.Phone, previous.Phone);
        refreshed.DeliveryMethod = FirstAvailable(refreshed.DeliveryMethod, previous.DeliveryMethod);
        refreshed.Address = FirstAvailable(refreshed.Address, previous.Address);
        refreshed.Municipality = FirstAvailable(refreshed.Municipality, previous.Municipality);
        refreshed.Notes = FirstAvailable(refreshed.Notes, previous.Notes);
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
        public string? Name { get; set; }
        public string? CustomerEmail { get; set; }
        public string? Email { get; set; }
        public string? CustomerPhone { get; set; }
        public string? Phone { get; set; }
        public string? DeliveryMethod { get; set; }
        public string? DeliveryOption { get; set; }
        public string? DeliveryAddress { get; set; }
        public string? Address { get; set; }
        public string? Municipality { get; set; }
        public string? MunicipalityName { get; set; }
        public string? DeliveryNotes { get; set; }
        public string? Notes { get; set; }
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
