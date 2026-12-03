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
}


public class ProductService
{
    private readonly HttpClient _http;
    private List<Product> _products = new();

    public ProductService(IHttpClientFactory httpClientFactory)
    {
        _http = httpClientFactory.CreateClient("FarmApi");
    }

    public string? LoadError { get; private set; }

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

    public IReadOnlyList<Product> All => _products;

    public Product? Get(int id) => _products.FirstOrDefault(p => p.Id == id);

    public IEnumerable<Product> Related(Product product, int take = 4) =>
        _products
            .Where(p => p.Category == product.Category && p.Id != product.Id)
            .OrderByDescending(p => p.Featured)
            .Take(take);
}