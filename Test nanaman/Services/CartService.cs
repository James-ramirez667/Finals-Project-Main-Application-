namespace Fairtax.Services;   // change to match your project's root namespace

public class CartLine
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Emoji { get; set; } = "";
    public decimal Price { get; set; }
    public string Unit { get; set; } = "";
    public int Quantity { get; set; }
}

/// <summary>
/// Shared cart. Register as Scoped so Marketplace and Checkout see the same cart.
/// </summary>
public class CartService
{
    private readonly Dictionary<int, CartLine> _items = new();

    /// <summary>Raised whenever the cart changes.</summary>
    public event Action? OnChange;

    public IReadOnlyList<CartLine> Items => _items.Values.ToList();

    public int Count => _items.Values.Sum(i => i.Quantity);

    public decimal Subtotal => _items.Values.Sum(i => i.Price * i.Quantity);

    public void Add(int id, string name, string emoji, decimal price, string unit, int quantity)
    {
        if (quantity < 1) quantity = 1;

        if (_items.TryGetValue(id, out var existing))
        {
            existing.Quantity += quantity;
        }
        else
        {
            _items[id] = new CartLine
            {
                Id = id,
                Name = name,
                Emoji = emoji,
                Price = price,
                Unit = unit,
                Quantity = quantity
            };
        }

        OnChange?.Invoke();
    }

    public void Remove(int id)
    {
        if (_items.Remove(id))
        {
            OnChange?.Invoke();
        }
    }

    public void Clear()
    {
        _items.Clear();
        OnChange?.Invoke();
    }
}