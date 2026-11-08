
using Elzsi.Api.Authorization;
using Elzsi.Api.Configurations;
using Elzsi.Api.Constants;
using Elzsi.Api.Data;
using Elzsi.Api.Data.Seed;
using Elzsi.Api.Exceptions;
using Elzsi.Api.Filters;
using Elzsi.Api.HealthChecks;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;
using Elzsi.Api.Middleware;
using Elzsi.Api.Repository;
using Elzsi.Api.Services;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// =====================================================================
// PART 1: REGISTER SERVICES
// Everything here must come BEFORE Build()
// =====================================================================

// ---- Settings ----
builder.Services
    .AddOptions<StorageOptions>()
    .Bind(builder.Configuration.GetSection("Storage"))
    .Validate(options => !string.IsNullOrWhiteSpace(options.RootPath),
        "Storage:RootPath is required.")
    .Validate(options => options.MaxFileSizeBytes > 0,
        "Storage:MaxFileSizeBytes must be greater than zero.")
    .ValidateOnStart();

var jwt = builder.Configuration.GetSection("Jwt").Get<JwtOptions>()
          ?? new JwtOptions();

if (builder.Environment.IsProduction())
{
    if (string.IsNullOrWhiteSpace(jwt.Issuer))
        throw new InvalidOperationException(
            "Jwt:Issuer is required in Production.");

    if (string.IsNullOrWhiteSpace(jwt.Audience))
        throw new InvalidOperationException(
            "Jwt:Audience is required in Production.");
}

if (Encoding.UTF8.GetByteCount(jwt.Key) < 32)
{
    throw new InvalidOperationException(
        "Jwt:Key is missing or too short. Set it in User Secrets (at least 32 characters).");
}

builder.Services.Configure<JwtOptions>(
    builder.Configuration.GetSection("Jwt"));

// ---- Controllers + automatic validation ----
builder.Services.AddControllers(o =>
    o.Filters.Add<ValidationFilter>())
    .AddJsonOptions(o =>
        o.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter()));

builder.Services.AddValidatorsFromAssemblyContaining<Program>();
builder.Services.AddOpenApi();

// ---- Errors ----
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// ---- Database: Neon PostgreSQL ----
var connectionString = builder.Configuration
    .GetConnectionString("Default");

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Database connection string is missing.");
}

builder.Services.AddDbContext<PostgresAppDbContext>(options =>
    options.UseNpgsql(
        connectionString,
        npgsql => npgsql
            .EnableRetryOnFailure()
            .MigrationsHistoryTable("__EFMigrationsHistory_PostgreSQL")
    ));

builder.Services.AddScoped<AppDbContext>(serviceProvider =>
    serviceProvider.GetRequiredService<PostgresAppDbContext>());

// ---- Email ----
builder.Services.Configure<EmailOptions>(
    builder.Configuration.GetSection("Email"));

var emailCfg = builder.Configuration
    .GetSection("Email")
    .Get<EmailOptions>() ?? new EmailOptions();

if (builder.Environment.IsDevelopment())
{
    // Development: skip actual email delivery.
    builder.Services.AddSingleton<IEmailService, NoOpEmailService>();
}
else
{
    // Production / non-development: require Brevo configuration.
    if (string.IsNullOrWhiteSpace(emailCfg.FromAddress))
    {
        throw new InvalidOperationException(
            "Email:FromAddress is required outside Development.");
    }

    if (string.IsNullOrWhiteSpace(emailCfg.ApiKey))
    {
        throw new InvalidOperationException(
            "Email:ApiKey is required outside Development.");
    }

    builder.Services.AddHttpClient<IEmailService, BrevoEmailService>(
        client =>
        {
            client.BaseAddress = new Uri("https://api.brevo.com/");
            client.Timeout = TimeSpan.FromSeconds(30);
        });
}


// ---- Password reset ----
builder.Services.AddScoped<IPasswordResetService, PasswordResetService>();

// ---- Repositories ----
builder.Services.AddScoped<IAuditRepository, AuditRepository>();
builder.Services.AddScoped<ISecurityRepository, SecurityRepository>();
builder.Services.AddScoped<ISequenceRepository, SequenceRepository>();
builder.Services.AddScoped<IAuthRepository, AuthRepository>();
builder.Services.AddScoped<IClientRepository, ClientRepository>();
builder.Services.AddScoped<IProjectRepository, ProjectRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<ITradeRepository, TradeRepository>();
builder.Services.AddScoped<IWorkerRepository, WorkerRepository>();
builder.Services.AddScoped<ITaskRepository, TaskRepository>();
builder.Services.AddScoped<IAttendanceRepository, AttendanceRepository>();
builder.Services.AddScoped<ISubcontractorRepository, SubcontractorRepository>();
builder.Services.AddScoped<IContractRepository, ContractRepository>();
builder.Services.AddScoped<ISiteReportRepository, SiteReportRepository>();
builder.Services.AddScoped<ICatalogRepository, CatalogRepository>();
builder.Services.AddScoped<IMaterialRepository, MaterialRepository>();
builder.Services.AddScoped<IStockRepository, StockRepository>();
builder.Services.AddScoped<ISupplierRepository, SupplierRepository>();
builder.Services.AddScoped<IProcurementRepository, ProcurementRepository>();
builder.Services.AddScoped<IPurchaseOrderRepository, PurchaseOrderRepository>();
builder.Services.AddScoped<IGoodsReceiptRepository, GoodsReceiptRepository>();
builder.Services.AddScoped<IFinanceRepository, FinanceRepository>();
builder.Services.AddScoped<IExpenseRepository, ExpenseRepository>();
builder.Services.AddScoped<ISupplierBillRepository, SupplierBillRepository>();
builder.Services.AddScoped<IClientInvoiceRepository, ClientInvoiceRepository>();
builder.Services.AddScoped<IPettyCashRepository, PettyCashRepository>();
builder.Services.AddScoped<IFileStorageService, FileStorageService>();
builder.Services.AddScoped<INotificationService, NotificationService>();

// ---- Services ----
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddScoped<IPermissionChecker, PermissionChecker>();
builder.Services.AddScoped<IProjectAccessService, ProjectAccessService>();
builder.Services.AddScoped<INumberSequenceService, NumberSequenceService>();
builder.Services.AddScoped<IClientService, ClientService>();
builder.Services.AddScoped<IProjectService, ProjectService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<ITradeService, TradeService>();
builder.Services.AddScoped<IWorkerService, WorkerService>();
builder.Services.AddScoped<ITaskService, TaskService>();
builder.Services.AddScoped<IAttendanceService, AttendanceService>();
builder.Services.AddScoped<ISubcontractorService, SubcontractorService>();
builder.Services.AddScoped<IContractService, ContractService>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionHandler>();
builder.Services.AddScoped<ISiteReportService, SiteReportService>();
builder.Services.AddScoped<ICatalogService, CatalogService>();
builder.Services.AddScoped<IMaterialService, MaterialService>();
builder.Services.AddScoped<IStockService, StockService>();
builder.Services.AddScoped<ISupplierService, SupplierService>();
builder.Services.AddScoped<IPurchaseRequestService, PurchaseRequestService>();
builder.Services.AddScoped<IQuotationService, QuotationService>();
builder.Services.AddScoped<IStockLedger, StockLedger>();
builder.Services.AddScoped<IPurchaseOrderService, PurchaseOrderService>();
builder.Services.AddScoped<IGoodsReceiptService, GoodsReceiptService>();
builder.Services.AddScoped<IFinanceSetupService, FinanceSetupService>();
builder.Services.AddScoped<IBudgetService, BudgetService>();
builder.Services.AddScoped<IExpenseService, ExpenseService>();
builder.Services.AddScoped<ISupplierBillService, SupplierBillService>();
builder.Services.AddScoped<ISupplierPaymentService, SupplierPaymentService>();
builder.Services.AddScoped<IClientInvoiceService, ClientInvoiceService>();
builder.Services.AddScoped<IPettyCashService, PettyCashService>();
builder.Services.AddScoped<IDocumentRepository, DocumentRepository>();

// ---- JWT authentication ----
builder.Services.AddAuthentication(
    JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;

        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwt.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "sub",
            RoleClaimType = "role"
        };

        o.Events = new JwtBearerEvents
        {
            OnTokenValidated = async ctx =>
            {
                var sub = ctx.Principal?.FindFirst("sub")?.Value;
                var stamp = ctx.Principal?.FindFirst("stamp")?.Value;

                if (!long.TryParse(sub, out var userId) ||
                    !Guid.TryParse(stamp, out var stampGuid))
                {
                    ctx.Fail("Invalid token.");
                    return;
                }

                var security = ctx.HttpContext.RequestServices
                    .GetRequiredService<ISecurityRepository>();

                var state = await security.GetUserStateAsync(
                    userId,
                    ctx.HttpContext.RequestAborted);

                if (state is null ||
                    !state.IsActive ||
                    !state.OrganizationActive ||
                    state.SecurityStamp != stampGuid)
                {
                    ctx.Fail(
                        "Account disabled or session no longer valid.");
                }
            }
        };
    });

// ---- Authorization ----
builder.Services.AddAuthorization(o =>
{
    o.AddPolicy(
        PolicyNames.AdminOnly,
        p => p.RequireRole(Roles.Admin));

    o.AddPolicy(
        PolicyNames.ManagerOnly,
        p => p.RequireRole(Roles.Manager));

    foreach (var (code, _) in Permissions.All)
    {
        o.AddPolicy(
            code,
            p => p.RequireAuthenticatedUser()
                  .AddRequirements(new PermissionRequirement(code)));
    }
});

// ---- Rate limiting ----
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    o.AddPolicy("login", ctx =>
        RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1)
            }));

    o.AddPolicy("refresh", ctx =>
        RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 60,
                Window = TimeSpan.FromMinutes(1)
            }));
});

// ---- CORS ----
var corsOrigins = builder.Configuration
    .GetSection("Cors:Origins")
    .Get<string[]>() ?? Array.Empty<string>();

if (builder.Environment.IsProduction())
{
    if (corsOrigins.Length == 0)
    {
        throw new InvalidOperationException(
            "At least one Cors:Origins entry is required in Production.");
    }

    foreach (var origin in corsOrigins)
    {
        if (string.IsNullOrWhiteSpace(origin) ||
            !Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(uri.UserInfo) ||
            uri.AbsolutePath != "/" ||
            !string.IsNullOrEmpty(uri.Query) ||
            !string.IsNullOrEmpty(uri.Fragment))
        {
            throw new InvalidOperationException(
                $"Invalid production CORS origin: {origin}. Use an HTTPS origin without a path.");
        }
    }
}

builder.Services.AddCors(o =>
    o.AddPolicy("Angular", p => p
        .WithOrigins(corsOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials()));

// ---- Health checks ----
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database");

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();


// =====================================================================
// PART 2: BUILD AND INITIALIZE APPLICATION
// =====================================================================

var app = builder.Build();

var startupLog = app.Services
    .GetRequiredService<ILoggerFactory>()
    .CreateLogger("Startup");

var startupTimer = System.Diagnostics.Stopwatch.StartNew();

startupLog.LogWarning("STARTUP: Application initialization started.");

// ---- Swagger ----
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// ---- Database migrations ----
try
{
    startupLog.LogWarning("STARTUP STEP 1: Database migrations started.");

    using var migrationScope = app.Services.CreateScope();

    var db = migrationScope.ServiceProvider
        .GetRequiredService<AppDbContext>();

    await db.Database.MigrateAsync();

    startupLog.LogWarning(
        "STARTUP STEP 1 COMPLETED: Database migrations finished.");
}
catch (Exception ex)
{
    startupLog.LogCritical(ex,
        "STARTUP STEP 1 FAILED: Database migrations failed.");
    throw;
}

// ---- Permissions, roles and development users ----
try
{
    startupLog.LogWarning("STARTUP STEP 2: DbSeeder started.");

    using var scope = app.Services.CreateScope();

    await DbSeeder.SeedAsync(
        scope.ServiceProvider,
        app.Configuration,
        seedUsers: app.Environment.IsDevelopment());

    startupLog.LogWarning("STARTUP STEP 2 COMPLETED: DbSeeder finished.");
}
catch (Exception ex)
{
    startupLog.LogCritical(ex, "STARTUP STEP 2 FAILED: DbSeeder failed.");
    throw;
}

// ---- Production Admin bootstrap ----
if (app.Environment.IsProduction() &&
    app.Configuration.GetValue<bool>(
        "Seed:EnableProductionAdminBootstrap"))
{
    try
    {
        startupLog.LogWarning(
            "STARTUP STEP 3: Production Admin bootstrap started.");

        using var bootstrapScope = app.Services.CreateScope();

        var db = bootstrapScope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        var logger = bootstrapScope.ServiceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("ProductionAdminBootstrap");

        await DbSeeder.BootstrapProductionAdminAsync(
            db,
            app.Configuration,
            logger);

        startupLog.LogWarning(
            "STARTUP STEP 3 COMPLETED: Production Admin bootstrap finished.");
    }
    catch (Exception ex)
    {
        startupLog.LogCritical(
            ex, "STARTUP STEP 3 FAILED: Production Admin bootstrap failed.");
        throw;
    }
}
else
{
    startupLog.LogWarning(
        "STARTUP STEP 3 SKIPPED: Production Admin bootstrap is disabled.");
}

// ---- Default worker trades ----
try
{
    startupLog.LogWarning("STARTUP STEP 4: Default trades seeding started.");

    using var tradesScope = app.Services.CreateScope();

    var tradesDb = tradesScope.ServiceProvider
        .GetRequiredService<AppDbContext>();

    await DbSeeder.EnsureDefaultTradesAsync(tradesDb);

    startupLog.LogWarning(
        "STARTUP STEP 4 COMPLETED: Default trades seeding finished.");
}
catch (Exception ex)
{
    startupLog.LogCritical(
        ex, "STARTUP STEP 4 FAILED: Default trades seeding failed.");
    throw;
}

// ---- Stock setup ----
try
{
    startupLog.LogWarning("STARTUP STEP 5: Stock setup started.");

    using var setupScope = app.Services.CreateScope();

    var setupDb = setupScope.ServiceProvider
        .GetRequiredService<AppDbContext>();

    await StockSetupSeeder.EnsureAsync(setupDb);

    startupLog.LogWarning("STARTUP STEP 5 COMPLETED: Stock setup finished.");
}
catch (Exception ex)
{
    startupLog.LogCritical(ex, "STARTUP STEP 5 FAILED: Stock setup failed.");
    throw;
}

// ---- Finance setup ----
try
{
    startupLog.LogWarning("STARTUP STEP 6: Finance setup started.");

    using var financeScope = app.Services.CreateScope();

    var financeDb = financeScope.ServiceProvider
        .GetRequiredService<AppDbContext>();

    await FinanceSetupSeeder.EnsureAsync(financeDb);

    startupLog.LogWarning(
        "STARTUP STEP 6 COMPLETED: Finance setup finished.");
}
catch (Exception ex)
{
    startupLog.LogCritical(
        ex, "STARTUP STEP 6 FAILED: Finance setup failed.");
    throw;
}

startupTimer.Stop();

startupLog.LogWarning(
    "STARTUP COMPLETE: All initialization steps finished in {ElapsedMilliseconds} ms.",
    startupTimer.ElapsedMilliseconds);

// =====================================================================
// PART 3: HTTP REQUEST PIPELINE
// =====================================================================

app.UseCors("Angular");
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();
