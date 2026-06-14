// ================================================================
//  OrderController.cs  —  ToXic shop
// ================================================================

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shop.Data;
using Shop.Data.Models;
using System.Security.Claims;
using System.Text.Json;

namespace Shop.Controllers;

public class OrderController : Controller
{
    private readonly eComerceDbContext _db;

    public OrderController(eComerceDbContext db)
    {
        _db = db;
    }

    private int? CurrentUserId =>
        User.Identity?.IsAuthenticated == true
            ? int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!)
            : null;

    // ── GET /Order/Checkout ──────────────────────────────────────
    public async Task<IActionResult> Checkout()
    {
        // Дані поточного користувача якщо залогінений
        if (CurrentUserId.HasValue)
        {
            var user = await _db.Users
                .FirstOrDefaultAsync(u => u.UserID == CurrentUserId.Value);

            if (user != null)
            {
                ViewBag.FirstName = user.FirstName;
                ViewBag.LastName = user.LastName;
                ViewBag.Phone = user.PhoneNumber;
                ViewBag.Email = user.Email;
            }
        }

        return View();
    }

    // ── POST /Order/PlaceOrder ───────────────────────────────────
    [HttpPost]
    public async Task<IActionResult> PlaceOrder([FromBody] PlaceOrderRequest req)
    {
        if (req == null || !req.Items.Any())
            return Json(new { success = false, error = "Кошик порожній" });

        // Валідація
        if (string.IsNullOrWhiteSpace(req.FirstName))
            return Json(new { success = false, error = "Вкажіть ім'я" });
        if (string.IsNullOrWhiteSpace(req.Phone))
            return Json(new { success = false, error = "Вкажіть телефон" });
        if (string.IsNullOrWhiteSpace(req.DeliveryCity))
            return Json(new { success = false, error = "Вкажіть місто" });
        if (string.IsNullOrWhiteSpace(req.DeliveryAddress))
            return Json(new { success = false, error = "Вкажіть адресу доставки" });

        // Завантажуємо варіанти з БД
        var variantIds = req.Items.Select(i => i.VariantID).ToList();
        var variants = await _db.ProductVariants
            .Include(v => v.Product)
            .Include(v => v.ProductImages)
            .Include(v => v.VariantAttributeValues)
                .ThenInclude(vav => vav.Attribute)
            .Include(v => v.VariantAttributeValues)
                .ThenInclude(vav => vav.Option)
            .Where(v => variantIds.Contains(v.VariantID))
            .ToListAsync();

        if (!variants.Any())
            return Json(new { success = false, error = "Товари не знайдено" });

        // Генеруємо номер замовлення
        var orderNumber = await GenerateOrderNumber();

        // Створюємо замовлення
        var order = new Order
        {
            UserID = CurrentUserId,
            OrderNumber = orderNumber,
            Status = "new",
            FirstName = req.FirstName.Trim(),
            LastName = req.LastName?.Trim() ?? "",
            MiddleName = req.MiddleName?.Trim(),
            Phone = req.Phone.Trim(),
            Email = req.Email?.Trim(),
            DeliveryType = req.DeliveryType,
            DeliveryMethod = req.DeliveryMethod,
            DeliveryCity = req.DeliveryCity.Trim(),
            DeliveryAddress = req.DeliveryAddress.Trim(),
            PaymentMethod = req.PaymentMethod,
            Comment = req.Comment?.Trim(),
            NoCall = req.NoCall,
            CreatedAt = DateTime.Now
        };

        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        // Додаємо позиції
        decimal itemsTotal = 0;
        var now = DateTime.Now;

        foreach (var item in req.Items)
        {
            var v = variants.FirstOrDefault(x => x.VariantID == item.VariantID);
            if (v == null) continue;

            var discountPrice = await GetActiveDiscountPrice(v.VariantID, v.Price);
            var unitPrice = v.Price;
            var effectivePrice = discountPrice ?? unitPrice;
            var lineTotal = effectivePrice * item.Qty;
            itemsTotal += lineTotal;

            var image = v.ProductImages
                .OrderByDescending(i => i.IsPrimary == true)
                .Select(i => "/photos/" + i.ImageURL)
                .FirstOrDefault();

            var attrsDesc = string.Join(" · ", v.VariantAttributeValues
                .OrderBy(vav => vav.Attribute.SortOrder)
                .Select(vav => vav.Option.Value));

            _db.OrderItems.Add(new OrderItem
            {
                OrderID = order.OrderID,
                VariantID = v.VariantID,
                ProductName = v.Product.Name,
                SKU = v.SKU,
                ImageUrl = image,
                AttributesDesc = attrsDesc,
                Qty = item.Qty,
                UnitPrice = unitPrice,
                DiscountPrice = discountPrice,
                LineTotal = lineTotal
            });
        }

        // Оновлюємо суми
        order.ItemsTotal = itemsTotal;
        order.DeliveryPrice = 0;   // безкоштовна доставка або розраховується окремо
        order.Total = itemsTotal + order.DeliveryPrice;

        await _db.SaveChangesAsync();

        return Json(new { success = true, orderNumber = order.OrderNumber, orderID = order.OrderID });
    }

    // ── GET /Order/Success/{orderNumber} ─────────────────────────
    [Route("Order/Success/{orderNumber}")]
    public async Task<IActionResult> Success(string orderNumber)
    {
        var order = await _db.Orders
            .Include(o => o.OrderItems)
            .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber);

        if (order == null) return NotFound();

        return View(order);
    }

    // ── Helpers ──────────────────────────────────────────────────
    private async Task<string> GenerateOrderNumber()
    {
        var date = DateTime.Now.ToString("yyyyMMdd");
        var count = await _db.Orders
            .CountAsync(o => o.CreatedAt.Date == DateTime.Today) + 1;

        return $"TXC-{date}-{count:D4}";
    }

    private async Task<decimal?> GetActiveDiscountPrice(int variantID, decimal originalPrice)
    {
        var now = DateTime.Now;
        var discount = await _db.Discounts
            .Where(d => d.VariantID == variantID &&
                        d.IsActive == true &&
                        (d.StartsAt == null || d.StartsAt <= now) &&
                        (d.EndsAt == null || d.EndsAt >= now))
            .FirstOrDefaultAsync();

        if (discount == null) return null;

        return discount.Type == "percent"
            ? Math.Round(originalPrice * (1 - discount.Value / 100), 2)
            : Math.Max(0, originalPrice - discount.Value);
    }
}

// ── DTOs ─────────────────────────────────────────────────────────
public class PlaceOrderRequest
{
    public string FirstName { get; set; } = "";
    public string? LastName { get; set; }
    public string? MiddleName { get; set; }
    public string Phone { get; set; } = "";
    public string? Email { get; set; }
    public string DeliveryType { get; set; } = "nova_poshta";
    public string DeliveryMethod { get; set; } = "warehouse";
    public string DeliveryCity { get; set; } = "";
    public string DeliveryAddress { get; set; } = "";
    public string PaymentMethod { get; set; } = "cash_on_delivery";
    public string? Comment { get; set; }
    public bool NoCall { get; set; }
    public List<OrderItemRequest> Items { get; set; } = new();
}

public class OrderItemRequest
{
    public int VariantID { get; set; }
    public int Qty { get; set; } = 1;
}