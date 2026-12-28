using SnookerClubApi.Services;
using SnookerClubApi.Repositories;
using SnookerClubApi.Data;
using SnookerClubApi.Endpoints;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Add CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowSpecificOrigins",
        policy =>
        {
            var allowedOrigins = builder.Configuration.GetSection("CorsSettings:AllowedOrigins").Get<string[]>();
            if (allowedOrigins != null && allowedOrigins.Length > 0)
            {
                policy.WithOrigins(allowedOrigins)
                      .AllowAnyHeader()
                      .AllowAnyMethod();
            }
        });
});

// Add Database Connection
builder.Services.AddSingleton<IDbConnectionFactory, SqlServerConnectionFactory>();

// Add Database Initializer
builder.Services.AddScoped<IDbInitializer, DbInitializer>();

// Add Repositories
builder.Services.AddScoped<ITableRepository, TableRepository>();
builder.Services.AddScoped<ICustomerRepository, CustomerRepository>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IReservationRepository, ReservationRepository>();
builder.Services.AddScoped<IMembershipPlanRepository, MembershipPlanRepository>();
builder.Services.AddScoped<IBillRepository, BillRepository>();
builder.Services.AddScoped<ICustomerMembershipRepository, CustomerMembershipRepository>();

// Add Services
builder.Services.AddScoped<ITableService, TableService>();
builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IReservationService, ReservationService>();
builder.Services.AddScoped<IBillingService, BillingService>();
builder.Services.AddScoped<IReportsService, ReportsService>();
builder.Services.AddScoped<ICustomerMembershipService, CustomerMembershipService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors("AllowSpecificOrigins");

// Initialize Database
await InitializeDatabase(app);

// Register API Endpoints
app.MapTableEndpoints();
app.MapCustomerEndpoints();
app.MapOrderEndpoints();
app.MapReservationEndpoints();
app.MapBillingEndpoints();
app.MapReportsEndpoints();
app.MapMembershipEndpoints();   
app.MapCustomerMembershipEndpoints();

app.Run();

static async Task InitializeDatabase(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var dbInitializer = scope.ServiceProvider.GetRequiredService<IDbInitializer>();
    await dbInitializer.InitializeAsync();
}
