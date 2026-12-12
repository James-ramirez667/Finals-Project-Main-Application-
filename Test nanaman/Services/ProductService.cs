using System.Net.Http.Json;

namespace Main_Application.Services;

public class Product
{
    public int Id { get; set; }
    public int SellerUserId { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public decimal Price { get; set; }
    public string Unit { get; set; } = "";
    private string _emoji = "🌱";
    public string Emoji
    {
        get => string.IsNullOrWhiteSpace(_emoji) || _emoji == "🌱"
            ? GetCategoryEmoji(Category)
            : _emoji;
        set => _emoji = value;
    }

    private static string GetCategoryEmoji(string? category) => category switch
    {
        "Vegetables" => "🥬",
        "Fruits" => "🥭",
        "Rice & Grains" => "🌾",
        "Local Goods" => "🍯",
        _ => "🌱"
    };
    public byte[]? Picture { get; set; }
    public string Color { get; set; } = "";
    public string Description { get; set; } = "";
    public string Seller { get; set; } = "";
    public string Location { get; set; } = "";
    public int Stock { get; set; }
    public bool Featured { get; set; }
    public string FeaturedRequestStatus { get; set; } = "None";
}

public class ProductService : IDisposable
{
    private readonly HttpClient _http;
    private List<Product> _products = new();
    private List<Product> _sellerProducts = new();
    private int? _loadedSellerUserId;
    private CancellationTokenSource? _refreshCts;
    public string? LoadError { get; private set; }
    public event Action? OnChange;

    public ProductService(IHttpClientFactory httpClientFactory)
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
                    await LoadProductsAsync();

                    if (_loadedSellerUserId is int sellerId)
                    {
                        await LoadSellerProductsAsync(sellerId);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // App closes
            }
        }, token);
    }

    public IReadOnlyList<Product> All => _products;

    public IReadOnlyList<Product> SellerProducts => _sellerProducts;

    public Product? Get(int id) => _products.FirstOrDefault(p => p.Id == id);

    public IEnumerable<Product> Related(Product product, int take = 4) =>
        _products
            .Where(p => p.Category == product.Category && p.Id != product.Id)
            .OrderByDescending(p => p.Featured)
            .Take(take);

    public async Task LoadProductsAsync()
    {
        try
        {
            LoadError = null;
            var result = await _http.GetFromJsonAsync<List<Product>>("api/products");
            _products = result ?? new List<Product>();
            OnChange?.Invoke();
        }
        catch (Exception ex)
        {
            LoadError = $"Could not load products: {ex.Message}";
            OnChange?.Invoke();
        }
    }

    public async Task LoadSellerProductsAsync(int sellerUserId)
    {
        if (_loadedSellerUserId != sellerUserId)
        {
            _sellerProducts = new List<Product>();
            _loadedSellerUserId = sellerUserId;
        }

        try
        {
            LoadError = null;
            var result = await _http.GetFromJsonAsync<List<Product>>($"api/products/seller/{sellerUserId}");
            _sellerProducts = result ?? new List<Product>();
            OnChange?.Invoke();
        }
        catch (Exception ex)
        {
            LoadError = $"Could not load your products: {ex.Message}";
            OnChange?.Invoke();
        }
    }

    public async Task AddProductAsync(Product newProduct)
    {
        try
        {
            LoadError = null;

            var json = System.Text.Json.JsonSerializer.Serialize(newProduct);
            using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
            var response = await _http.PostAsync("api/products", content);

            if (!response.IsSuccessStatusCode)
            {
                LoadError = await response.Content.ReadAsStringAsync();
                return;
            }
            await LoadSellerProductsAsync(newProduct.SellerUserId);
            await LoadProductsAsync();
        }
        catch (Exception ex)
        {
            LoadError = $"Could not add product: {ex.InnerException?.Message ?? ex.Message}";
        }
    }


    public async Task<(bool Success, string Message)> AddProductStockAsync(int productId, int sellerUserId, int quantityToAdd)
    {
        if (quantityToAdd <= 0)
        {
            return (false, "Enter a stock amount greater than 0.");
        }

        try
        {
            var response = await _http.PutAsJsonAsync($"api/products/{productId}/stock", new
            {
                SellerUserId = sellerUserId,
                QuantityToAdd = quantityToAdd
            });

            if (!response.IsSuccessStatusCode)
            {
                var err = await response.Content.ReadAsStringAsync();
                return (false, string.IsNullOrWhiteSpace(err)
                    ? $"Could not add stock (HTTP {(int)response.StatusCode} {response.ReasonPhrase})."
                    : err);
            }

            var sellerItem = SellerProducts.FirstOrDefault(p => p.Id == productId);
            if (sellerItem is not null)
            {
                sellerItem.Stock += quantityToAdd;
            }

            var publicItem = All.FirstOrDefault(p => p.Id == productId);
            if (publicItem is not null)
            {
                publicItem.Stock += quantityToAdd;
            }

            OnChange?.Invoke();
            return (true, $"Added +{quantityToAdd} stock.");
        }
        catch (Exception ex)
        {
            return (false, $"Connection error: {ex.Message}");
        }
    }


    public async Task ArchiveProductAsync(int id, int sellerUserId)
    {
        try
        {
            LoadError = null;
            var response = await _http.DeleteAsync($"api/products/{id}?sellerUserId={sellerUserId}");
            if (!response.IsSuccessStatusCode)
            {
                LoadError = await response.Content.ReadAsStringAsync();
                return;
            }
            await LoadSellerProductsAsync(sellerUserId);
            await LoadProductsAsync();
        }
        catch (Exception ex)
        {
            LoadError = $"Could not archive product: {ex.Message}";
        }
    }

    public async Task RequestFeaturedAsync(int id, int sellerUserId)
    {
        try
        {
            LoadError = null;
            var response = await _http.PostAsync($"api/products/{id}/request-featured?sellerUserId={sellerUserId}", null);
            if (!response.IsSuccessStatusCode)
            {
                LoadError = await response.Content.ReadAsStringAsync();
                return;
            }
            await LoadSellerProductsAsync(sellerUserId);
            await LoadProductsAsync();
        }
        catch (Exception ex)
        {
            LoadError = $"Could not submit featured request: {ex.Message}";
        }
    }

    public void Dispose()
    {
        _refreshCts?.Cancel();
        _refreshCts?.Dispose();
    }
}