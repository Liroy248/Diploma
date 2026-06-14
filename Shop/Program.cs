// ================================================================
//  Program.cs
// ================================================================
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Shop.Services;
using Shop.Data;
using Shop.Services;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// ?? MVC ??????????????????????????????????????????????????????????
builder.Services.AddControllersWithViews();

// ?? DbContext ?????????????????????????????????????????????????????
builder.Services.AddDbContext<eComerceDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// ?? Session ???????????????????????????????????????????????????????
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(o =>
{
    o.Cookie.HttpOnly = true;
    o.Cookie.IsEssential = true;
    o.IdleTimeout = TimeSpan.FromMinutes(10);
});

// ?? HttpClient ????????????????????????????????????????????????????
builder.Services.AddHttpClient("Telegram");

builder.Services.AddHttpClient<IAiClientService, AiClientService>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["AiApi:BaseUrl"]
                         ?? "https://localhost:7002/");
});

// ?? —ерв≥си ???????????????????????????????????????????????????????
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<TelegramAuthService>();
builder.Services.AddScoped<AuditLogService>();
builder.Services.AddSingleton<ISmsService, StubSmsService>();

// ?? JWT ???????????????????????????????????????????????????????????
var jwtSecret = builder.Configuration["Jwt:Secret"]
    ?? throw new InvalidOperationException("Jwt:Secret не налаштований в appsettings.json");

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
        ClockSkew = TimeSpan.Zero
    };

    options.Events = new JwtBearerEvents
    {
        // „итаЇмо JWT з httpOnly cookie
        OnMessageReceived = ctx =>
        {
            ctx.Token = ctx.Request.Cookies["access_token"];
            return Task.CompletedTask;
        },

        // якщо токен не пройшов Ч ред≥рект на лог≥н (т≥льки дл€ Razor Views)
        OnChallenge = ctx =>
        {
            ctx.HandleResponse();
            if (!ctx.Request.Path.StartsWithSegments("/api"))
            {
                ctx.Response.Redirect($"/Auth/Login?returnUrl={Uri.EscapeDataString(ctx.Request.Path)}");
            }
            else
            {
                ctx.Response.StatusCode = 401;
            }
            return Task.CompletedTask;
        }
    };
});

// ?? ѕол≥тики авторизац≥њ ??????????????????????????????????????????
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOrAbove", policy => policy.RequireRole("Admin", "SuperAdmin"));
    options.AddPolicy("SuperAdminOnly", policy => policy.RequireRole("SuperAdmin"));
});

// ================================================================
var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseSession();

// ?? Middleware: автоматичний рефреш access_token ??????????????????
// якщо access_token в≥дсутн≥й або протерм≥нований,
// але Ї вал≥дний refresh_token Ч тихо оновлюЇмо токени.
app.Use(async (context, next) =>
{
    var accessToken = context.Request.Cookies["access_token"];
    var refreshToken = context.Request.Cookies["refresh_token"];

    if (string.IsNullOrEmpty(accessToken) && !string.IsNullOrEmpty(refreshToken))
    {
        var authService = context.RequestServices.GetRequiredService<AuthService>();
        var rt = await authService.GetValidRefreshTokenAsync(refreshToken);

        if (rt != null)
        {
            await authService.RevokeRefreshTokenAsync(refreshToken);

            var newAccess = authService.GenerateAccessToken(rt.User);
            var newRefresh = await authService.GenerateRefreshTokenAsync(
                rt.UserID,
                context.Connection.RemoteIpAddress?.ToString(),
                context.Request.Headers.UserAgent.ToString());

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

            context.Response.Cookies.Append("access_token", newAccess, accessOpts);
            context.Response.Cookies.Append("refresh_token", newRefresh.Token, refreshOpts);

            // ѕ≥дставл€Їмо новий токен в поточний запит щоб UseAuthentication його побачив
            context.Request.Headers["Authorization"] = "Bearer " + newAccess;
        }
    }

    await next();
});

app.UseAuthentication();
app.UseAuthorization();

// ?? ћаршрути ??????????????????????????????????????????????????????

// !! Slug-роут категор≥њ Ч ќЅќ¬'я« ќ¬ќ перед shop-роутом
app.MapControllerRoute(
    name: "category-slug",
    pattern: "Shop/Category/{slug}/{page:int?}",
    defaults: new { controller = "Shop", action = "Category" });

app.MapControllerRoute(
    name: "shop",
    pattern: "Shop/{action=Index}/{id?}",
    defaults: new { controller = "Shop" });

app.MapControllerRoute(
    name: "auth",
    pattern: "Auth/{action=Login}/{id?}",
    defaults: new { controller = "Auth" });

app.MapControllerRoute(
    name: "account",
    pattern: "Account/{action=Index}/{id?}",
    defaults: new { controller = "Account" });

app.MapControllerRoute(
    name: "chat",
    pattern: "Chat/{action=Index}/{id?}",
    defaults: new { controller = "Chat" });

app.MapControllerRoute(
    name: "order",
    pattern: "Order/{action=Index}/{id?}",
    defaults: new { controller = "Order" });

app.MapControllerRoute(
    name: "chatwidget",
    pattern: "ChatWidget/{action=Index}/{id?}",
    defaults: new { controller = "ChatWidget" });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Shop}/{action=Index}/{id?}");

app.MapControllerRoute("bot", "Bot/{action=Index}/{id?}",
    defaults: new { controller = "Bot" });

app.Run();