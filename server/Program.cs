using System.Collections.Concurrent;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy.AllowAnyHeader().AllowAnyMethod().AllowAnyOrigin()));
var app = builder.Build();
app.UseCors();

var inventoryLock = new object();
var processedWebhookIds = new ConcurrentDictionary<string, bool>();
var carts = new ConcurrentDictionary<string, Cart>();
var orders = new List<Order>();
var products = new List<Product>
{
    new("p-shirt", "Oxford Shirt", "Crisp daily shirt with size and color variants.", new[]
    {
        new Variant("v-shirt-blue-m", "Blue / M", 6400, 12),
        new Variant("v-shirt-blue-l", "Blue / L", 6400, 8),
        new Variant("v-shirt-white-m", "White / M", 6200, 10)
    }),
    new("p-bag", "Commuter Tote", "Structured cotton canvas tote.", new[]
    {
        new Variant("v-bag-olive", "Olive", 8800, 5),
        new Variant("v-bag-black", "Black", 8800, 3)
    })
};

app.MapGet("/api/products", () => Results.Ok(products));

app.MapGet("/api/carts/{cartId}", (string cartId) => Results.Ok(GetCart(cartId)));

app.MapPost("/api/carts/{cartId}/items", (string cartId, AddCartItemRequest request) =>
{
    var variant = products.SelectMany(product => product.Variants).FirstOrDefault(item => item.Id == request.VariantId);
    if (variant is null) return Results.NotFound();
    if (request.Quantity < 1) return Results.BadRequest("Quantity must be positive.");

    var cart = GetCart(cartId);
    var existing = cart.Items.FirstOrDefault(item => item.VariantId == request.VariantId);
    if (existing is null)
    {
        cart.Items.Add(new CartItem(request.VariantId, request.Quantity));
    }
    else
    {
        existing.Quantity += request.Quantity;
    }

    return Results.Ok(cart);
});

app.MapPost("/api/carts/merge", (MergeCartRequest request) =>
{
    var guest = GetCart(request.GuestCartId);
    var user = GetCart(request.UserCartId);
    foreach (var item in guest.Items)
    {
        var existing = user.Items.FirstOrDefault(row => row.VariantId == item.VariantId);
        if (existing is null) user.Items.Add(new CartItem(item.VariantId, item.Quantity));
        else existing.Quantity += item.Quantity;
    }

    guest.Items.Clear();
    return Results.Ok(user);
});

app.MapPost("/api/checkout", (CheckoutRequest request) =>
{
    var cart = GetCart(request.CartId);
    if (cart.Items.Count == 0) return Results.BadRequest("Cart is empty.");

    lock (inventoryLock)
    {
        foreach (var item in cart.Items)
        {
            var variant = products.SelectMany(product => product.Variants).First(row => row.Id == item.VariantId);
            if (variant.Inventory < item.Quantity) return Results.Conflict($"Insufficient inventory for {variant.Name}.");
        }

        foreach (var item in cart.Items)
        {
            var variant = products.SelectMany(product => product.Variants).First(row => row.Id == item.VariantId);
            variant.Inventory -= item.Quantity;
        }

        var totalCents = cart.Items.Sum(item =>
        {
            var variant = products.SelectMany(product => product.Variants).First(row => row.Id == item.VariantId);
            return variant.PriceCents * item.Quantity;
        });
        var order = new Order($"ord-{orders.Count + 1:0000}", request.UserId, cart.Items.Select(item => new OrderLine(item.VariantId, item.Quantity)).ToArray(), totalCents, OrderStatus.PendingPayment, DateTimeOffset.UtcNow);
        orders.Add(order);
        cart.Items.Clear();

        return Results.Ok(new CheckoutResult(order.Id, $"https://stripe.test/checkout/{order.Id}", totalCents));
    }
});

app.MapPost("/api/webhooks/stripe", (StripeWebhook request) =>
{
    if (!processedWebhookIds.TryAdd(request.EventId, true))
    {
        return Results.Ok(new { duplicate = true });
    }

    var order = orders.FirstOrDefault(item => item.Id == request.OrderId);
    if (order is null) return Results.NotFound();
    order.Status = request.Type == "checkout.session.completed" ? OrderStatus.Paid : order.Status;
    return Results.Ok(order);
});

app.MapGet("/api/users/{userId}/orders", (string userId) => Results.Ok(orders.Where(order => order.UserId == userId)));

app.Run();

Cart GetCart(string id) => carts.GetOrAdd(id, key => new Cart(key, new List<CartItem>()));

record Product(string Id, string Name, string Description, Variant[] Variants);
class Variant(string id, string name, int priceCents, int inventory)
{
    public string Id { get; } = id;
    public string Name { get; } = name;
    public int PriceCents { get; } = priceCents;
    public int Inventory { get; set; } = inventory;
}
record Cart(string Id, List<CartItem> Items);
class CartItem(string variantId, int quantity)
{
    public string VariantId { get; } = variantId;
    public int Quantity { get; set; } = quantity;
}
class Order(string id, string userId, OrderLine[] lines, int totalCents, OrderStatus status, DateTimeOffset createdAt)
{
    public string Id { get; } = id;
    public string UserId { get; } = userId;
    public OrderLine[] Lines { get; } = lines;
    public int TotalCents { get; } = totalCents;
    public OrderStatus Status { get; set; } = status;
    public DateTimeOffset CreatedAt { get; } = createdAt;
}
record OrderLine(string VariantId, int Quantity);
record AddCartItemRequest(string VariantId, int Quantity);
record MergeCartRequest(string GuestCartId, string UserCartId);
record CheckoutRequest(string CartId, string UserId, string IdempotencyKey);
record CheckoutResult(string OrderId, string PaymentUrl, int TotalCents);
record StripeWebhook(string EventId, string Type, string OrderId);
enum OrderStatus { PendingPayment, Paid, Fulfilled, Cancelled }
