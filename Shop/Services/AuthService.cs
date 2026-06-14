using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Shop.Data;
using Shop.Data.Models;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace Shop.Services;

public class AuthService
{
    private readonly eComerceDbContext _db;
    private readonly IConfiguration _config;
    private readonly ILogger<AuthService> _logger;

    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutWindow = TimeSpan.FromMinutes(15);

    public AuthService(eComerceDbContext db, IConfiguration config, ILogger<AuthService> logger)
    {
        _db = db;
        _config = config;
        _logger = logger;
    }

    // ═══════════════════════════════════════════════════════════════
    //  ПАРОЛЬ
    // ═══════════════════════════════════════════════════════════════

    public string HashPassword(string password)
        => BCrypt.Net.BCrypt.HashPassword(password, workFactor: 12);

    public bool VerifyPassword(string password, string hash)
        => BCrypt.Net.BCrypt.Verify(password, hash);

    // ═══════════════════════════════════════════════════════════════
    //  РЕЄСТРАЦІЯ
    // ═══════════════════════════════════════════════════════════════

    public async Task<(bool Success, string Error, User? User)> RegisterAsync(
        string? email, string? phone, string password, string? firstName, string? lastName)
    {
        if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(phone))
            return (false, "Необхідно вказати email або номер телефону", null);

        if (string.IsNullOrWhiteSpace(firstName))
            return (false, "Ім'я є обов'язковим", null);

        if (password.Length < 8)
            return (false, "Пароль має бути мінімум 8 символів", null);

        // Перевірка унікальності (на випадок race condition)
        if (!string.IsNullOrWhiteSpace(email) &&
            await _db.Users.AnyAsync(u => u.Email == email.ToLower().Trim()))
            return (false, "Цей email вже зареєстровано", null);

        if (!string.IsNullOrWhiteSpace(phone) &&
            await _db.Users.AnyAsync(u => u.PhoneNumber == phone.Trim()))
            return (false, "Цей номер телефону вже зареєстровано", null);

        var userRole = await _db.Roles.FirstOrDefaultAsync(r => r.Name == "User");

        var user = new User
        {
            Email = email?.ToLower().Trim(),
            PhoneNumber = phone?.Trim(),
            PasswordHash = HashPassword(password),
            FirstName = firstName?.Trim(),
            LastName = lastName?.Trim(),
            IsEmailConfirmed = email != null,
            IsPhoneConfirmed = phone != null,
            IsActive = true
        };

        if (userRole != null)
            user.Roles.Add(userRole);

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        return (true, "", user);
    }

    // ═══════════════════════════════════════════════════════════════
    //  ПОШУК КОРИСТУВАЧА
    // ═══════════════════════════════════════════════════════════════

    public async Task<User?> FindByEmailOrPhoneAsync(string identifier)
    {
        identifier = identifier.Trim().ToLower();
        return await _db.Users
            .Include(u => u.Roles)
            .FirstOrDefaultAsync(u =>
                (u.Email != null && u.Email == identifier) ||
                (u.PhoneNumber != null && u.PhoneNumber == identifier));
    }

    public async Task<User?> GetByIdWithRolesAsync(int userId)
        => await _db.Users
            .Include(u => u.Roles)
            .FirstOrDefaultAsync(u => u.UserID == userId);

    // ═══════════════════════════════════════════════════════════════
    //  БРУТФОРС-ЗАХИСТ
    // ═══════════════════════════════════════════════════════════════

    public async Task<bool> IsLockedOutAsync(string identifier)
    {
        var since = DateTime.UtcNow - LockoutWindow;
        var failCount = await _db.LoginAttempts
            .CountAsync(a => a.Identifier == identifier && !a.IsSuccess && a.AttemptedAt > since);
        return failCount >= MaxFailedAttempts;
    }

    public async Task RecordAttemptAsync(string identifier, bool success, string? ip)
    {
        _db.LoginAttempts.Add(new LoginAttempt
        {
            Identifier = identifier,
            IsSuccess = success,
            IpAddress = ip,
            AttemptedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
    }

    // ═══════════════════════════════════════════════════════════════
    //  КОДИ ВЕРИФІКАЦІЇ  (2FA, підтвердження телефону та email)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Генерує 6-значний код для вказаного purpose.
    /// Purpose: "login_2fa" | "phone_confirm" | "email_confirm"
    /// Channel: "sms" | "telegram" | "email"
    /// </summary>
    public async Task<string> GenerateVerificationCodeAsync(int userId, string purpose, string channel)
    {
        // Інвалідуємо старі невикористані коди для цього purpose
        var old = await _db.VerificationCodes
            .Where(c => c.UserID == userId && c.Purpose == purpose && c.UsedAt == null)
            .ToListAsync();
        _db.VerificationCodes.RemoveRange(old);

        var code = Random.Shared.Next(100000, 999999).ToString();

        _db.VerificationCodes.Add(new VerificationCode
        {
            UserID = userId,
            Code = code,
            Purpose = purpose,
            Channel = channel,
            ExpiresAt = DateTime.UtcNow.AddMinutes(5)
        });

        await _db.SaveChangesAsync();
        return code;
    }

    /// <summary>
    /// Перевіряє код і позначає його як використаний.
    /// </summary>
    public async Task<bool> VerifyCodeAsync(int userId, string code, string purpose)
    {
        var record = await _db.VerificationCodes
            .FirstOrDefaultAsync(c =>
                c.UserID == userId &&
                c.Code == code &&
                c.Purpose == purpose &&
                c.UsedAt == null &&
                c.ExpiresAt > DateTime.UtcNow);

        if (record == null) return false;

        record.UsedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return true;
    }

    // ═══════════════════════════════════════════════════════════════
    //  JWT
    // ═══════════════════════════════════════════════════════════════

    public string GenerateAccessToken(User user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserID.ToString()),
            new(ClaimTypes.Email,          user.Email ?? ""),
            new(ClaimTypes.Name,           $"{user.FirstName} {user.LastName}".Trim())
        };
        claims.AddRange(user.Roles.Select(r => new Claim(ClaimTypes.Role, r.Name)));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Secret"]!));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(
                                    int.Parse(_config["Jwt:AccessTokenMinutes"] ?? "60")),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    // ═══════════════════════════════════════════════════════════════
    //  REFRESH TOKENS
    // ═══════════════════════════════════════════════════════════════

    public async Task<RefreshToken> GenerateRefreshTokenAsync(int userId, string? ip, string? userAgent)
    {
        var token = new RefreshToken
        {
            UserID = userId,
            Token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64)),
            ExpiresAt = DateTime.UtcNow.AddDays(90),
            IpAddress = ip,
            UserAgent = userAgent
        };
        _db.RefreshTokens.Add(token);
        await _db.SaveChangesAsync();
        return token;
    }

    public async Task<RefreshToken?> GetValidRefreshTokenAsync(string token)
        => await _db.RefreshTokens
            .Include(t => t.User).ThenInclude(u => u.Roles)
            .FirstOrDefaultAsync(t =>
                t.Token == token &&
                t.RevokedAt == null &&
                t.ExpiresAt > DateTime.UtcNow);

    public async Task RevokeRefreshTokenAsync(string token)
    {
        var rt = await _db.RefreshTokens.FirstOrDefaultAsync(t => t.Token == token);
        if (rt != null)
        {
            rt.RevokedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }
    }

    public async Task RevokeAllUserRefreshTokensAsync(int userId)
    {
        var tokens = await _db.RefreshTokens
            .Where(t => t.UserID == userId && t.RevokedAt == null)
            .ToListAsync();
        foreach (var t in tokens)
            t.RevokedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
    }
}