using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using ResQ.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// MVC pages. Every form is protected against CSRF (anti-forgery token).
builder.Services.AddControllersWithViews(options => options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

// Login cookie: encrypted, HttpOnly (JavaScript can't read it), Secure, SameSite.
// The JWT from the API is stored inside it and sent with every API call.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Denied";
        options.Cookie.Name = "ResQ.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromDays(7); // same as the refresh token
        options.SlidingExpiration = true;
    });
builder.Services.AddAuthorization();
builder.Services.AddScoped<Lang>(); // Arabic / English texts for the views

// The API client (base address from appsettings.json: Api:BaseUrl).
builder.Services.AddHttpContextAccessor();
builder.Services.AddHttpClient<ApiClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["Api:BaseUrl"]!.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(60);
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

// Language: read the "resq-lang" cookie. Only the UI language changes (numbers keep the dot, so coordinates still work).
app.Use(async (ctx, next) =>
{
    var ar = ctx.Request.Cookies[Lang.Cookie] == "ar";
    System.Globalization.CultureInfo.CurrentUICulture = new System.Globalization.CultureInfo(ar ? "ar" : "en");
    await next();
});

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

// The EN / ع button: save the choice for a year and go back to the same page.
app.MapGet("/lang/{code}", (string code, string? returnUrl, HttpContext ctx) =>
{
    ctx.Response.Cookies.Append(Lang.Cookie, code == "ar" ? "ar" : "en",
        new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), HttpOnly = true, Secure = true, SameSite = SameSiteMode.Lax, IsEssential = true });
    return Results.LocalRedirect(!string.IsNullOrEmpty(returnUrl) && returnUrl.StartsWith('/') && !returnUrl.StartsWith("//") ? returnUrl : "/");
});

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
