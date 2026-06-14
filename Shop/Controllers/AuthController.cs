// Controllers/AuthController.cs
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shop.Data.Models;
using Shop.Services;

namespace Shop.Controllers;

public class AuthController : Controller
{
    private readonly AuthService _auth;
    private readonly TelegramAuthService _telegram;
    private readonly ISmsService _sms;
    private readonly AuditLogService _audit;
    private readonly ILogger<AuthController> _logger;
    private readonly Shop.Data.eComerceDbContext _db;

    private const string PendingUserIdKey = "auth_pending_user_id";
    private const string PendingChannelKey = "auth_pending_channel";

    public record SendCodeRequest(string Type, string Value);
    public record VerifyCodeRequest(string Type, string Value, string Code);

    public AuthController(
        AuthService auth,
        TelegramAuthService telegram,
        ISmsService sms,
        AuditLogService audit,
        ILogger<AuthController> logger,
        Shop.Data.eComerceDbContext db)
    {
        _auth = auth;
        _telegram = telegram;
        _sms = sms;
        _audit = audit;
        _logger = logger;
        _db = db;
    }

    // ─── GET /Auth/Login ─────────────────────────────────────────
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewBag.ReturnUrl = returnUrl;
        return View();
    }

    // ─── POST /Auth/Login ────────────────────────────────────────
    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(string identifier, string password, string? returnUrl = null)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();

        // Брутфорс-защита
        if (await _auth.IsLockedOutAsync(identifier))
        {
            ViewBag.Error = "Забагато спроб. Зачекайте 15 хвилин.";
            return View();
        }

        identifier = identifier.Replace(" ", "");
        var user = await _auth.FindByEmailOrPhoneAsync(identifier);
        if (user == null || !user.IsActive || string.IsNullOrEmpty(user.PasswordHash) ||
            !_auth.VerifyPassword(password, user.PasswordHash!))
        {
            await _auth.RecordAttemptAsync(identifier, false, ip);
            ViewBag.Error = "Невірний логін або пароль";
            return View();
        }

        await _auth.RecordAttemptAsync(identifier, true, ip);

        // Генерируем и отправляем 2FA код
        var code = await _auth.GenerateVerificationCodeAsync(user.UserID, "login_2fa", "");
        var channel = await _telegram.SendCodeAsync(user.TelegramChatId, user.PhoneNumber, code);

        // Сохраняем в сессии кому ждать подтверждения
        HttpContext.Session.SetInt32(PendingUserIdKey, user.UserID);
        HttpContext.Session.SetString(PendingChannelKey, channel);

        // ЗАГЛУШКА: если SMS — возвращаем код на страницу для тестирования
        string? stubCode = null;
        if (channel == "sms" && _sms is StubSmsService stub)
            stubCode = stub.LastSentCode;

        TempData["2fa_channel"] = channel;
        TempData["2fa_stub_code"] = stubCode;   // null в production
        TempData["2fa_returnUrl"] = returnUrl;

        return RedirectToAction(nameof(Verify2Fa));
    }

    // ─── GET /Auth/Verify2Fa ─────────────────────────────────────
    [AllowAnonymous]
    public IActionResult Verify2Fa()
    {
        if (HttpContext.Session.GetInt32(PendingUserIdKey) == null)
            return RedirectToAction(nameof(Login));

        ViewBag.Channel = TempData["2fa_channel"];
        ViewBag.StubCode = TempData["2fa_stub_code"];   // только в dev-заглушке
        ViewBag.ReturnUrl = TempData["2fa_returnUrl"];
        return View();
    }

    // ─── POST /Auth/Verify2Fa ────────────────────────────────────
    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Verify2Fa(string code, string? returnUrl = null)
    {
        var userId = HttpContext.Session.GetInt32(PendingUserIdKey);
        if (userId == null) return RedirectToAction(nameof(Login));

        var valid = await _auth.VerifyCodeAsync(userId.Value, code.Trim(), "login_2fa"); if (!valid)
        {
            ViewBag.Error = "Невірний або засторілий код";
            ViewBag.Channel = HttpContext.Session.GetString(PendingChannelKey);
            return View();
        }

        // Загружаем пользователя и выдаём токены
        var user = await GetUserWithRolesAsync(userId.Value);
        if (user == null) return RedirectToAction(nameof(Login));

        HttpContext.Session.Remove(PendingUserIdKey);
        HttpContext.Session.Remove(PendingChannelKey);

        var accessToken = _auth.GenerateAccessToken(user);
        var refreshToken = await _auth.GenerateRefreshTokenAsync(
            user.UserID,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString());

        user.LastLoginAt = DateTime.UtcNow;
        // (сохраняется при следующем SaveChanges или можно добавить явно)

        // Кладём JWT в cookie (httpOnly)
        SetTokenCookies(accessToken, refreshToken.Token);

        await _audit.LogAsync("login", user.Email ?? user.PhoneNumber ?? $"uid:{user.UserID}",
            HttpContext.Connection.RemoteIpAddress?.ToString());

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction("Index", "Shop");
    }

    // ─── POST /Auth/RefreshToken ─────────────────────────────────
    [HttpPost, AllowAnonymous]
    public async Task<IActionResult> RefreshToken()
    {
        var refreshTokenValue = Request.Cookies["refresh_token"];
        if (string.IsNullOrEmpty(refreshTokenValue))
            return Unauthorized();

        var rt = await _auth.GetValidRefreshTokenAsync(refreshTokenValue);
        if (rt == null)
        {
            ClearTokenCookies();
            return Unauthorized();
        }

        await _auth.RevokeRefreshTokenAsync(refreshTokenValue);

        var newAccess = _auth.GenerateAccessToken(rt.User);
        var newRefresh = await _auth.GenerateRefreshTokenAsync(
            rt.UserID,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString());

        SetTokenCookies(newAccess, newRefresh.Token);
        return Ok(new { accessToken = newAccess });
    }

    // ─── GET /Auth/Register ──────────────────────────────────────
    [AllowAnonymous]
    public IActionResult Register() => View();


    // ─── POST /Auth/Logout ───────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        var refreshToken = Request.Cookies["refresh_token"];
        if (!string.IsNullOrEmpty(refreshToken))
            await _auth.RevokeRefreshTokenAsync(refreshToken);

        var userIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        var email = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value;

        ClearTokenCookies();
        HttpContext.Session.Clear();

        await _audit.LogAsync("logout", email ?? userIdStr ?? "unknown",
            HttpContext.Connection.RemoteIpAddress?.ToString());

        return RedirectToAction(nameof(Login));
    }

    // ─── Google OAuth (заглушка — endpoints для будущей реализации)
    [AllowAnonymous]
    public IActionResult GoogleLogin()
    {
        // TODO: подключить после настройки Google Cloud Console
        // Инструкция в GoogleOAuth_setup.md
        TempData["Error"] = "Google OAuth поки ще не налаштований";
        return RedirectToAction(nameof(Login));
    }

    // ─── Helpers ─────────────────────────────────────────────────
    private void SetTokenCookies(string accessToken, string refreshToken)
    {
        var accessOpts = new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Expires = DateTimeOffset.UtcNow.AddMinutes(60)
        };
        var refreshOpts = new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Expires = DateTimeOffset.UtcNow.AddDays(90)
        };

        Response.Cookies.Append("access_token", accessToken, accessOpts);
        Response.Cookies.Append("refresh_token", refreshToken, refreshOpts);
    }

    private void ClearTokenCookies()
    {
        Response.Cookies.Delete("access_token");
        Response.Cookies.Delete("refresh_token");
    }

    private async Task<User?> GetUserWithRolesAsync(int userId)
    => await _db.Users
        .Include(u => u.Roles)
        .FirstOrDefaultAsync(u => u.UserID == userId);

    // ── GET /Auth/VerifyPhone ─────────────────────────────────────────
    [AllowAnonymous]
    public IActionResult VerifyPhone()
    {
        if (HttpContext.Session.GetInt32("confirm_user_id") == null)
            return RedirectToAction(nameof(Register));

        ViewBag.Phone = TempData["confirm_phone"];
        ViewBag.StubCode = TempData["phone_stub_code"];
        TempData.Keep("confirm_email");
        TempData.Keep("email_stub_code");
        return View();
    }

    // ── POST /Auth/VerifyPhone ────────────────────────────────────────
    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyPhone(string code)
    {
        var userId = HttpContext.Session.GetInt32("confirm_user_id");
        if (userId == null) return RedirectToAction(nameof(Register));

        var valid = await _auth.VerifyCodeAsync(userId.Value, code.Trim(), "phone_confirm");
        if (!valid)
        {
            ViewBag.Error = "Невірний або застарілий код";
            ViewBag.Phone = TempData["confirm_phone"];
            ViewBag.StubCode = TempData["phone_stub_code"];
            TempData.Keep("confirm_email");
            TempData.Keep("email_stub_code");
            return View();
        }

        // Позначаємо телефон як підтверджений
        var user = await _db.Users.FindAsync(userId.Value);
        if (user != null) { user.IsPhoneConfirmed = true; await _db.SaveChangesAsync(); }

        TempData["confirm_email"] = TempData["confirm_email"];
        TempData["email_stub_code"] = TempData["email_stub_code"];

        return RedirectToAction(nameof(VerifyEmail));
    }

    // ── GET /Auth/VerifyEmail ─────────────────────────────────────────
    [AllowAnonymous]
    public IActionResult VerifyEmail()
    {
        if (HttpContext.Session.GetInt32("confirm_user_id") == null)
            return RedirectToAction(nameof(Register));

        ViewBag.Email = TempData["confirm_email"];
        ViewBag.StubCode = TempData["email_stub_code"];
        return View();
    }

    // ── POST /Auth/VerifyEmail ────────────────────────────────────────
    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyEmail(string code)
    {
        var userId = HttpContext.Session.GetInt32("confirm_user_id");
        if (userId == null) return RedirectToAction(nameof(Register));

        var valid = await _auth.VerifyCodeAsync(userId.Value, code.Trim(), "email_confirm");
        if (!valid)
        {
            ViewBag.Error = "Невірний або застарілий код";
            ViewBag.Email = TempData["confirm_email"];
            ViewBag.StubCode = TempData["email_stub_code"];
            return View();
        }

        var user = await _db.Users.FindAsync(userId.Value);
        if (user != null) { user.IsEmailConfirmed = true; await _db.SaveChangesAsync(); }

        HttpContext.Session.Remove("confirm_user_id");

        TempData["Success"] = "Реєстрацію завершено! Увійдіть у свій акаунт.";
        return RedirectToAction(nameof(Login));
    }

    // ── POST /Auth/ResendPhoneCode ────────────────────────────────────
    [HttpPost, AllowAnonymous]
    public async Task<IActionResult> ResendPhoneCode()
    {
        var userId = HttpContext.Session.GetInt32("confirm_user_id");
        if (userId == null) return BadRequest();

        var user = await _db.Users.FindAsync(userId.Value);
        if (user == null) return BadRequest();

        var code = await _auth.GenerateVerificationCodeAsync(userId.Value, "phone_confirm", "sms");
        await _sms.SendCodeAsync(user.PhoneNumber!, code);

        TempData["phone_stub_code"] = (_sms is StubSmsService stub) ? stub.LastSentCode : null;
        return Ok();
    }

    // ── POST /Auth/ResendEmailCode ────────────────────────────────────
    [HttpPost, AllowAnonymous]
    public async Task<IActionResult> ResendEmailCode()
    {
        var userId = HttpContext.Session.GetInt32("confirm_user_id");
        if (userId == null) return BadRequest();

        var user = await _db.Users.FindAsync(userId.Value);
        if (user == null) return BadRequest();

        var code = await _auth.GenerateVerificationCodeAsync(userId.Value, "email_confirm", "email");
        _logger.LogWarning("[EMAIL STUB] To: {Email} | Code: {Code}", user.Email, code);

        TempData["email_stub_code"] = code;
        return Ok();
    }
    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> SendVerificationCode([FromBody] SendCodeRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Value))
            return Json(new { success = false, error = "Порожнє значення" });

        // Перевірка унікальності ще до надсилання коду
        if (req.Type == "phone")
        {
            var phone = req.Value.Trim();
            if (await _db.Users.AnyAsync(u => u.PhoneNumber == phone))
                return Json(new { success = false, error = "Цей номер вже зареєстровано" });
        }
        else if (req.Type == "email")
        {
            var email = req.Value.ToLower().Trim();
            if (await _db.Users.AnyAsync(u => u.Email == email))
                return Json(new { success = false, error = "Цей email вже зареєстровано" });
        }
        else
        {
            return Json(new { success = false, error = "Невідомий тип" });
        }

        // Генеруємо тимчасовий userId для сесії (від'ємний щоб не плутати з реальним)
        var tempId = HttpContext.Session.GetInt32("reg_temp_id");
        if (tempId == null)
        {
            tempId = -Random.Shared.Next(1, 999999);
            HttpContext.Session.SetInt32("reg_temp_id", tempId.Value);
        }

        // Зберігаємо в сесії що саме верифікуємо
        HttpContext.Session.SetString("reg_" + req.Type, req.Value.Trim());

        // Генеруємо код і надсилаємо
        string? stubCode = null;
        if (req.Type == "phone")
        {
            var code = GenerateTempCode(tempId.Value, "reg_phone");
            await _sms.SendCodeAsync(req.Value.Trim(), code);
            if (_sms is StubSmsService stub) stubCode = stub.LastSentCode;
        }
        else
        {
            var code = GenerateTempCode(tempId.Value, "reg_email");
            // Email заглушка — логуємо
            _logger.LogWarning("[EMAIL STUB] To: {Email} | Code: {Code}", req.Value, code);
            stubCode = code; // показуємо на сторінці поки немає реального email-сервісу
        }

        return Json(new { success = true, stubCode });
    }


    // ── POST /Auth/VerifyRegistrationCode  (AJAX) ─────────────────────
    // Перевіряє код і зберігає результат в сесії. В БД ще нічого не пишемо.
    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public IActionResult VerifyRegistrationCode([FromBody] VerifyCodeRequest req)
    {
        var tempId = HttpContext.Session.GetInt32("reg_temp_id");
        if (tempId == null)
            return Json(new { success = false, error = "Сесія закінчилась, спробуйте ще раз" });

        var purpose = req.Type == "phone" ? "reg_phone" : "reg_email";
        var valid = ValidateTempCode(tempId.Value, purpose, req.Code.Trim());

        if (!valid)
            return Json(new { success = false, error = "Невірний або застарілий код" });

        // Позначаємо в сесії що цей контакт підтверджено
        HttpContext.Session.SetString("reg_verified_" + req.Type, "1");

        return Json(new { success = true });
    }


    // ── POST /Auth/Register  (фінальний сабміт) ───────────────────────
    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(
        string? email, string? phone,
        string password, string confirmPassword,
        string? firstName, string? lastName)
    {
        // Перевіряємо що хоча б один контакт верифіковано в сесії
        var phoneVerified = HttpContext.Session.GetString("reg_verified_phone") == "1";
        var emailVerified = HttpContext.Session.GetString("reg_verified_email") == "1";

        if (!phoneVerified && !emailVerified)
        {
            ViewBag.Error = "Підтвердіть хоча б один контакт (телефон або email)";
            return View();
        }

        if (string.IsNullOrWhiteSpace(firstName))
        {
            ViewBag.Error = "Ім'я є обов'язковим";
            return View();
        }

        if (password != confirmPassword)
        {
            ViewBag.Error = "Паролі не збігаються";
            return View();
        }

        if (password.Length < 8)
        {
            ViewBag.Error = "Пароль має бути мінімум 8 символів";
            return View();
        }

        // Беремо тільки верифіковані значення з сесії
        var verifiedPhone = phoneVerified ? HttpContext.Session.GetString("reg_phone") : null;
        var verifiedEmail = emailVerified ? HttpContext.Session.GetString("reg_email") : null;

        var (success, error, user) = await _auth.RegisterAsync(
            verifiedEmail, verifiedPhone, password, firstName, lastName);

        if (!success)
        {
            ViewBag.Error = error;
            return View();
        }

        // Чистимо сесію реєстрації
        foreach (var key in new[] { "reg_temp_id", "reg_phone", "reg_email",
                                 "reg_verified_phone", "reg_verified_email" })
            HttpContext.Session.Remove(key);
        TempData["Success"] = "Реєстрацію завершено! Увійдіть у свій акаунт.";
        return RedirectToAction(nameof(Login));
    }


    // ── Тимчасові коди (в пам'яті, без БД) ───────────────────────────
    // Зберігаємо в сесії: код + час закінчення
    private string GenerateTempCode(int tempId, string purpose)
    {
        var code = Random.Shared.Next(100000, 999999).ToString();
        var expires = DateTime.UtcNow.AddMinutes(5).Ticks.ToString();
        HttpContext.Session.SetString($"reg_code_{purpose}", code);
        HttpContext.Session.SetString($"reg_code_{purpose}_exp", expires);
        return code;
    }

    private bool ValidateTempCode(int tempId, string purpose, string inputCode)
    {
        var savedCode = HttpContext.Session.GetString($"reg_code_{purpose}");
        var expStr = HttpContext.Session.GetString($"reg_code_{purpose}_exp");

        if (savedCode == null || expStr == null) return false;
        if (!long.TryParse(expStr, out var expTicks)) return false;
        if (DateTime.UtcNow.Ticks > expTicks) return false;
        if (savedCode != inputCode) return false;

        // Інвалідуємо після використання
        HttpContext.Session.Remove($"reg_code_{purpose}");
        HttpContext.Session.Remove($"reg_code_{purpose}_exp");
        return true;
    }
}