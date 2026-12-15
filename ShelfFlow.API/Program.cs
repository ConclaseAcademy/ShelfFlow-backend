using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using ShelfFlow.API.Services;


//using Microsoft.OpenApi;
using ShelfFlow.Core.Entities;
using ShelfFlow.Core.Enums;
using ShelfFlow.Core.Persistence;
using ShelfFlow.Core.Services;
using ShelfFlow.Infrastructure.Services;
using System.Text;


var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
//builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlServer(builder.Configuration.GetConnectionString("ShelfFlow")));
builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(builder.Configuration.GetConnectionString("ShelfFlow")));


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
//Access level Authorization
builder.Services.AddAuthorization(options =>
{
    foreach (var permission in Enum.GetValues<StaffPermissionType>())
    {
        var permissionName = permission.ToString();

        options.AddPolicy(permissionName, policy =>
        {
            policy.RequireAuthenticatedUser();

            policy.RequireAssertion(context =>
                context.User.IsInRole(nameof(UserRole.Owner)) ||
                context.User.HasClaim("permission", permissionName));
        });
    }
});

builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<FulfilmentCorrectionService>();
builder.Services.AddScoped<ReportingService>();
builder.Services.AddScoped<InventoryService>();
builder.Services.AddScoped<InventoryExceptionService>();
builder.Services.AddHttpClient<IEmailService, EmailService>();
var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}


app.UseHttpsRedirection();

app.UseAuthentication();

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

//using var scope = app.Services.CreateScope();
//var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
//await db.Database.MigrateAsync();
//var email = builder.Configuration["BootstrapOwner:Email"]!.Trim().ToLowerInvariant();
//if (!await db.Users.AnyAsync(u => u.Email == email))
//{
//    //var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>().HashPassword(owner, builder.Configuration["BootstrapOwner:Password"]!);
//    var owner = new User
//    {
//        Email = email,
//        FullName = builder.Configuration["BootstrapOwner:FullName"] ?? "ShelfFlow Owner",
//        Role = UserRole.Owner,
//        //PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>().HashPassword(owner, builder.Configuration["BootstrapOwner:Password"]!);
//    };
//    owner.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>().HashPassword(owner, builder.Configuration["BootstrapOwner:Password"]!);
//    db.Users.Add(owner);
//    await db.SaveChangesAsync();
//}


using var scope = app.Services.CreateScope();

var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

await db.Database.MigrateAsync();

// 1. Read Bootstrap Owner configuration.
var email = builder.Configuration["BootstrapOwner:Email"]!
    .Trim()
    .ToLowerInvariant();

var fullName = builder.Configuration["BootstrapOwner:FullName"]
    ?? "ShelfFlow Owner";

var businessName = builder.Configuration["BootstrapOwner:BusinessName"]
    ?? throw new InvalidOperationException(
        "Set BootstrapOwner:BusinessName in your configuration.");

// 2. Find the existing Owner.
var owner = await db.Users
    .Include(u => u.Business)
    .FirstOrDefaultAsync(u => u.Email == email);

//// 3. Create a Business and Owner if the Owner doesn't exist.
//if (owner is null)
//{
//    var business = new Business
//    {
//        Name = businessName
//    };

//    owner = new User
//    {
//        Email = email,
//        FullName = fullName,
//        Role = UserRole.Owner,
//        Business = business
//    };

//    owner.PasswordHash = scope.ServiceProvider
//        .GetRequiredService<IPasswordHasher<User>>()
//        .HashPassword(
//            owner,
//            builder.Configuration["BootstrapOwner:Password"]!);

//    db.Users.Add(owner);

//    await db.SaveChangesAsync();
//}
//// 4. If the Owner already exists but has no Business, create and link one.
//else if (owner.BusinessId is null)
//{
//    var business = new Business
//    {
//        Name = businessName
//    };

//    owner.Business = business;

//    await db.SaveChangesAsync();
//}

//app.Run();


// 3. Create a Business and Owner if the Owner doesn't exist.
if (owner is null)
{
    var business = new Business
    {
        Name = businessName
    };

    // Explicitly register the new Business.
    db.Businesses.Add(business);

    owner = new User
    {
        Email = email,
        FullName = fullName,
        Role = UserRole.Owner,
        Business = business
    };

    owner.PasswordHash = scope.ServiceProvider
        .GetRequiredService<IPasswordHasher<User>>()
        .HashPassword(
            owner,
            builder.Configuration["BootstrapOwner:Password"]!);

    db.Users.Add(owner);

    await db.SaveChangesAsync();
}
// 4. If the Owner already exists but has no Business, create and link one.
else if (owner.BusinessId == Guid.Empty)
{
    var business = new Business
    {
        Name = businessName
    };

    // Explicitly register the new Business.
    db.Businesses.Add(business);

    // Connect the existing Owner to the new Business.
    owner.Business = business;

    await db.SaveChangesAsync();
}

app.Run();
