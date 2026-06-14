using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shop.Data;
using Shop.Data.Models;
using Shop.Models.Dto;
using System.Text.Json;

namespace Shop.Controllers
{
    [Authorize(Policy = "AdminOrAbove")]
    public class AdminController : Controller
    {
        private readonly eComerceDbContext _db;
        private readonly IWebHostEnvironment _env;

        public AdminController(eComerceDbContext db, IWebHostEnvironment env)
        {
            _db = db;
            _env = env;
        }

        // GET: /Admin
        public IActionResult Index()
        {
            ViewData["Title"] = "Админ-панель";
            return View();
        }
        public IActionResult Products()
        {
            return View();
        }
        #region Methods for managing products, categories, attributes, etc. can be added here
        [HttpGet]
        public async Task<IActionResult> GetCategories()
        {
            var list = await _db.Categories
                .Where(c => c.IsActive == true)
                .OrderBy(c => c.Name)
                .Select(c => new CategoryDto
                {
                    CategoryID = c.CategoryID,
                    Name = c.Name,
                    ParentCategoryID = c.ParentCategoryID
                })
                .ToListAsync();

            return Json(list);
        }
        [HttpGet]
        public async Task<IActionResult> GetAttributes()
        {
            var list = await _db.Attributes
                .Include(a => a.AttributeOptions)
                .OrderBy(a => a.Name)
                .Select(a => new AttributeWithOptionsDto
                {
                    AttributeID = a.AttributeID,
                    Name = a.Name,
                    IsFilterable = a.IsFilterable ?? true,
                    Options = a.AttributeOptions
                        .OrderBy(o => o.Value)
                        .Select(o => new AttributeOptionDto
                        {
                            OptionID = o.OptionID,
                            Value = o.Value
                        }).ToList()
                })
                .ToListAsync();

            return Json(list);
        }

        [HttpPost]
        public async Task<IActionResult> GetProducts()
        {
            // DataTables передає: draw, start, length, search[value]
            var draw = Request.Form["draw"].FirstOrDefault();
            var start = int.TryParse(Request.Form["start"].FirstOrDefault(), out var s) ? s : 0;
            var length = int.TryParse(Request.Form["length"].FirstOrDefault(), out var l) ? l : 10;
            var search = Request.Form["searchText"].FirstOrDefault() ?? "";
            var categoryId = int.TryParse(Request.Form["categoryId"].FirstOrDefault(), out var cid) ? cid : 0;

            var query = _db.Products
                .Include(p => p.Category)
                .Include(p => p.ProductVariants)
                    .ThenInclude(v => v.ProductImages)
                .Include(p => p.ProductVariants)
                    .ThenInclude(v => v.VariantAttributeValues)
                        .ThenInclude(vav => vav.Attribute)
                .Include(p => p.ProductVariants)
                    .ThenInclude(v => v.VariantAttributeValues)
                        .ThenInclude(vav => vav.Option)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(p =>
                    p.Name.Contains(search) ||
                    (p.TechnicalDescription != null && p.TechnicalDescription.Contains(search)) ||
                    p.Category.Name.Contains(search));

            if (categoryId > 0)
                query = query.Where(p => p.CategoryID == categoryId);

            var total = await query.CountAsync();

            var orderColumnIndex = int.TryParse(Request.Form["order[0][column]"].FirstOrDefault(), out var oci) ? oci : 7;
            var orderDir = Request.Form["order[0][dir]"].FirstOrDefault() ?? "desc";

            query = orderColumnIndex switch
            {
                2 => orderDir == "asc" ? query.OrderBy(p => p.Name) : query.OrderByDescending(p => p.Name),
                3 => orderDir == "asc" ? query.OrderBy(p => p.Category.Name) : query.OrderByDescending(p => p.Category.Name),
                7 => orderDir == "asc" ? query.OrderBy(p => p.CreatedAt) : query.OrderByDescending(p => p.CreatedAt),
                _ => query.OrderByDescending(p => p.CreatedAt)
            };

            var products = await query
                .Skip(start)
                .Take(length)
                .ToListAsync();

            var rows = products.Select(p =>
            {
                var firstVariant = p.ProductVariants.FirstOrDefault();
                var primaryImg = firstVariant?.ProductImages
                    .FirstOrDefault(i => i.IsPrimary == true)?.ImageURL
                    ?? firstVariant?.ProductImages.FirstOrDefault()?.ImageURL;

                return new ProductRowDto
                {
                    ProductID = p.ProductID,
                    Name = p.Name,
                    TechnicalDescription = p.TechnicalDescription,
                    CategoryName = p.Category?.Name ?? "—",
                    CategoryID = p.CategoryID,
                    VariantCount = p.ProductVariants.Count,
                    MinPrice = p.ProductVariants.Any()
                        ? p.ProductVariants.Min(v => v.Price)
                        : null,
                    TotalStock = p.ProductVariants.Sum(v => v.StockQuantity ?? 0),
                    CreatedAt = p.CreatedAt,
                    PrimaryImageUrl = primaryImg != null ? $"/photos/{primaryImg}" : null,
                    Variants = p.ProductVariants.Select(v =>
                    {
                        var vPrimary = v.ProductImages
                            .FirstOrDefault(i => i.IsPrimary == true)?.ImageURL
                            ?? v.ProductImages.FirstOrDefault()?.ImageURL;

                        return new VariantRowDto
                        {
                            VariantID = v.VariantID,
                            SKU = v.SKU,
                            Price = v.Price,
                            StockQuantity = v.StockQuantity ?? 0,
                            PrimaryImageUrl = vPrimary != null ? $"/photos/{vPrimary}" : null,
                            Attributes = v.VariantAttributeValues.Select(vav => new VariantAttributeDto
                            {
                                AttributeID = vav.AttributeID,
                                AttributeName = vav.Attribute?.Name ?? "",
                                IsFilterable = vav.Attribute?.IsFilterable ?? false,
                                OptionID = vav.OptionID,
                                OptionValue = vav.Option?.Value ?? ""
                            }).ToList()
                        };
                    }).ToList()
                };
            }).ToList();

            return Json(new
            {
                draw = int.TryParse(draw, out var d) ? d : 1,
                recordsTotal = total,
                recordsFiltered = total,
                data = rows
            });
        }

        // ════════════════════════════════════════════════════════════════════
        //  GET  —  дані товару для редагування
        // ════════════════════════════════════════════════════════════════════

        [HttpGet]
        public async Task<IActionResult> GetProduct(int id)
        {
            var p = await _db.Products
                .Include(x => x.ProductVariants)
                    .ThenInclude(v => v.ProductImages)
                .Include(x => x.ProductVariants)
                    .ThenInclude(v => v.VariantAttributeValues)
                .FirstOrDefaultAsync(x => x.ProductID == id);

            if (p == null) return NotFound();

            // Збираємо унікальні AttributeID з усіх варіантів
            var selectedAttrIds = p.ProductVariants
                .SelectMany(v => v.VariantAttributeValues)
                .Select(vav => vav.AttributeID)
                .Distinct()
                .ToList();

            var dto = new ProductEditDto
            {
                ProductID = p.ProductID,
                Name = p.Name,
                TechnicalDescription = p.TechnicalDescription,
                CategoryID = p.CategoryID,
                SelectedAttributeIDs = selectedAttrIds,
                Variants = p.ProductVariants.Select(v => new VariantEditDto
                {
                    VariantID = v.VariantID,
                    SKU = v.SKU,
                    Price = v.Price,
                    StockQuantity = v.StockQuantity ?? 0,
                    AttributeValues = v.VariantAttributeValues.Select(vav => new VariantAttrValueRequest
                    {
                        AttributeID = vav.AttributeID,
                        OptionID = vav.OptionID
                    }).ToList(),
                    Images = v.ProductImages.Select(img => new ImageEditDto
                    {
                        ImageID = img.ImageID,
                        Url = $"/photos/{img.ImageURL}",
                        IsPrimary = img.IsPrimary ?? false
                    }).ToList()
                }).ToList()
            };

            return Json(dto);
        }

        // ════════════════════════════════════════════════════════════════════
        //  POST  —  збереження (створення + оновлення)
        // ════════════════════════════════════════════════════════════════════

        [HttpPost]
        public async Task<IActionResult> SaveProduct([FromForm] string productJson)
        {
            // ── 1. Десеріалізація ─────────────────────────────────────────
            SaveProductRequest? req;
            try
            {
                req = JsonSerializer.Deserialize<SaveProductRequest>(productJson,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch
            {
                return BadRequest(new { success = false, message = "Невірний формат даних" });
            }

            if (req == null)
                return BadRequest(new { success = false, message = "Дані відсутні" });

            // ── 2. Валідація ──────────────────────────────────────────────
            if (string.IsNullOrWhiteSpace(req.Name))
                return BadRequest(new { success = false, message = "Назва товару обов'язкова" });

            if (req.CategoryID == 0)
                return BadRequest(new { success = false, message = "Категорія обов'язкова" });

            if (!req.Variants.Any())
                return BadRequest(new { success = false, message = "Додайте хоча б один варіант" });

            foreach (var v in req.Variants)
            {
                if (string.IsNullOrWhiteSpace(v.SKU))
                    return BadRequest(new { success = false, message = "SKU обов'язковий для кожного варіанту" });

                if (v.Price <= 0)
                    return BadRequest(new { success = false, message = $"Невірна ціна для SKU {v.SKU}" });
            }

            // Унікальність SKU
            var skus = req.Variants.Select(v => v.SKU.Trim()).ToList();
            if (skus.Distinct().Count() != skus.Count)
                return BadRequest(new { success = false, message = "SKU варіантів повинні бути унікальними" });

            // ── 3. Завантаження файлів ────────────────────────────────────
            // files передаються з іменами "variant_{variantIndex}_file_{fileIndex}"
            var photoDir = Path.Combine(_env.WebRootPath, "photos");
            Directory.CreateDirectory(photoDir);

            // Маппінг: ключ = "variantIndex_fileIndex"  →  збережене ім'я файлу
            var savedFiles = new Dictionary<string, string>();
            foreach (var file in Request.Form.Files)
            {
                if (file.Length == 0) continue;
                var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
                if (!new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" }.Contains(ext))
                    continue;

                var fileName = $"{Guid.NewGuid()}{ext}";
                var path = Path.Combine(photoDir, fileName);
                await using var stream = new FileStream(path, FileMode.Create);
                await file.CopyToAsync(stream);
                savedFiles[file.Name] = fileName;   // file.Name = "variant_0_file_0" тощо
            }

            // ── 4. Збереження в БД ────────────────────────────────────────
            Product product;

            if (req.ProductID.HasValue)
            {
                // ОНОВЛЕННЯ
                product = await _db.Products
                    .Include(p => p.ProductVariants)
                        .ThenInclude(v => v.VariantAttributeValues)
                    .Include(p => p.ProductVariants)
                        .ThenInclude(v => v.ProductImages)
                    .FirstOrDefaultAsync(p => p.ProductID == req.ProductID.Value)
                    ?? throw new Exception("Товар не знайдено");

                product.Name = req.Name.Trim();
                product.TechnicalDescription = req.TechnicalDescription?.Trim();
                product.CategoryID = req.CategoryID;

                // Видаляємо варіанти яких нема у запиті
                var incomingVariantIds = req.Variants
                    .Where(v => v.VariantID.HasValue)
                    .Select(v => v.VariantID!.Value)
                    .ToHashSet();

                var toRemove = product.ProductVariants
                    .Where(v => !incomingVariantIds.Contains(v.VariantID))
                    .ToList();

                foreach (var rem in toRemove)
                {
                    // Видаляємо фізичні файли
                    foreach (var img in rem.ProductImages)
                        DeletePhotoFile(img.ImageURL);

                    _db.ProductVariants.Remove(rem);
                }
            }
            else
            {
                // СТВОРЕННЯ
                product = new Product
                {
                    Name = req.Name.Trim(),
                    TechnicalDescription = req.TechnicalDescription?.Trim(),
                    CategoryID = req.CategoryID,
                    CreatedAt = DateTime.Now
                };
                _db.Products.Add(product);
            }

            await _db.SaveChangesAsync(); // отримуємо ProductID

            // ── 5. Варіанти ───────────────────────────────────────────────
            for (int vi = 0; vi < req.Variants.Count; vi++)
            {
                var vReq = req.Variants[vi];
                ProductVariant variant;

                if (vReq.VariantID.HasValue && req.ProductID.HasValue)
                {
                    variant = product.ProductVariants
                        .First(v => v.VariantID == vReq.VariantID.Value);

                    variant.SKU = vReq.SKU.Trim();
                    variant.Price = vReq.Price;
                    variant.StockQuantity = vReq.StockQuantity;

                    // Оновлюємо атрибути: видаляємо старі, додаємо нові
                    _db.VariantAttributeValues.RemoveRange(variant.VariantAttributeValues);
                }
                else
                {
                    variant = new ProductVariant
                    {
                        ProductID = product.ProductID,
                        SKU = vReq.SKU.Trim(),
                        Price = vReq.Price,
                        StockQuantity = vReq.StockQuantity
                    };
                    _db.ProductVariants.Add(variant);
                }

                await _db.SaveChangesAsync(); // отримуємо VariantID

                // Атрибути
                foreach (var attrVal in vReq.AttributeValues)
                {
                    _db.VariantAttributeValues.Add(new VariantAttributeValue
                    {
                        VariantID = variant.VariantID,
                        AttributeID = attrVal.AttributeID,
                        OptionID = attrVal.OptionID
                    });
                }

                // Зображення  ───────────────────────────────────────────
                // Видаляємо ті що прибрали (для існуючого варіанту)
                if (vReq.VariantID.HasValue)
                {
                    var existingUrls = vReq.ExistingImageUrls
                        .Select(u => Path.GetFileName(u))   // беремо тільки ім'я файлу
                        .ToHashSet();

                    var imgToRemove = variant.ProductImages
                        .Where(img => !existingUrls.Contains(img.ImageURL))
                        .ToList();

                    foreach (var img in imgToRemove)
                    {
                        DeletePhotoFile(img.ImageURL);
                        _db.ProductImages.Remove(img);
                    }

                    // Оновлюємо IsPrimary для існуючих
                    int existingCount = vReq.ExistingImageUrls.Count;
                    for (int ei = 0; ei < vReq.ExistingImageUrls.Count; ei++)
                    {
                        var fn = Path.GetFileName(vReq.ExistingImageUrls[ei]);
                        var img = variant.ProductImages.FirstOrDefault(i => i.ImageURL == fn);
                        if (img != null)
                            img.IsPrimary = (ei == vReq.PrimaryImageIndex);
                    }
                }

                // Додаємо нові файли
                int existingImgsCount = vReq.ExistingImageUrls.Count;
                int fileIdx = 0;
                while (savedFiles.TryGetValue($"variant_{vi}_file_{fileIdx}", out var savedName))
                {
                    int globalIndex = existingImgsCount + fileIdx;
                    _db.ProductImages.Add(new ProductImage
                    {
                        VariantID = variant.VariantID,
                        ImageURL = savedName,
                        IsPrimary = (globalIndex == vReq.PrimaryImageIndex)
                    });
                    fileIdx++;
                }
            }

            // Кешуємо AttributesCache (зручно для швидкого відображення без JOIN)
            foreach (var variant in product.ProductVariants)
            {
                var attrs = await _db.VariantAttributeValues
                    .Include(v => v.Attribute)
                    .Include(v => v.Option)
                    .Where(v => v.VariantID == variant.VariantID)
                    .ToListAsync();

                variant.AttributesCache = JsonSerializer.Serialize(
                    attrs.Select(a => new { a.Attribute!.Name, a.Option!.Value }));
            }

            await _db.SaveChangesAsync();

            return Json(new { success = true, ProductID = product.ProductID });
        }

        // ════════════════════════════════════════════════════════════════════
        //  DELETE  —  видалення товару
        // ════════════════════════════════════════════════════════════════════

        [HttpPost]
        public async Task<IActionResult> DeleteProduct(int id)
        {
            var product = await _db.Products
                .Include(p => p.ProductVariants)
                    .ThenInclude(v => v.ProductImages)
                .FirstOrDefaultAsync(p => p.ProductID == id);

            if (product == null)
                return NotFound(new { success = false, message = "Товар не знайдено" });

            // Видаляємо фізичні файли
            foreach (var variant in product.ProductVariants)
                foreach (var img in variant.ProductImages)
                    DeletePhotoFile(img.ImageURL);

            _db.Products.Remove(product);   // каскад видаляє варіанти / vav
            await _db.SaveChangesAsync();

            return Json(new { success = true });
        }

        // ════════════════════════════════════════════════════════════════════
        //  HELPER
        // ════════════════════════════════════════════════════════════════════

        private void DeletePhotoFile(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return;
            var path = Path.Combine(_env.WebRootPath, "photos", fileName);
            if (System.IO.File.Exists(path))
                System.IO.File.Delete(path);
        }
        #endregion


        // ════════════════════════════════════════════════════════════════════════
        //  СТОРІНКА АТРИБУТІВ
        // ════════════════════════════════════════════════════════════════════════

        public IActionResult Attributes() {
            return View();
        }

        #region Methods for managing attributes and options
        // ── DataTables — список атрибутів ────────────────────────────────────────
        [HttpPost]
        public async Task<IActionResult> GetAttributesList()
        {
            var draw = Request.Form["draw"].FirstOrDefault();
            var start = int.TryParse(Request.Form["start"].FirstOrDefault(), out var s) ? s : 0;
            var length = int.TryParse(Request.Form["length"].FirstOrDefault(), out var l) ? l : 20;
            var search = Request.Form["searchText"].FirstOrDefault() ?? "";
            var orderDir = Request.Form["order[0][dir]"].FirstOrDefault() ?? "asc";

            var query = _db.Attributes
                .Include(a => a.AttributeOptions)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(a => a.Name.Contains(search));

            query = orderDir == "desc"
                ? query.OrderByDescending(a => a.Name)
                : query.OrderBy(a => a.Name);

            var total = await query.CountAsync();

            var list = await query
                .Skip(start)
                .Take(length)
                .Select(a => new
                {
                    AttributeID = a.AttributeID,
                    name = a.Name,
                    isFilterable = a.IsFilterable ?? true,
                    isGrouping = a.IsGrouping,
                    optionsCount = a.AttributeOptions.Count
                })
                .ToListAsync();

            return Json(new
            {
                draw = int.TryParse(draw, out var d) ? d : 1,
                recordsTotal = total,
                recordsFiltered = total,
                data = list
            });
        }

        // ── Отримати опції одного атрибута ───────────────────────────────────────
        [HttpGet]
        public async Task<IActionResult> GetOptions(int AttributeID)
        {
            var options = await _db.AttributeOptions
                .Where(o => o.AttributeID == AttributeID)
                .OrderBy(o => o.Value)
                .Select(o => new { o.OptionID, o.Value })
                .ToListAsync();

            return Json(options);
        }

        // ── Перевірка використання атрибута в товарах ────────────────────────────
        [HttpGet]
        public async Task<IActionResult> CheckAttributeUsage(int AttributeID)
        {
            var products = await _db.VariantAttributeValues
                .Where(v => v.AttributeID == AttributeID)
                .Include(v => v.Variant)
                    .ThenInclude(pv => pv.Product)
                .Select(v => new { v.Variant.Product.ProductID, v.Variant.Product.Name })
                .Distinct()
                .ToListAsync();

            var unique = products
                .GroupBy(p => p.ProductID)
                .Select(g => new { ProductID = g.Key, name = g.First().Name })
                .ToList();

            return Json(new { usedInProducts = unique });
        }

        // ── Перевірка використання опції в товарах ───────────────────────────────
        [HttpGet]
        public async Task<IActionResult> CheckOptionUsage(int OptionID)
        {
            var products = await _db.VariantAttributeValues
                .Where(v => v.OptionID == OptionID)
                .Include(v => v.Variant)
                    .ThenInclude(pv => pv.Product)
                .Select(v => new { v.Variant.Product.ProductID, v.Variant.Product.Name })
                .Distinct()
                .ToListAsync();

            var unique = products
                .GroupBy(p => p.ProductID)
                .Select(g => new { ProductID = g.Key, name = g.First().Name })
                .ToList();

            return Json(new { usedInProducts = unique });
        }

        // ── Зберегти атрибут (створення / оновлення) ────────────────────────────
        [HttpPost]
        public async Task<IActionResult> SaveAttribute([FromBody] SaveAttributeRequest req)
        {
            if (string.IsNullOrWhiteSpace(req.Name))
                return BadRequest(new { success = false, message = "Назва обов'язкова" });

            // Перевірка дублікату назви
            var duplicate = await _db.Attributes
                .AnyAsync(a => a.Name == req.Name.Trim() &&
                               (!req.AttributeID.HasValue || a.AttributeID != req.AttributeID.Value));
            if (duplicate)
                return Json(new { success = false, message = "Атрибут з такою назвою вже існує" });

            if (req.AttributeID.HasValue)
            {
                var attr = await _db.Attributes.FindAsync(req.AttributeID.Value);
                if (attr == null) return NotFound(new { success = false, message = "Атрибут не знайдено" });
                attr.Name = req.Name.Trim();
                attr.IsFilterable = req.IsFilterable;
                attr.IsGrouping = req.IsGrouping;
            }
            else
            {
                //_db.Attributes.Add(new Shop.Data.Models.Attribute
                //{
                //    Name = req.Name.Trim(),
                //    IsFilterable = req.IsFilterable,
                //    IsGrouping = req.IsGrouping
                //});
            }

            await _db.SaveChangesAsync();
            return Json(new { success = true });
        }

        // ── Видалити атрибут ─────────────────────────────────────────────────────
        [HttpPost]
        public async Task<IActionResult> DeleteAttribute([FromBody] DeleteAttributeRequest req)
        {
            var attr = await _db.Attributes
                .Include(a => a.AttributeOptions)
                .FirstOrDefaultAsync(a => a.AttributeID == req.AttributeID);

            if (attr == null)
                return NotFound(new { success = false, message = "Атрибут не знайдено" });

            if (!req.ForceDelete)
            {
                var used = await _db.VariantAttributeValues.AnyAsync(v => v.AttributeID == req.AttributeID);
                if (used)
                    return Json(new { success = false, message = "Атрибут використовується в товарах" });
            }

            // Видаляємо всі VariantAttributeValues для цього атрибута
            var vavToRemove = _db.VariantAttributeValues.Where(v => v.AttributeID == req.AttributeID);
            _db.VariantAttributeValues.RemoveRange(vavToRemove);

            _db.Attributes.Remove(attr);   // каскад видалить AttributeOptions
            await _db.SaveChangesAsync();

            return Json(new { success = true });
        }

        // ── Зберегти опцію (створення / оновлення) ──────────────────────────────
        [HttpPost]
        public async Task<IActionResult> SaveOption([FromBody] SaveOptionRequest req)
        {
            if (string.IsNullOrWhiteSpace(req.Value))
                return Json(new { success = false, message = "Значення обов'язкове" });

            // Перевірка дублікату в межах атрибута
            var duplicate = await _db.AttributeOptions
                .AnyAsync(o => o.AttributeID == req.AttributeID &&
                               o.Value == req.Value.Trim() &&
                               (!req.OptionID.HasValue || o.OptionID != req.OptionID.Value));
            if (duplicate)
                return Json(new { success = false, message = "Така опція вже існує" });

            if (req.OptionID.HasValue)
            {
                var opt = await _db.AttributeOptions.FindAsync(req.OptionID.Value);
                if (opt == null) return NotFound(new { success = false, message = "Опцію не знайдено" });
                opt.Value = req.Value.Trim();
            }
            else
            {
                _db.AttributeOptions.Add(new AttributeOption
                {
                    AttributeID = req.AttributeID,
                    Value = req.Value.Trim()
                });
            }

            await _db.SaveChangesAsync();
            return Json(new { success = true });
        }

        // ── Видалити опцію ───────────────────────────────────────────────────────
        [HttpPost]
        public async Task<IActionResult> DeleteOption([FromBody] DeleteOptionRequest req)
        {
            var opt = await _db.AttributeOptions.FindAsync(req.OptionID);
            if (opt == null)
                return NotFound(new { success = false, message = "Опцію не знайдено" });

            if (!req.ForceDelete)
            {
                var used = await _db.VariantAttributeValues.AnyAsync(v => v.OptionID == req.OptionID);
                if (used)
                    return Json(new { success = false, message = "Опція використовується в товарах" });
            }

            // Видаляємо всі VariantAttributeValues з цією опцією
            var vavToRemove = _db.VariantAttributeValues.Where(v => v.OptionID == req.OptionID);
            _db.VariantAttributeValues.RemoveRange(vavToRemove);

            _db.AttributeOptions.Remove(opt);
            await _db.SaveChangesAsync();

            return Json(new { success = true });
        }
        #endregion

        // ════════════════════════════════════════════════════════════════════════
        //  КАТЕГОРІЇ
        // ════════════════════════════════════════════════════════════════════════

        public IActionResult Categories()
        {
            return View();
        }

        #region Methods for managing Categories
        // ── DataTables — список категорій (тільки верхній рівень + діти в data) ──
        [HttpPost]
        public async Task<IActionResult> GetCategoriesList()
        {
            var draw = Request.Form["draw"].FirstOrDefault();
            var start = int.TryParse(Request.Form["start"].FirstOrDefault(), out var s) ? s : 0;
            var length = int.TryParse(Request.Form["length"].FirstOrDefault(), out var l) ? l : 20;
            var search = Request.Form["searchText"].FirstOrDefault() ?? "";
            var orderDir = Request.Form["order[0][dir]"].FirstOrDefault() ?? "asc";

            // Беремо тільки категорії верхнього рівня
            var query = _db.Categories
                .Include(c => c.InverseParentCategory)
                    .ThenInclude(ch => ch.Products)
                .Include(c => c.Products)
                .Where(c => c.ParentCategoryID == null)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(c =>
                    c.Name.Contains(search) ||
                    c.InverseParentCategory.Any(ch => ch.Name.Contains(search)));

            query = orderDir == "desc"
                ? query.OrderByDescending(c => c.Name)
                : query.OrderBy(c => c.Name);

            var total = await query.CountAsync();

            var list = await query
                .Skip(start)
                .Take(length)
                .ToListAsync();

            var data = list.Select(c => new
            {
                categoryID = c.CategoryID,
                name = c.Name,
                isActive = c.IsActive ?? true,
                parentCategoryID = (int?)null,
                childrenCount = c.InverseParentCategory.Count,
                productsCount = c.Products.Count,
                children = c.InverseParentCategory
                    .OrderBy(ch => ch.Name)
                    .Select(ch => new
                    {
                        categoryID = ch.CategoryID,
                        name = ch.Name,
                        isActive = ch.IsActive ?? true,
                        parentCategoryID = c.CategoryID,
                        childrenCount = 0,
                        productsCount = ch.Products.Count
                    }).ToList()
            }).ToList();

            return Json(new
            {
                draw = int.TryParse(draw, out var d) ? d : 1,
                recordsTotal = total,
                recordsFiltered = total,
                data
            });
        }

        // ── Тільки батьківські категорії (для дропдауну в модалі) ───────────────
        [HttpGet]
        public async Task<IActionResult> GetParentCategories()
        {
            var list = await _db.Categories
                .Where(c => c.ParentCategoryID == null && c.IsActive == true)
                .OrderBy(c => c.Name)
                .Select(c => new { c.CategoryID, c.Name })
                .ToListAsync();

            return Json(list);
        }

        // ── Перевірка блокуючих умов перед видаленням ───────────────────────────
        [HttpGet]
        public async Task<IActionResult> CheckCategoryUsage(int categoryId)
        {
            var hasChildren = await _db.Categories.AnyAsync(c => c.ParentCategoryID == categoryId);
            var productsCount = await _db.Products.CountAsync(p => p.CategoryID == categoryId);

            return Json(new { hasChildren, productsCount });
        }

        // ── Зберегти категорію (створення / оновлення) ──────────────────────────
        [HttpPost]
        public async Task<IActionResult> SaveCategory([FromBody] SaveCategoryRequest req)
        {
            if (string.IsNullOrWhiteSpace(req.Name))
                return Json(new { success = false, message = "Назва обов'язкова" });

            // Перевірка: батько не може бути підкатегорією (max 2 рівні)
            if (req.ParentCategoryID.HasValue)
            {
                var parent = await _db.Categories.FindAsync(req.ParentCategoryID.Value);
                if (parent == null)
                    return Json(new { success = false, message = "Батьківська категорія не знайдена" });

                if (parent.ParentCategoryID != null)
                    return Json(new { success = false, message = "Не можна створити більше двох рівнів вкладеності" });
            }

            // Перевірка дублікату назви на тому самому рівні
            var duplicate = await _db.Categories.AnyAsync(c =>
                c.Name == req.Name.Trim() &&
                c.ParentCategoryID == req.ParentCategoryID &&
                (!req.CategoryID.HasValue || c.CategoryID != req.CategoryID.Value));

            if (duplicate)
                return Json(new { success = false, message = "Категорія з такою назвою вже існує на цьому рівні" });

            if (req.CategoryID.HasValue)
            {
                var cat = await _db.Categories
                    .Include(c => c.InverseParentCategory)
                    .FirstOrDefaultAsync(c => c.CategoryID == req.CategoryID.Value);

                if (cat == null)
                    return Json(new { success = false, message = "Категорію не знайдено" });

                // Якщо є діти — не можна призначати батька
                if (cat.InverseParentCategory.Any() && req.ParentCategoryID.HasValue)
                    return Json(new { success = false, message = "Категорія має підкатегорії — не можна призначити батьківську" });

                cat.Name = req.Name.Trim();
                cat.ParentCategoryID = req.ParentCategoryID;
                cat.IsActive = req.IsActive;
            }
            else
            {
                _db.Categories.Add(new Category
                {
                    Name = req.Name.Trim(),
                    ParentCategoryID = req.ParentCategoryID,
                    IsActive = req.IsActive
                });
            }

            await _db.SaveChangesAsync();
            return Json(new { success = true });
        }

        // ── Видалити категорію ───────────────────────────────────────────────────
        [HttpPost]
        public async Task<IActionResult> DeleteCategory([FromBody] DeleteCategoryRequest req)
        {
            var cat = await _db.Categories
                .Include(c => c.InverseParentCategory)
                .Include(c => c.Products)
                .FirstOrDefaultAsync(c => c.CategoryID == req.CategoryID);

            if (cat == null)
                return Json(new { success = false, message = "Категорію не знайдено" });

            if (cat.InverseParentCategory.Any())
                return Json(new { success = false, message = "Категорія має підкатегорії" });

            if (cat.Products.Any())
                return Json(new { success = false, message = $"Категорія містить {cat.Products.Count} товарів" });

            _db.Categories.Remove(cat);
            await _db.SaveChangesAsync();

            return Json(new { success = true });
        }

        // ── Toggle IsActive ──────────────────────────────────────────────────────
        [HttpPost]
        public async Task<IActionResult> ToggleCategoryActive([FromBody] ToggleCategoryRequest req)
        {
            var cat = await _db.Categories
                .Include(c => c.InverseParentCategory)
                .FirstOrDefaultAsync(c => c.CategoryID == req.CategoryID);

            if (cat == null)
                return Json(new { success = false, message = "Категорію не знайдено" });

            cat.IsActive = req.IsActive;

            if (!req.IsActive && cat.InverseParentCategory.Any())
            {
                // Деактивуємо всі підкатегорії
                foreach (var child in cat.InverseParentCategory)
                    child.IsActive = false;
            }
            else if (req.IsActive && cat.ParentCategoryID.HasValue)
            {
                // Активуємо батька якщо активують дитину
                var parent = await _db.Categories.FindAsync(cat.ParentCategoryID.Value);
                if (parent != null) parent.IsActive = true;
            }

            await _db.SaveChangesAsync();
            return Json(new { success = true });
        }
        #endregion

    }
}