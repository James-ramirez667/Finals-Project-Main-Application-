namespace Fairtax.Services;   // keep the same namespace as CartService

public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public decimal Price { get; set; }
    public string Unit { get; set; } = "";
    public string Emoji { get; set; } = "";
    public string Color { get; set; } = "";
    public string Description { get; set; } = "";
    public string Seller { get; set; } = "";
    public string Location { get; set; } = "";
    public int Stock { get; set; }
    public bool Featured { get; set; }
}

/// <summary>
/// Single source of the product catalog, shared by Marketplace and Product Details.
/// Later you can replace the list with a database (SQLite) without touching the pages.
/// </summary>
public class ProductService
{
    private readonly List<Product> _products = new()
    {
        // VEGETABLES
        new() { Id=1, Name="Eggplant", Category="Vegetables", Price=65, Unit="kg", Emoji="🍆", Color="purple", Description="Fresh talong for everyday Filipino dishes.", Seller="Sample Aklan Farm", Location="Kalibo", Stock=35, Featured=true },
        new() { Id=2, Name="Ampalaya", Category="Vegetables", Price=80, Unit="kg", Emoji="🥒", Color="green", Description="Fresh bitter gourd, perfect for pinakbet.", Seller="Sample Local Grower", Location="Banga", Stock=20 },
        new() { Id=3, Name="Okra", Category="Vegetables", Price=70, Unit="kg", Emoji="🥬", Color="sage", Description="Tender okra for soups and vegetable dishes.", Seller="Sample Aklan Farm", Location="Numancia", Stock=25 },
        new() { Id=4, Name="Sitaw", Category="Vegetables", Price=75, Unit="kg", Emoji="🌿", Color="green", Description="Fresh yardlong beans for local recipes.", Seller="Sample Local Grower", Location="Lezo", Stock=30 },
        new() { Id=5, Name="Kalabasa", Category="Vegetables", Price=55, Unit="kg", Emoji="🎃", Color="orange", Description="Sweet squash for ginataan and other dishes.", Seller="Sample Aklan Farm", Location="Malinao", Stock=40, Featured=true },
        new() { Id=6, Name="Pechay", Category="Vegetables", Price=65, Unit="kg", Emoji="🥬", Color="sage", Description="Fresh leafy greens for soups and stir-fries.", Seller="Sample Local Grower", Location="Kalibo", Stock=18 },
        new() { Id=7, Name="Kangkong", Category="Vegetables", Price=45, Unit="bundle", Emoji="🌱", Color="green", Description="Fresh water spinach for adobong kangkong.", Seller="Sample Aklan Farm", Location="New Washington", Stock=25 },
        new() { Id=8, Name="Kamatis", Category="Vegetables", Price=90, Unit="kg", Emoji="🍅", Color="red", Description="Ripe tomatoes for sauces and fresh dishes.", Seller="Sample Local Grower", Location="Kalibo", Stock=28, Featured=true },
        new() { Id=9, Name="Repolyo", Category="Vegetables", Price=85, Unit="kg", Emoji="🥬", Color="sage", Description="Crisp cabbage for chopsuey and other meals.", Seller="Sample Aklan Farm", Location="Ibajay", Stock=22 },
        new() { Id=10, Name="Carrots", Category="Vegetables", Price=110, Unit="kg", Emoji="🥕", Color="orange", Description="Crunchy carrots for soups and mixed vegetables.", Seller="Sample Local Grower", Location="Kalibo", Stock=15 },
        new() { Id=11, Name="Sayote", Category="Vegetables", Price=50, Unit="kg", Emoji="🥑", Color="green", Description="Fresh chayote for tinola and vegetable dishes.", Seller="Sample Aklan Farm", Location="Banga", Stock=30 },
        new() { Id=12, Name="Pipino", Category="Vegetables", Price=60, Unit="kg", Emoji="🥒", Color="sage", Description="Fresh cucumber for salads and side dishes.", Seller="Sample Local Grower", Location="Numancia", Stock=20 },
        new() { Id=13, Name="Sibuyas", Category="Vegetables", Price=120, Unit="kg", Emoji="🧅", Color="orange", Description="Red onions for everyday cooking.", Seller="Sample Aklan Farm", Location="Kalibo", Stock=30 },
        new() { Id=14, Name="Bawang", Category="Vegetables", Price=160, Unit="kg", Emoji="🧄", Color="cream", Description="Garlic for your favorite Filipino recipes.", Seller="Sample Local Grower", Location="Banga", Stock=18 },
        new() { Id=15, Name="Luya", Category="Vegetables", Price=100, Unit="kg", Emoji="🫚", Color="orange", Description="Fresh ginger for tinola, soups, and cooking.", Seller="Sample Aklan Farm", Location="Lezo", Stock=15 },
        new() { Id=16, Name="Siling Haba", Category="Vegetables", Price=90, Unit="kg", Emoji="🌶️", Color="red", Description="Green chili peppers for local dishes.", Seller="Sample Local Grower", Location="Kalibo", Stock=12 },
        new() { Id=17, Name="Labanos", Category="Vegetables", Price=65, Unit="kg", Emoji="🥕", Color="cream", Description="Fresh white radish for soups and salads.", Seller="Sample Aklan Farm", Location="Makato", Stock=20 },
        new() { Id=18, Name="Gabi", Category="Vegetables", Price=70, Unit="kg", Emoji="🥔", Color="sage", Description="Taro root for laing and traditional dishes.", Seller="Sample Local Grower", Location="Batan", Stock=22 },

        // FRUITS
        new() { Id=19, Name="Saging", Category="Fruits", Price=65, Unit="kg", Emoji="🍌", Color="yellow", Description="Fresh local bananas for snacks and desserts.", Seller="Sample Aklan Farm", Location="Kalibo", Stock=40, Featured=true },
        new() { Id=20, Name="Papaya", Category="Fruits", Price=55, Unit="kg", Emoji="🍈", Color="orange", Description="Ripe papaya, naturally sweet and refreshing.", Seller="Sample Local Grower", Location="Banga", Stock=25 },
        new() { Id=21, Name="Mangga", Category="Fruits", Price=100, Unit="kg", Emoji="🥭", Color="yellow", Description="Sweet mangoes for snacks and desserts.", Seller="Sample Aklan Farm", Location="New Washington", Stock=20, Featured=true },
        new() { Id=22, Name="Pinya", Category="Fruits", Price=75, Unit="piece", Emoji="🍍", Color="yellow", Description="Fresh pineapple with a sweet tropical taste.", Seller="Sample Local Grower", Location="Ibajay", Stock=15 },
        new() { Id=23, Name="Pakwan", Category="Fruits", Price=45, Unit="kg", Emoji="🍉", Color="red", Description="Refreshing watermelon for sunny days.", Seller="Sample Aklan Farm", Location="Numancia", Stock=30 },
        new() { Id=24, Name="Buko", Category="Fruits", Price=40, Unit="piece", Emoji="🥥", Color="cream", Description="Young coconut for fresh buko juice.", Seller="Sample Local Grower", Location="Malay", Stock=25 },

        // RICE AND GRAINS
        new() { Id=25, Name="Well-Milled Rice", Category="Rice & Grains", Price=55, Unit="kg", Emoji="🍚", Color="cream", Description="Everyday rice for your family's meals.", Seller="Sample Rice Producer", Location="Kalibo", Stock=100, Featured=true },
        new() { Id=31, Name="Dinorado Rice", Category="Rice & Grains", Price=68, Unit="kg", Emoji="🍚", Color="cream", Description="Long-grain, aromatic rice that cooks soft and fluffy.", Seller="Sample Rice Producer", Location="Banga", Stock=80, Featured=true },
        new() { Id=32, Name="Jasmine Rice", Category="Rice & Grains", Price=62, Unit="kg", Emoji="🍚", Color="sage", Description="Fragrant rice with a soft, slightly sticky texture.", Seller="Sample Rice Producer", Location="Kalibo", Stock=90, Featured=true },
        new() { Id=33, Name="Sinandomeng Rice", Category="Rice & Grains", Price=58, Unit="kg", Emoji="🍚", Color="cream", Description="Popular fragrant rice that stays tender even when cold.", Seller="Sample Rice Producer", Location="Numancia", Stock=70 },
        new() { Id=34, Name="Milagrosa Rice", Category="Rice & Grains", Price=66, Unit="kg", Emoji="🍚", Color="yellow", Description="Premium fragrant rice with a slightly sweet aroma.", Seller="Sample Rice Producer", Location="Makato", Stock=50 },
        new() { Id=35, Name="Malagkit (Sticky Rice)", Category="Rice & Grains", Price=85, Unit="kg", Emoji="🌾", Color="yellow", Description="Glutinous rice for biko, suman, and other kakanin.", Seller="Sample Rice Producer", Location="Ibajay", Stock=40, Featured=true },
        new() { Id=26, Name="Brown Rice", Category="Rice & Grains", Price=70, Unit="kg", Emoji="🌾", Color="orange", Description="Unpolished rice with a hearty texture.", Seller="Sample Rice Producer", Location="Banga", Stock=60 },
        new() { Id=36, Name="Red Rice", Category="Rice & Grains", Price=95, Unit="kg", Emoji="🌾", Color="red", Description="Whole-grain heirloom-style rice with a nutty flavor.", Seller="Sample Rice Producer", Location="Malinao", Stock=30 },
        new() { Id=37, Name="Black Rice (Pirurutong)", Category="Rice & Grains", Price=120, Unit="kg", Emoji="🌾", Color="purple", Description="Dark purple rice often used in native desserts.", Seller="Sample Rice Producer", Location="Lezo", Stock=25 },
        new() { Id=38, Name="Rice Sack (25 kg)", Category="Rice & Grains", Price=1500, Unit="sack", Emoji="🛍️", Color="cream", Description="Well-milled rice in bulk for families and small eateries.", Seller="Sample Rice Producer", Location="Kalibo", Stock=15 },
        new() { Id=27, Name="Mais", Category="Rice & Grains", Price=50, Unit="kg", Emoji="🌽", Color="yellow", Description="Fresh corn for snacks and home cooking.", Seller="Sample Local Grower", Location="Lezo", Stock=35 },

        // LOCAL GOODS
        new() { Id=28, Name="Fresh Eggs", Category="Local Goods", Price=10, Unit="piece", Emoji="🥚", Color="cream", Description="Farm eggs for everyday meals.", Seller="Sample Local Producer", Location="Kalibo", Stock=120 },
        new() { Id=29, Name="Coconut Oil", Category="Local Goods", Price=150, Unit="bottle", Emoji="🫙", Color="yellow", Description="Locally inspired coconut-based cooking product.", Seller="Sample Local Producer", Location="Malay", Stock=20 },
        new() { Id=30, Name="Fresh Peanuts", Category="Local Goods", Price=95, Unit="kg", Emoji="🥜", Color="orange", Description="Peanuts for snacks and cooking.", Seller="Sample Local Producer", Location="Batan", Stock=25 }
    };

    public IReadOnlyList<Product> All => _products;

    public Product? Get(int id) => _products.FirstOrDefault(p => p.Id == id);

    public IEnumerable<Product> Related(Product product, int take = 4) =>
        _products
            .Where(p => p.Category == product.Category && p.Id != product.Id)
            .OrderByDescending(p => p.Featured)
            .Take(take);
}