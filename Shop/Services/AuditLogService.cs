// ══════════════════════════════════════════════════════════════════
//  Services/AuditLogService.cs
// ══════════════════════════════════════════════════════════════════
using Microsoft.AspNetCore.Hosting;
using Microsoft.CodeAnalysis.Scripting;
using Microsoft.IdentityModel.Tokens;
using Shop.Data;
using Shop.Data.Models;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace Shop.Services;

public class AuditLogService
{
    private readonly IWebHostEnvironment _env;

    public AuditLogService(IWebHostEnvironment env)
    {
        _env = env;
    }

    public async Task LogAsync(string action, string identifier, string? ip = null, string? details = null)
    {
        // action: "login" | "logout"
        var date = DateTime.Now;
        var dir = Path.Combine(_env.WebRootPath, "log");
        Directory.CreateDirectory(dir);

        var fileName = $"{action}_{date:dd.MM.yyyy}.txt";
        var filePath = Path.Combine(dir, fileName);

        var line = $"[{date:HH:mm:ss}] {identifier} | IP: {ip ?? "unknown"}";
        if (!string.IsNullOrEmpty(details))
            line += $" | {details}";
        line += Environment.NewLine;

        await File.AppendAllTextAsync(filePath, line);
    }
}