using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

//using Microsoft.OpenApi;
using ShelfFlow.Core.Entities;
using ShelfFlow.Core.Enums;
using ShelfFlow.Core.Persistence;
using System.Text;


var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlServer(builder.Configuration.GetConnectionString("ShelfFlow")));


// SWAGGER
// --------------------------------------------------
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "ShelfFlow API",
        Version = "v1",
        Description = "ShelfFlow Inventory Management API"
    });

    options.AddSecurityDefinition("Bearer",
        new OpenApiSecurityScheme
        {
            Name = "Authorization",
            Description = "Enter your JWT access token.",
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header
        });

    options.AddSecurityRequirement(document =>
        new OpenApiSecurityRequirement
        {
            [
                new OpenApiSecuritySchemeReference(
                    "Bearer", document)
            ] = new List<string>()
        });
});

// Configure the HTTP request pipeline.
var signingKey = builder.Configuration["Jwt:SigningKey"] ?? throw new InvalidOperationException("Set Jwt:SigningKey using user secrets or environment variables.");
if (Encoding.UTF8.GetByteCount(signingKey) < 32) throw new InvalidOperationException("JWT signing key must contain at least 32 UTF-8 bytes.");
builder.Services.AddAuthentication("Bearer").AddJwtBearer("Bearer", options =>
{
    options.TokenValidationParameters = new TokenValidationParameters { ValidateIssuer = true, ValidateAudience = true, ValidateLifetime = true, ValidateIssuerSigningKey = true, ValidIssuer = builder.Configuration["Jwt:Issuer"], ValidAudience = builder.Configuration["Jwt:Audience"], IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)), ClockSkew = TimeSpan.FromSeconds(30) };
});
builder.Services.AddAuthorization();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint(
            "/swagger/v1/swagger.json",
            "ShelfFlow API v1");

        options.RoutePrefix = "swagger";
    });
}
app.MapControllers();

using var scope = app.Services.CreateScope();
var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
await db.Database.MigrateAsync();
var email = builder.Configuration["BootstrapOwner:Email"]!.Trim().ToLowerInvariant();
if (!await db.Users.AnyAsync(u => u.Email == email))
{
    //var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>().HashPassword(owner, builder.Configuration["BootstrapOwner:Password"]!);
    var owner = new User
    {
        Email = email,
        FullName = builder.Configuration["BootstrapOwner:FullName"] ?? "ShelfFlow Owner",
        Role = UserRole.Owner,
        //PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>().HashPassword(owner, builder.Configuration["BootstrapOwner:Password"]!);
    };
    owner.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>().HashPassword(owner, builder.Configuration["BootstrapOwner:Password"]!);
    db.Users.Add(owner);
    await db.SaveChangesAsync();
}
app.Run();