using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shop.Data;
using Shop.Data.Models;
using Shop.Services;
using System.Security.Claims;

namespace Shop.Controllers;

[Authorize]
public class AccountController : Controller
{
    private readonly eComerceDbContext _db;
    private readonly TelegramAuthService _telegram;
    private readonly IWebHostEnvironment _env;
    private readonly AuthService _auth;
    private readonly ISmsService _sms;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
        AuthService auth,
        ILogger<AccountController> logger,
        TelegramAuthService telegram,
        ISmsService sms,
        eComerceDbContext db,
        IWebHostEnvironment env)
    {
        _logger = logger;
        _telegram = telegram;
        _sms = sms;
        _auth = auth;
        _db = db;
        _env = env;
    }

    private int CurrentUserId =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // ── GET /Account ──────────────────────────────────────────────
    public async Task<IActionResult> Index(string tab = "profile")
    {
        var user = await _db.Users
            .Include(u => u.Roles)
            .FirstOrDefaultAsync(u => u.UserID == CurrentUserId);
        if (user == null) return RedirectToAction("Logout", "Auth");
        ViewBag.ActiveTab = tab;
        return View(user);
    }

    // ── GET /Account/GetCurrentUser ───────────────────────────────
    [HttpGet]
    public async Task<IActionResult> GetCurrentUser()
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.UserID == CurrentUserId);
        if (user == null) return Unauthorized();
        return Json(new
        {
            firstName = user.FirstName,
            lastName = user.LastName,
            email = user.Email,
            phoneNumber = user.PhoneNumber,
            telegramUsername = user.TelegramUsername,
            isEmailConfirmed = user.IsEmailConfirmed,
            isPhoneConfirmed = user.IsPhoneConfirmed,
            createdAt = user.CreatedAt,
            lastLoginAt = user.LastLoginAt
        });
    }

    // ── POST /Account/UpdateProfile ───────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProfile(string? firstName, string? lastName)
    {
        var user = await _db.Users.FindAsync(CurrentUserId);
        if (user == null) return NotFound();
        if (!string.IsNullOrWhiteSpace(firstName)) user.FirstName = firstName.Trim();
        user.LastName = lastName?.Trim();
        await _db.SaveChangesAsync();
        return Json(new { success = true });
    }

    // ════════════════════════════════════════════════════════════
    //  ПРИВ'ЯЗКА КОНТАКТІВ
    // ════════════════════════════════════════════════════════════

    [HttpPost]
    public async Task<IActionResult> SendContactCode([FromBody] ChangeContactRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Value))
            return Json(new { success = false, error = "Порожнє значення" });

        var value = req.Value.Trim();

        if (req.Type == "phone")
        {
            if (await _db.Users.AnyAsync(u => u.UserID != CurrentUserId && u.PhoneNumber == value))
                return Json(new { success = false, error = "Цей номер вже використовується" });
        }
        else if (req.Type == "email")
        {
            var normalized = value.ToLower();
            if (await _db.Users.AnyAsync(u => u.UserID != CurrentUserId && u.Email == normalized))
                return Json(new { success = false, error = "Цей email вже використовується" });
        }
        else
        {
            return Json(new { success = false, error = "Невідомий тип" });
        }

        var purpose = $"change_{req.Type}";
        var code = await _auth.GenerateVerificationCodeAsync(CurrentUserId, purpose, req.Type);

        string? stubCode = null;
        string channel = req.Type;

        if (req.Type == "phone")
        {
            var user = await _db.Users.FindAsync(CurrentUserId);
            // Telegram якщо підключений, інакше SMS на новий номер
            channel = await _telegram.SendCodeAsync(user!.TelegramChatId, value, code);
            if (channel == "sms" && _sms is StubSmsService stub)
                stubCode = stub.LastSentCode;
        }
        else // email
        {
            // Заглушка — повертаємо код напряму поки немає email-сервісу
            _logger.LogWarning("[EMAIL STUB] Change email to: {Email} | Code: {Code}", value, code);
            stubCode = code;
            channel = "email_stub";
        }

        return Json(new { success = true, stubCode, channel });
    }

    [HttpPost]
    public async Task<IActionResult> VerifyContactCode([FromBody] VerifyContactRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Value) || string.IsNullOrWhiteSpace(req.Code))
            return Json(new { success = false, error = "Невірні дані" });

        var purpose = $"change_{req.Type}";
        var valid = await _auth.VerifyCodeAsync(CurrentUserId, req.Code.Trim(), purpose);

        if (!valid)
            return Json(new { success = false, error = "Невірний або застарілий код" });

        var user = await _db.Users.FindAsync(CurrentUserId);
        if (user == null) return Unauthorized();

        if (req.Type == "phone")
        {
            user.PhoneNumber = req.Value.Trim();
            user.IsPhoneConfirmed = true;
        }
        else
        {
            user.Email = req.Value.Trim().ToLower();
            user.IsEmailConfirmed = true;
        }

        await _db.SaveChangesAsync();
        return Json(new { success = true });
    }

    [HttpPost]
    public async Task<IActionResult> UnlinkContact([FromBody] UnlinkContactRequest req)
    {
        var user = await _db.Users.FindAsync(CurrentUserId);
        if (user == null) return Unauthorized();

        var hasOther = req.Type == "phone"
            ? !string.IsNullOrEmpty(user.Email) || user.TelegramChatId.HasValue
            : !string.IsNullOrEmpty(user.PhoneNumber) || user.TelegramChatId.HasValue;

        if (!hasOther)
            return Json(new { success = false, error = "Не можна відв'язати єдиний спосіб входу" });

        if (req.Type == "phone")
        {
            user.PhoneNumber = null;
            user.IsPhoneConfirmed = false;
        }
        else if (req.Type == "email")
        {
            user.Email = null;
            user.IsEmailConfirmed = false;
        }
        else if (req.Type == "telegram")
        {
            user.TelegramChatId = null;
            user.TelegramUsername = null;
        }

        await _db.SaveChangesAsync();
        return Json(new { success = true });
    }

    // ════════════════════════════════════════════════════════════
    //  УЛЮБЛЕНЦІ
    // ════════════════════════════════════════════════════════════

    [HttpGet]
    public async Task<IActionResult> GetPets()
    {
        var pets = await _db.Pets
            .Where(p => p.UserID == CurrentUserId && p.IsActive)
            .OrderBy(p => p.CreatedAt)
            .Select(p => new
            {
                p.PetID,
                p.Name,
                p.Species,
                p.SpeciesCustom,
                p.Breed,
                p.BirthDate,
                p.Gender,
                p.WeightKg,
                p.PhotoUrl,
                p.Notes,
                p.NotesAiSummary,
                p.CreatedAt
            })
            .ToListAsync();
        return Json(pets);
    }

    // Заміни метод SavePet в AccountController.cs

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SavePet(
        int? petId, string name, string species, string? speciesCustom,
        string? breed, DateOnly? birthDate, string? gender,
        decimal? weightKg, string? notes, IFormFile? photo, bool removePhoto = false)
    {
        Pet? pet;
        if (petId.HasValue)
        {
            pet = await _db.Pets.FirstOrDefaultAsync(p => p.PetID == petId && p.UserID == CurrentUserId);
            if (pet == null) return NotFound();
            pet.UpdatedAt = DateTime.Now;
        }
        else
        {
            pet = new Pet { UserID = CurrentUserId };
            _db.Pets.Add(pet);
        }

        pet.Name = name.Trim();
        pet.Species = species;
        pet.SpeciesCustom = speciesCustom?.Trim();
        pet.Breed = breed?.Trim();
        pet.BirthDate = birthDate;
        pet.Gender = gender;
        pet.WeightKg = weightKg;
        pet.Notes = notes?.Trim();
        pet.IsActive = true;

        // Видалення фото
        if (removePhoto && !string.IsNullOrEmpty(pet.PhotoUrl))
        {
            var oldPath = Path.Combine(_env.WebRootPath, pet.PhotoUrl.TrimStart('/'));
            if (System.IO.File.Exists(oldPath)) System.IO.File.Delete(oldPath);
            pet.PhotoUrl = null;
        }

        // Нове фото (якщо є — перезаписує)
        if (photo != null && photo.Length > 0)
        {
            var ext = Path.GetExtension(photo.FileName).ToLower();
            var allowed = new[] { ".jpg", ".jpeg", ".png", ".webp" };
            if (!allowed.Contains(ext))
                return Json(new { success = false, error = "Невірний формат фото" });

            var dir = Path.Combine(_env.WebRootPath, "pets");
            Directory.CreateDirectory(dir);
            var fileName = $"{Guid.NewGuid()}{ext}";
            await using var stream = System.IO.File.Create(Path.Combine(dir, fileName));
            await photo.CopyToAsync(stream);

            // Видаляємо старе якщо ще не видалили
            if (!string.IsNullOrEmpty(pet.PhotoUrl))
            {
                var oldPath = Path.Combine(_env.WebRootPath, pet.PhotoUrl.TrimStart('/'));
                if (System.IO.File.Exists(oldPath)) System.IO.File.Delete(oldPath);
            }
            pet.PhotoUrl = "/pets/" + fileName;
        }

        await _db.SaveChangesAsync();
        return Json(new { success = true, petId = pet.PetID });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePet(int petId)
    {
        var pet = await _db.Pets.FirstOrDefaultAsync(p => p.PetID == petId && p.UserID == CurrentUserId);
        if (pet == null) return NotFound();
        pet.IsActive = false;
        await _db.SaveChangesAsync();
        return Json(new { success = true });
    }

    // ════════════════════════════════════════════════════════════
    //  БЕЗПЕКА
    // ════════════════════════════════════════════════════════════

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(
        string currentPassword, string newPassword, string confirmPassword)
    {
        if (newPassword != confirmPassword)
            return Json(new { success = false, error = "Паролі не збігаються" });
        if (newPassword.Length < 8)
            return Json(new { success = false, error = "Мінімум 8 символів" });

        var user = await _db.Users.FindAsync(CurrentUserId);
        if (user == null) return Unauthorized();

        if (string.IsNullOrEmpty(user.PasswordHash) ||
            !BCrypt.Net.BCrypt.Verify(currentPassword, user.PasswordHash))
            return Json(new { success = false, error = "Невірний поточний пароль" });

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword, 12);
        await _db.SaveChangesAsync();
        return Json(new { success = true });
    }

    // ── DTOs ──────────────────────────────────────────────────────
    public record ChangeContactRequest(string Type, string Value);
    public record VerifyContactRequest(string Type, string Value, string Code);
    public record UnlinkContactRequest(string Type);

    // Заміни GetAddresses і додай методи в AccountController.cs

    [HttpGet]
    public async Task<IActionResult> GetAddresses()
    {
        var addresses = await _db.UserAddresses
            .Where(a => a.UserID == CurrentUserId)
            .OrderByDescending(a => a.IsDefault)
            .ThenByDescending(a => a.CreatedAt)
            .Select(a => new
            {
                a.AddressID,
                a.City,
                a.Street,
                a.Building,
                a.IsDefault
            })
            .ToListAsync();
        return Json(addresses);
    }
    [HttpGet]
    public async Task<IActionResult> GetOrders()
    {
        var orders = await _db.Orders
            .Where(o => o.UserID == CurrentUserId)
            .OrderByDescending(o => o.CreatedAt)
            .Select(o => new
            {
                o.OrderID,
                o.OrderNumber,
                o.Status,
                o.Total,
                o.CreatedAt,
                itemsCount = o.OrderItems.Count
            })
            .ToListAsync();
        return Json(orders);
    }
    [HttpPost]
    public async Task<IActionResult> SaveAddress([FromBody] SaveAddressRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.City) ||
            string.IsNullOrWhiteSpace(req.Street) ||
            string.IsNullOrWhiteSpace(req.Building))
            return Json(new { success = false, error = "Заповніть всі поля" });

        UserAddress? address;
        if (req.AddressID.HasValue)
        {
            address = await _db.UserAddresses
                .FirstOrDefaultAsync(a => a.AddressID == req.AddressID && a.UserID == CurrentUserId);
            if(address == null)
                return NotFound();
        }
        else
        {
            address = new UserAddress { UserID = CurrentUserId };
            _db.UserAddresses.Add(address);
        }

        address.City = req.City.Trim();
        address.Street = req.Street.Trim();
        address.Building = req.Building.Trim();

        // Якщо це перша адреса — робимо її дефолтною
        if (!await _db.UserAddresses.AnyAsync(a => a.UserID == CurrentUserId && a.AddressID != address.AddressID))
            address.IsDefault = true;

        await _db.SaveChangesAsync();
        return Json(new { success = true, addressId = address.AddressID });
    }

    [HttpPost]
    public async Task<IActionResult> DeleteAddress([FromBody] DeleteAddressRequest req)
    {
        var address = await _db.UserAddresses
            .FirstOrDefaultAsync(a => a.AddressID == req.AddressID && a.UserID == CurrentUserId);
        if (address == null) return NotFound();

        _db.UserAddresses.Remove(address);
        await _db.SaveChangesAsync();

        // Якщо видалили дефолтну — призначаємо нову
        if (address.IsDefault)
        {
            var next = await _db.UserAddresses
                .Where(a => a.UserID == CurrentUserId)
                .OrderByDescending(a => a.CreatedAt)
                .FirstOrDefaultAsync();
            if (next != null) { next.IsDefault = true; await _db.SaveChangesAsync(); }
        }

        return Json(new { success = true });
    }

    [HttpPost]
    public async Task<IActionResult> SetDefaultAddress([FromBody] DeleteAddressRequest req)
    {
        var addresses = await _db.UserAddresses
            .Where(a => a.UserID == CurrentUserId)
            .ToListAsync();

        foreach (var a in addresses)
            a.IsDefault = a.AddressID == req.AddressID;

        await _db.SaveChangesAsync();
        return Json(new { success = true });
    }

    // DTOs
    public record SaveAddressRequest(int? AddressID, string City, string Street, string Building);
    public record DeleteAddressRequest(int AddressID);
}