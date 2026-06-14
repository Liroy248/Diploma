// ================================================================
//  ShopController.cs  — публічна частина сайту
//  Додай ці методи або створи новий контролер
// ================================================================

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shop.Data;
using Shop.Data.Models;
using Shop.Models.Dto;

namespace Shop.Controllers
{
    public class ShopController : Controller
    {
        private readonly eComerceDbContext _db;

        public ShopController(eComerceDbContext db)
        {
            _db = db;
        }
        public IActionResult Index() { 
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> GetBanners()
        {
            var banners = await _db.Banners
                .Where(b => b.IsActive == true)
                .OrderBy(b => b.SortOrder)
                .Select(b => new
                {
                    b.BannerID,
                    b.Title,
                    b.Subtitle,
                    ImageUrl = b.ImageUrl,
                    b.LinkUrl
                })
                .ToListAsync();

            return Json(banners);
        }

        [HttpGet]
        public async Task<IActionResult> GetRootCategories()
        {
            var cats = await _db.Categories
                .Where(c => c.ParentCategoryID == null && c.IsActive == true)
                .OrderBy(c => c.Name)
                .Take(5)
                .Select(c => new
                {
                    CategoryID = c.CategoryID,
                    name = c.Name,
                    slug = c.Slug ?? c.CategoryID.ToString(),
                    ImageUrl = c.ImageUrl != null ? "/categories/" + c.ImageUrl : (string?)null
                })
                .ToListAsync();

            return Json(cats);
        }

        [HttpGet]
        public async Task<IActionResult> GetCategoriesMenu()
        {
            var cats = await _db.Categories
                .Include(c => c.InverseParentCategory)
                .Where(c => c.ParentCategoryID == null && c.IsActive == true)
                .OrderBy(c => c.Name)
                .Select(c => new
                {
                    CategoryID = c.CategoryID,
                    name = c.Name,
                    slug = c.Slug ?? c.CategoryID.ToString(),  // ← добавь
                    children = c.InverseParentCategory
                    .Where(ch => ch.IsActive == true)
                    .OrderBy(ch => ch.Name)
                    .Select(ch => new
                    {
                        CategoryID = ch.CategoryID,
                        name = ch.Name,
                        slug = ch.Slug ?? ch.CategoryID.ToString()  // ← добавь
                    }).ToList()
                })
                .ToListAsync();

            return Json(cats);
        }

        [HttpGet]
        public async Task<IActionResult> SearchSuggest(string q)
        {
            if (string.IsNullOrWhiteSpace(q) || q.Length < 2)
                return Json(new List<object>());

            var results = await _db.Products
                .Include(p => p.Category)
                .Include(p => p.ProductVariants)
                    .ThenInclude(v => v.ProductImages)
                .Where(p =>
                    p.Category.IsActive == true &&
                    (p.Name.Contains(q) ||
                     (p.TechnicalDescription != null && p.TechnicalDescription.Contains(q)) ||
                     p.Category.Name.Contains(q)))
                .OrderBy(p => p.Name)
                .Take(6)
                .Select(p => new
                {
                    ProductID = p.ProductID,
                    name = p.Name,
                    categoryName = p.Category.Name,
                    minPrice = p.ProductVariants.Any()
                        ? p.ProductVariants.Min(v => v.Price)
                        : (decimal?)null,
                    ImageUrl = p.ProductVariants
                        .SelectMany(v => v.ProductImages)
                        .Where(i => i.IsPrimary == true)
                        .Select(i => "/photos/" + i.ImageURL)
                        .FirstOrDefault()
                        ?? p.ProductVariants
                        .SelectMany(v => v.ProductImages)
                        .Select(i => "/photos/" + i.ImageURL)
                        .FirstOrDefault()
                })
                .ToListAsync();

            return Json(results);
        }

        public IActionResult Delivery() => View();

        public IActionResult Contacts() => View();

        public async Task<IActionResult> Product(int id)
        {
            var product = await _db.Products
                .Include(p => p.Category)
                .Include(p => p.ProductVariants)
                    .ThenInclude(v => v.ProductImages)
                .Include(p => p.ProductVariants)
                    .ThenInclude(v => v.VariantAttributeValues)
                        .ThenInclude(vav => vav.Attribute)
                .Include(p => p.ProductVariants)
                    .ThenInclude(v => v.VariantAttributeValues)
                        .ThenInclude(vav => vav.Option)
                .FirstOrDefaultAsync(p => p.ProductID == id);

            if (product == null) return NotFound();

            ViewData["Title"] = product.Name;
            return View(product);
        }

        // Додай до ShopController.cs

        [HttpPost]
        public async Task<IActionResult> GetVariantDiscounts([FromBody] List<int> variantIds)
        {
            if (variantIds == null || !variantIds.Any())
                return Json(new List<object>());

            var now = DateTime.Now;
            var result = new List<object>();

            foreach (var vid in variantIds)
            {
                var variant = await _db.ProductVariants.FindAsync(vid);
                if (variant == null) continue;

                var discount = await _db.Discounts
                    .Where(d => d.VariantID == vid &&
                                d.IsActive == true &&
                                (d.StartsAt == null || d.StartsAt <= now) &&
                                (d.EndsAt == null || d.EndsAt >= now))
                    .FirstOrDefaultAsync();

                if (discount == null) continue;

                var discountPrice = discount.Type == "percent"
                    ? Math.Round(variant.Price * (1 - discount.Value / 100), 2)
                    : Math.Max(0, variant.Price - discount.Value);

                result.Add(new { variantID = vid, discountPrice });
            }

            return Json(result);
        }

        [HttpPost]
        public async Task<IActionResult> GetCartDetails([FromBody] List<CartItemRequest> items)
        {
            if (items == null || !items.Any())
                return Json(new List<object>());

            var variantIds = items.Select(i => i.VariantID).ToList();

            var variants = await _db.ProductVariants
                .Include(v => v.Product)
                .Include(v => v.ProductImages)
                .Where(v => variantIds.Contains(v.VariantID))
                .ToListAsync();

            var result = new List<object>();

            foreach (var item in items)
            {
                var v = variants.FirstOrDefault(x => x.VariantID == item.VariantID);
                if (v == null) continue;

                var discountPrice = await GetActiveDiscountPrice(v.VariantID, v.Price);
                var price = discountPrice ?? v.Price;

                var image = v.ProductImages
                    .OrderByDescending(i => i.IsPrimary == true)
                    .Select(i => "/photos/" + i.ImageURL)
                    .FirstOrDefault();

                result.Add(new
                {
                    variantID = v.VariantID,
                    productID = v.ProductID,
                    name = v.Product.Name,
                    sku = v.SKU,
                    price,
                    oldPrice = discountPrice != null ? v.Price : (decimal?)null,
                    imageUrl = image,
                    qty = item.Qty
                });
            }

            return Json(result);
        }
        
        private object BuildVariantDto(ProductVariant v, decimal? discountPrice)
        {
            var attrs = v.VariantAttributeValues
                .Where(vav => vav.Attribute != null && vav.Attribute.IsGrouping)
                .OrderBy(vav => vav.Attribute.SortOrder)
                .Select(vav => new
                {
                    attributeID = vav.AttributeID,
                    name = vav.Attribute.Name,
                    displayType = vav.Attribute.DisplayType,   // 'text' | 'color' | 'photo'
                    optionID = vav.OptionID,
                    value = vav.Option.Value,
                    colorHex = vav.Option.ColorHex          // null якщо не color
                })
                .ToList();

            return new
            {
                variantID = v.VariantID,
                sku = v.SKU,
                price = v.Price,
                discountPrice,
                stockQuantity = v.StockQuantity ?? 0,
                shortDesc = v.AttributesCache,
                attributes = attrs,
                images = v.ProductImages
                    .OrderByDescending(i => i.IsPrimary == true)
                    .Select(i => new
                    {
                        url = "/photos/" + i.ImageURL,
                        isPrimary = i.IsPrimary ?? false
                    }).ToList()
            };
        }

        // Приклад для GetNewProducts:
        [HttpGet]
        public async Task<IActionResult> GetNewProducts()
        {
            var products = await _db.Products
                .Include(p => p.ProductVariants)
                    .ThenInclude(v => v.ProductImages)
                .Include(p => p.ProductVariants)
                    .ThenInclude(v => v.VariantAttributeValues)
                        .ThenInclude(vav => vav.Attribute)
                .Include(p => p.ProductVariants)
                    .ThenInclude(v => v.VariantAttributeValues)
                        .ThenInclude(vav => vav.Option)
                .Include(p => p.Category)
                .Where(p => p.Category.IsActive == true)
                .OrderByDescending(p => p.CreatedAt)
                .Take(16)
                .ToListAsync();

            var result = new List<object>();
            foreach (var p in products)
                result.Add(await BuildProductDto(p));

            return Json(result);
        }

        #region Helpers
        private async Task<decimal?> GetActiveDiscountPrice(int VariantID, decimal originalPrice)
        {
            var now = DateTime.Now;
            var discount = await _db.Discounts
                .Where(d => d.VariantID == VariantID &&
                            d.IsActive == true &&
                            (d.StartsAt == null || d.StartsAt <= now) &&
                            (d.EndsAt == null || d.EndsAt >= now))
                .FirstOrDefaultAsync();

            if (discount == null) return null;

            return discount.Type == "percent"
                ? Math.Round(originalPrice * (1 - discount.Value / 100), 2)
                : Math.Max(0, originalPrice - discount.Value);
        }

        private async Task<object> BuildProductDto(Product p, bool saleFirst = false)
        {
            var variants = saleFirst
                ? p.ProductVariants
                    .OrderByDescending(v => _db.Discounts.Any(d =>
                        d.VariantID == v.VariantID &&
                        d.IsActive == true))
                    .ToList()
                : p.ProductVariants.ToList();

            var variantDtos = new List<object>();
            foreach (var v in variants)
            {
                var disc = await GetActiveDiscountPrice(v.VariantID, v.Price);
                variantDtos.Add(BuildVariantDto(v, disc));
            }

            var isNew = p.CreatedAt.HasValue &&
                        (DateTime.Now - p.CreatedAt.Value).TotalDays < 30;

            return new
            {
                ProductID = p.ProductID,
                name = p.Name,
                isNew,
                variants = variantDtos
            };
        }

        // ================================================================
        //  Замінити ці методи в ShopController.cs
        // ================================================================

        [HttpGet]
        public async Task<IActionResult> GetHitProducts()
        {
            var categoryIDs = await _db.Categories
                .Where(c => c.IsActive == true)
                .Select(c => c.CategoryID)
                .ToListAsync();

            var result = new List<object>();

            foreach (var catId in categoryIDs)
            {
                var products = await _db.Products
                    .Include(p => p.ProductVariants)
                        .ThenInclude(v => v.ProductImages)
                    .Include(p => p.ProductVariants)
                        .ThenInclude(v => v.VariantAttributeValues)
                            .ThenInclude(vav => vav.Attribute)
                    .Include(p => p.ProductVariants)
                        .ThenInclude(v => v.VariantAttributeValues)
                            .ThenInclude(vav => vav.Option)
                    .Where(p => p.CategoryID == catId)
                    .OrderByDescending(p => p.CreatedAt)
                    .Take(2)
                    .ToListAsync();

                foreach (var p in products)
                    result.Add(await BuildProductDto(p));
            }

            return Json(result);
        }

        [HttpGet]
        public async Task<IActionResult> GetSaleProducts()
        {
            var now = DateTime.Now;

            var saleVariantIDs = await _db.Discounts
                .Where(d => d.IsActive == true &&
                            (d.StartsAt == null || d.StartsAt <= now) &&
                            (d.EndsAt == null || d.EndsAt >= now))
                .Select(d => d.VariantID)
                .Distinct()
                .ToListAsync();

            if (!saleVariantIDs.Any())
                return Json(new List<object>());

            var products = await _db.Products
                .Include(p => p.ProductVariants)
                    .ThenInclude(v => v.ProductImages)
                .Include(p => p.ProductVariants)
                    .ThenInclude(v => v.VariantAttributeValues)
                        .ThenInclude(vav => vav.Attribute)
                .Include(p => p.ProductVariants)
                    .ThenInclude(v => v.VariantAttributeValues)
                        .ThenInclude(vav => vav.Option)
                .Include(p => p.Category)
                .Where(p => p.Category.IsActive == true &&
                            p.ProductVariants.Any(v => saleVariantIDs.Contains(v.VariantID)))
                .Take(16)
                .ToListAsync();

            var result = new List<object>();
            foreach (var p in products)
                result.Add(await BuildProductDto(p, saleFirst: true));

            return Json(result);
        }

        [HttpGet]
        public async Task<IActionResult> GetCategoryProducts()
        {
            var categories = await _db.Categories
                .Where(c => c.IsActive == true && c.ParentCategoryID == null)
                .OrderBy(c => c.Name)
                .ToListAsync();

            var result = new List<object>();

            foreach (var cat in categories)
            {
                var products = await _db.Products
                    .Include(p => p.ProductVariants)
                        .ThenInclude(v => v.ProductImages)
                    .Include(p => p.ProductVariants)
                        .ThenInclude(v => v.VariantAttributeValues)
                            .ThenInclude(vav => vav.Attribute)
                    .Include(p => p.ProductVariants)
                        .ThenInclude(v => v.VariantAttributeValues)
                            .ThenInclude(vav => vav.Option)
                    .Where(p => p.CategoryID == cat.CategoryID)
                    .OrderByDescending(p => p.CreatedAt)
                    .Take(16)
                    .ToListAsync();

                if (!products.Any()) continue;

                var productDtos = new List<object>();
                foreach (var p in products)
                    productDtos.Add(await BuildProductDto(p));

                result.Add(new
                {
                    CategoryID = cat.CategoryID,
                    categoryName = cat.Name,
                    products = productDtos
                });
            }

            return Json(result);
        }

        #endregion
        // ================================================================
        //  Додати/замінити методи в ShopController.cs
        // ================================================================

        // ── GET /Shop/Category/{slug}/{page?} ────────────────────────────
        [HttpGet]
        [Route("Shop/Category/{slug}/{page:int?}")]
        public async Task<IActionResult> Category(string slug, int page = 1)
        {
            var cat = await _db.Categories
                .Include(c => c.InverseParentCategory)
                .Include(c => c.ParentCategory)
                .FirstOrDefaultAsync(c => c.Slug == slug && c.IsActive == true);

            if (cat == null) return NotFound();

            ViewData["Title"] = cat.Name;
            ViewData["Category"] = cat;
            ViewData["Page"] = page;
            ViewData["Slug"] = slug;
            return View();
        }

        // ── GET /Shop/Category/{id} (старий роут для сумісності) ─────────
        [HttpGet]
        public async Task<IActionResult> CategoryById(int id)
        {
            var cat = await _db.Categories.FindAsync(id);
            if (cat == null) return NotFound();

            // Редірект на slug-роут
            if (!string.IsNullOrEmpty(cat.Slug))
                return RedirectToActionPermanent("Category", new { slug = cat.Slug });

            return RedirectToAction("Category", new { slug = id.ToString() });
        }

        // ── POST /Shop/GetCategoryProducts ──────────────────────────────
        [HttpPost]
        public async Task<IActionResult> GetCategoryPageProducts([FromBody] CategoryProductsRequest req)
        {
            var cat = await _db.Categories
                .FirstOrDefaultAsync(c => c.Slug == req.Slug && c.IsActive == true);

            if (cat == null) return NotFound();

            // Збираємо ID категорій (сама + підкатегорії)
            var catIds = new List<int> { cat.CategoryID };
            var children = await _db.Categories
                .Where(c => c.ParentCategoryID == cat.CategoryID && c.IsActive == true)
                .Select(c => c.CategoryID)
                .ToListAsync();
            catIds.AddRange(children);

            var query = _db.Products
                .Include(p => p.ProductVariants)
                    .ThenInclude(v => v.ProductImages)
                .Include(p => p.ProductVariants)
                    .ThenInclude(v => v.VariantAttributeValues)
                        .ThenInclude(vav => vav.Attribute)
                .Include(p => p.ProductVariants)
                    .ThenInclude(v => v.VariantAttributeValues)
                        .ThenInclude(vav => vav.Option)
                .Where(p => catIds.Contains(p.CategoryID))
                .AsQueryable();

            // Фільтр по атрибутах
            if (req.Attributes?.Any() == true)
            {
                foreach (var attrFilter in req.Attributes)
                {
                    var optIds = attrFilter.Value;
                    query = query.Where(p =>
                        p.ProductVariants.Any(v =>
                            v.VariantAttributeValues.Any(vav =>
                                vav.AttributeID == attrFilter.Key &&
                                optIds.Contains(vav.OptionID))));
                }
            }

            // Фільтр по ціні
            if (req.PriceMin.HasValue)
                query = query.Where(p => p.ProductVariants.Any(v => v.Price >= req.PriceMin.Value));
            if (req.PriceMax.HasValue)
                query = query.Where(p => p.ProductVariants.Any(v => v.Price <= req.PriceMax.Value));

            // Фільтр по наявності
            if (req.InStock == true)
                query = query.Where(p => p.ProductVariants.Any(v => v.StockQuantity > 0));

            // Сортування
            query = req.Sort switch
            {
                "price_asc" => query.OrderBy(p => p.ProductVariants.Min(v => v.Price)),
                "price_desc" => query.OrderByDescending(p => p.ProductVariants.Max(v => v.Price)),
                "name_asc" => query.OrderBy(p => p.Name),
                "new" => query.OrderByDescending(p => p.CreatedAt),
                _ => query.OrderByDescending(p => p.CreatedAt)
            };

            var total = await query.CountAsync();
            var pageSize = 25;
            var products = await query
                .Skip((req.Page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var result = new List<object>();
            foreach (var p in products)
                result.Add(await BuildProductDto(p));

            return Json(new
            {
                products = result,
                total,
                page = req.Page,
                pageSize,
                pages = (int)Math.Ceiling((double)total / pageSize)
            });
        }

        // ── POST /Shop/GetCategoryFilters ────────────────────────────────
        [HttpPost]
        public async Task<IActionResult> GetCategoryFilters([FromBody] CategoryFiltersRequest req)
        {
            var slug = System.Net.WebUtility.HtmlDecode(req.Slug);

            var cat = await _db.Categories
                .FirstOrDefaultAsync(c => c.Slug == slug && c.IsActive == true);
            if (cat == null) return NotFound();

            var catIds = new List<int> { cat.CategoryID };
            var children = await _db.Categories
                .Where(c => c.ParentCategoryID == cat.CategoryID && c.IsActive == true)
                .Select(c => c.CategoryID).ToListAsync();
            catIds.AddRange(children);

            // Атрибути з IsFilterable
            var attrs = await _db.VariantAttributeValues
                .Include(vav => vav.Attribute)
                .Include(vav => vav.Option)
                .Where(vav =>
                    vav.Attribute.IsFilterable == true &&
                    vav.Variant.Product.CategoryID != null &&
                    catIds.Contains(vav.Variant.Product.CategoryID))
                .GroupBy(vav => new { vav.AttributeID, vav.Attribute.Name, vav.Attribute.DisplayType })
                .Select(g => new
                {
                    attributeID = g.Key.AttributeID,
                    name = g.Key.Name,
                    displayType = g.Key.DisplayType,
                    options = g.GroupBy(vav => new { vav.OptionID, vav.Option.Value, vav.Option.ColorHex })
                                   .Select(og => new
                                   {
                                       optionID = og.Key.OptionID,
                                       value = og.Key.Value,
                                       colorHex = og.Key.ColorHex,
                                       count = og.Count()
                                   })
                                   .OrderBy(o => o.value)
                                   .ToList()
                })
                .ToListAsync();

            // Діапазон цін
            var prices = await _db.ProductVariants
                .Where(v => catIds.Contains(v.Product.CategoryID))
                .Select(v => v.Price)
                .ToListAsync();

            return Json(new
            {
                attributes = attrs,
                priceMin = prices.Any() ? prices.Min() : 0,
                priceMax = prices.Any() ? prices.Max() : 0
            });
        }

        // ── GET /Shop/Search ─────────────────────────────────────────────
        public async Task<IActionResult> Search(string? q, int page = 1)
        {
            ViewData["Title"] = string.IsNullOrWhiteSpace(q) ? "Пошук" : $"Пошук: {q}";
            ViewData["SearchQuery"] = q ?? "";
            ViewData["Page"] = page;

            // Категорії для вибору
            var cats = await _db.Categories
                .Where(c => c.IsActive == true && c.ParentCategoryID == null)
                .OrderBy(c => c.Name)
                .Select(c => new { c.CategoryID, c.Name, c.Slug })
                .ToListAsync();

            ViewData["Categories"] = cats;
            return View();
        }

        // ── POST /Shop/GetSearchProducts ─────────────────────────────────
        [HttpPost]
        public async Task<IActionResult> GetSearchProducts([FromBody] SearchProductsRequest req)
        {
            var query = _db.Products
                .Include(p => p.ProductVariants)
                    .ThenInclude(v => v.ProductImages)
                .Include(p => p.ProductVariants)
                    .ThenInclude(v => v.VariantAttributeValues)
                        .ThenInclude(vav => vav.Attribute)
                .Include(p => p.ProductVariants)
                    .ThenInclude(v => v.VariantAttributeValues)
                        .ThenInclude(vav => vav.Option)
                .Include(p => p.Category)
                .Where(p => p.Category.IsActive == true)
                .AsQueryable();

            // Текстовий пошук
            if (!string.IsNullOrWhiteSpace(req.Q))
                query = query.Where(p =>
                    p.Name.Contains(req.Q) ||
                    (p.TechnicalDescription != null && p.TechnicalDescription.Contains(req.Q)));

            // Фільтр по категорії
            if (req.CategoryID.HasValue)
            {
                var catIds = new List<int> { req.CategoryID.Value };
                var children = await _db.Categories
                    .Where(c => c.ParentCategoryID == req.CategoryID.Value && c.IsActive == true)
                    .Select(c => c.CategoryID).ToListAsync();
                catIds.AddRange(children);
                query = query.Where(p => catIds.Contains(p.CategoryID));
            }

            // Фільтр по атрибутах
            if (req.Attributes?.Any() == true)
            {
                foreach (var attrFilter in req.Attributes)
                {
                    var optIds = attrFilter.Value;
                    query = query.Where(p =>
                        p.ProductVariants.Any(v =>
                            v.VariantAttributeValues.Any(vav =>
                                vav.AttributeID == attrFilter.Key &&
                                optIds.Contains(vav.OptionID))));
                }
            }

            if (req.PriceMin.HasValue)
                query = query.Where(p => p.ProductVariants.Any(v => v.Price >= req.PriceMin.Value));
            if (req.PriceMax.HasValue)
                query = query.Where(p => p.ProductVariants.Any(v => v.Price <= req.PriceMax.Value));
            if (req.InStock == true)
                query = query.Where(p => p.ProductVariants.Any(v => v.StockQuantity > 0));

            query = req.Sort switch
            {
                "price_asc" => query.OrderBy(p => p.ProductVariants.Min(v => v.Price)),
                "price_desc" => query.OrderByDescending(p => p.ProductVariants.Max(v => v.Price)),
                "name_asc" => query.OrderBy(p => p.Name),
                _ => query.OrderByDescending(p => p.CreatedAt)
            };

            var total = await query.CountAsync();
            var pageSize = 25;
            var products = await query
                .Skip((req.Page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var result = new List<object>();
            foreach (var p in products)
                result.Add(await BuildProductDto(p));

            return Json(new
            {
                products = result,
                total,
                page = req.Page,
                pageSize,
                pages = (int)Math.Ceiling((double)total / pageSize)
            });
        }

        // ── POST /Shop/GetSearchFilters ──────────────────────────────────
        [HttpPost]
        public async Task<IActionResult> GetSearchFilters([FromBody] SearchFiltersRequest req)
        {
            var query = _db.VariantAttributeValues
                .Include(vav => vav.Attribute)
                .Include(vav => vav.Option)
                .Include(vav => vav.Variant)
                    .ThenInclude(v => v.Product)
                        .ThenInclude(p => p.Category)
                .Where(vav =>
                    vav.Attribute.IsFilterable == true &&
                    vav.Variant.Product.Category.IsActive == true)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(req.Q))
                query = query.Where(vav =>
                    vav.Variant.Product.Name.Contains(req.Q) ||
                    (vav.Variant.Product.TechnicalDescription != null &&
                     vav.Variant.Product.TechnicalDescription.Contains(req.Q)));

            if (req.CategoryID.HasValue)
            {
                var catIds = new List<int> { req.CategoryID.Value };
                var children = await _db.Categories
                    .Where(c => c.ParentCategoryID == req.CategoryID.Value && c.IsActive == true)
                    .Select(c => c.CategoryID).ToListAsync();
                catIds.AddRange(children);
                query = query.Where(vav => catIds.Contains(vav.Variant.Product.CategoryID));
            }

            var attrs = await query
                .GroupBy(vav => new { vav.AttributeID, vav.Attribute.Name, vav.Attribute.DisplayType })
                .Select(g => new
                {
                    attributeID = g.Key.AttributeID,
                    name = g.Key.Name,
                    displayType = g.Key.DisplayType,
                    options = g.GroupBy(vav => new { vav.OptionID, vav.Option.Value, vav.Option.ColorHex })
                                   .Select(og => new
                                   {
                                       optionID = og.Key.OptionID,
                                       value = og.Key.Value,
                                       colorHex = og.Key.ColorHex,
                                       count = og.Count()
                                   })
                                   .OrderBy(o => o.value)
                                   .ToList()
                })
                .ToListAsync();

            var priceQuery = _db.ProductVariants
                .Include(v => v.Product).ThenInclude(p => p.Category)
                .Where(v => v.Product.Category.IsActive == true)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(req.Q))
                priceQuery = priceQuery.Where(v =>
                    v.Product.Name.Contains(req.Q) ||
                    (v.Product.TechnicalDescription != null &&
                     v.Product.TechnicalDescription.Contains(req.Q)));

            if (req.CategoryID.HasValue)
                priceQuery = priceQuery.Where(v => v.Product.CategoryID == req.CategoryID.Value);

            var prices = await priceQuery.Select(v => v.Price).ToListAsync();

            return Json(new
            {
                attributes = attrs,
                priceMin = prices.Any() ? prices.Min() : 0,
                priceMax = prices.Any() ? prices.Max() : 0
            });
        }

        // ── GET /Shop/Sales ──────────────────────────────────────────────
        public IActionResult Sales()
        {
            ViewData["Title"] = "Акції та знижки";
            return View();
        }

        // ── GET /Shop/New ────────────────────────────────────────────────
        public IActionResult New()
        {
            ViewData["Title"] = "Новинки";
            return View();
        }

        // ════════════════════════════════════════════════════════════════
        //  DTOs
        // ════════════════════════════════════════════════════════════════
        public class CategoryProductsRequest
        {
            public string Slug { get; set; } = "";
            public int Page { get; set; } = 1;
            public string Sort { get; set; } = "new";
            public bool? InStock { get; set; }
            public decimal? PriceMin { get; set; }
            public decimal? PriceMax { get; set; }
            public Dictionary<int, List<int>>? Attributes { get; set; }
        }

        public class CategoryFiltersRequest
        {
            public string Slug { get; set; } = "";
        }

        public class SearchProductsRequest
        {
            public string? Q { get; set; }
            public int? CategoryID { get; set; }
            public int Page { get; set; } = 1;
            public string Sort { get; set; } = "new";
            public bool? InStock { get; set; }
            public decimal? PriceMin { get; set; }
            public decimal? PriceMax { get; set; }
            public Dictionary<int, List<int>>? Attributes { get; set; }
        }

        public class SearchFiltersRequest
        {
            public string? Q { get; set; }
            public int? CategoryID { get; set; }
        }
    }
}