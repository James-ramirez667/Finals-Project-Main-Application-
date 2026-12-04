namespace Main_Application.Services;

public class CartLine
{
    public int ProductId { get; set; }
    public int Id
    {
        get => ProductId;
        set => ProductId = value;
    }

    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public string Unit { get; set; } = "";
    public string Emoji { get; set; } = "🌱";
    public byte[]? Picture { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal => Price * Quantity;
}

public class CartService
{
    private readonly Dictionary<int, CartLine> _items = new();

    public event Action? OnChange;

    public IReadOnlyList<CartLine> Items => _items.Values.ToList();

    public int Count => _items.Values.Sum(i => i.Quantity);

    public decimal Subtotal => _items.Values.Sum(i => i.Price * i.Quantity);

    public void Add(int id, string name, string emoji, byte[]? picture, decimal price, string unit, int quantity = 1)
    {
        if (quantity < 1) quantity = 1;

        if (_items.TryGetValue(id, out var existing))
        {
            existing.Quantity += quantity;
            if (picture is { Length: > 0 })
            {
                existing.Picture = picture;
            }
        }
        else
        {
            _items[id] = new CartLine
            {
                ProductId = id,
                Name = name,
                Emoji = emoji,
                Picture = picture,
                Price = price,
                Unit = unit,
                Quantity = quantity
            };
        }

        OnChange?.Invoke();
    }

    public void UpdateQuantity(int id, int change)
    {
        if (!_items.TryGetValue(id, out var item)) return;

        item.Quantity += change;

        if (item.Quantity <= 0)
        {
            _items.Remove(id);
        }

        OnChange?.Invoke();
    }

    public void Clear()
    {
        _items.Clear();
        OnChange?.Invoke();
    }
}
