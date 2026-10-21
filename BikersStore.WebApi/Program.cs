using DotNetEnv;
using Scalar.AspNetCore;
using SalesManagementSystem.Infrastructure;
using SalesManagementSystem.Application;

using SalesManagementSystem.Application.Interfaces;

// 1. Load environment variables from .env file (traversing parent directories if needed)
Env.TraversePath().Load();

var builder = WebApplication.CreateBuilder(args);

// Register HttpContextAccessor
builder.Services.AddHttpContextAccessor();

// 2. Register Infrastructure Services
builder.Services.AddInfrastructureServices(builder.Configuration);

// 3. Register Application Services (Scoped lifetime)
builder.Services.AddApplicationServices();

// Override IUnit4SessionContext with request header-aware context for WebApi
builder.Services.AddScoped<IUnit4SessionContext, BikersStore.WebApi.Services.WebApiUnit4SessionContext>();

// 4. Add CORS services to allow requests from the Blazor WebAssembly client
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowBlazorClient", policy =>
    {
        policy.WithOrigins("http://localhost:5108")
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// Add services to the container.
builder.Services.AddControllers();

// Add API Explorer metadata to help map controller endpoints for OpenAPI
builder.Services.AddEndpointsApiExplorer();

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi(); // .NET 10 built-in OpenAPI support

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi(); // Serve the json document
    app.MapScalarApiReference();
}
else
{
    app.UseExceptionHandler(exceptionHandlerApp =>
    {
        exceptionHandlerApp.Run(async context =>
        {
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsJsonAsync(new
            {
                title = "It's not you, it's us.",
                status = StatusCodes.Status500InternalServerError,
                detail = "Try again later."
            });
        });
    });
    app.UseHttpsRedirection();
}

app.UseCors("AllowBlazorClient");

app.UseAuthorization();

app.MapControllers();

app.Run();
