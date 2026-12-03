namespace Fairtax.Services;

public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public decimal Price { get; set; }
    public string Unit { get; set; } = "";
    public string Emoji { get; set; } = "🌱";
    public byte[]? Picture { get; set; }
    public string Color { get; set; } = "";
    public string Description { get; set; } = "";
    public string Seller { get; set; } = "";
    public string Location { get; set; } = "";
    public int Stock { get; set; }
    public bool Featured { get; set; }
    public string FeaturedRequestStatus { get; set; } = "None";
}



public class ProductService
{
    private readonly HttpClient _http;
    private List<Product> _products = new();
    public string? LoadError { get; private set; }

    public ProductService(IHttpClientFactory httpClientFactory)
    {
        _http = httpClientFactory.CreateClient("FarmApi");
    }

    public async Task LoadProductsAsync()
    {
        try
        {
            LoadError = null;
            var result = await _http.GetFromJsonAsync<List<Product>>("api/products");
            _products = result ?? new List<Product>();
        }
        catch (Exception ex)
        {
            _products = new List<Product>();
            LoadError = $"Could not load products: {ex.Message}";
        }
    }

    public async Task AddProductAsync(Product newProduct)
    {
        try
        {
            LoadError = null;
            var response = await _http.PostAsJsonAsync("api/products", newProduct);
            if (!response.IsSuccessStatusCode)
            {
                LoadError = await response.Content.ReadAsStringAsync();
                return;
            }
            await LoadProductsAsync();
        }
        catch (Exception ex)
        {
            LoadError = $"Could not add product: {ex.Message}";
        }
    }

    public async Task ArchiveProductAsync(int id)
    {
        try
        {
            LoadError = null;
            var response = await _http.DeleteAsync($"api/products/{id}");
            if (!response.IsSuccessStatusCode)
            {
                LoadError = await response.Content.ReadAsStringAsync();
                return;
            }
            await LoadProductsAsync();
        }
        catch (Exception ex)
        {
            LoadError = $"Could not archive product: {ex.Message}";
        }
    }

    public async Task RequestFeaturedAsync(int id)
    {
        try
        {
            LoadError = null;
            var response = await _http.PostAsync($"api/products/{id}/request-featured", null);
            if (!response.IsSuccessStatusCode)
            {
                LoadError = await response.Content.ReadAsStringAsync();
                return;
            }
            await LoadProductsAsync();
        }
        catch (Exception ex)
        {
            LoadError = $"Could not submit featured request: {ex.Message}";
        }
    }

    public IReadOnlyList<Product> All => _products;

    public Product? Get(int id) => _products.FirstOrDefault(p => p.Id == id);

    public IEnumerable<Product> Related(Product product, int take = 4) =>
        _products
            .Where(p => p.Category == product.Category && p.Id != product.Id)
            .OrderByDescending(p => p.Featured)
            .Take(take);
}
