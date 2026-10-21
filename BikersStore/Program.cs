using DotNetEnv;
using Microsoft.EntityFrameworkCore;
using SalesManagementSystem.Infrastructure.Persistence;
using SalesManagementSystem.Infrastructure;
using SalesManagementSystem.Application.Interfaces;
using SalesManagementSystem.Application;

// 1. Load environment variables from .env file (traversing parent directories if needed)
Env.TraversePath().Load();

var builder = WebApplication.CreateBuilder(args);

// Register HttpContextAccessor and Session
builder.Services.AddHttpContextAccessor();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(8);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// Configure Cookie Authentication
builder.Services.AddAuthentication(Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Auth/Login";
        options.LogoutPath = "/Auth/Logout";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
    });

// Register Infrastructure Services
builder.Services.AddInfrastructureServices(builder.Configuration);

// Register Application Services (Scoped lifetime)
builder.Services.AddApplicationServices();

// Override IUnit4SessionContext to be dynamically bound to HttpContext Session & User Claims in MVC
builder.Services.AddScoped<IUnit4SessionContext, BikersStore.Services.MvcUnit4SessionContext>();

// Add services to the container with global authentication requirement across all controllers
builder.Services.AddControllersWithViews(options =>
{
    var policy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
    options.Filters.Add(new Microsoft.AspNetCore.Mvc.Authorization.AuthorizeFilter(policy));
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();
app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboard}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
