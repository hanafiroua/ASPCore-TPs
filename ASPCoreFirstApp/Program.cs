using ASPCoreFirstApp.Data;
using ASPCoreFirstApp.Models;
using ASPCoreFirstApp.Repositories;
using ASPCoreFirstApp.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MongoDB.Driver;
// avec builder : nous enregistrons les services de notre application.
var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddDbContext<RentalDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection2")));

builder.Services.AddDbContext<AppIdentityDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("IdentityConnection")));

builder.Services.AddDefaultIdentity<ApplicationUser>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;
        options.User.RequireUniqueEmail = true;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppIdentityDbContext>();
builder.Services.Configure<IdentityOptions>(options =>
{
    options.Password.RequiredLength = 8;
    options.Password.RequireDigit = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = false;
    options.Password.RequireNonAlphanumeric = false;
});
builder.Services.AddRazorPages();

var mongoSettings = builder.Configuration.GetRequiredSection("MongoDb");
builder.Services.AddSingleton<IMongoCollection<MovieReview>>(_ =>
{
    var connectionString = mongoSettings["ConnectionString"]
        ?? throw new InvalidOperationException("Chaîne de connexion MongoDB manquante.");
    var database = mongoSettings["Database"]
        ?? throw new InvalidOperationException("Nom de la base MongoDB manquant.");
    var client = new MongoClient(connectionString);
    return client.GetDatabase(database).GetCollection<MovieReview>("Reviews");
});
builder.Services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
builder.Services.AddScoped<IGenericRepository<Customer>, RentalRepository<Customer>>();
builder.Services.AddScoped<IGenericRepository<MembershipType>, RentalRepository<MembershipType>>();
builder.Services.AddScoped<IGenericRepository<Rental>, RentalRepository<Rental>>();
builder.Services.AddScoped<IMovieRepository, MovieRepository>();
builder.Services.AddScoped<IReviewRepository, ReviewRepository>();
builder.Services.AddScoped<IMovieService, MovieService>();
builder.Services.AddScoped<IRentalService, RentalService>();
builder.Services.AddScoped<GenreService>();
builder.Services.AddScoped<CustomerService>();
builder.Services.AddScoped<ReviewService>();
builder.Services.AddScoped<IdentityRegistrationRepository>();
builder.Services.AddScoped<RegistrationService>();
builder.Services.AddScoped<UserManagementService>();
builder.Services.AddScoped<IdentitySeed>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();

//defaults :Parce que notre URL contient released, alors que le nom de la méthode est ByRelease.
//Nous devons donc indiquer explicitement à ASP.NET Core le contrôleur et l'action à appeler.
app.MapControllerRoute(
    name: "release",
    pattern: "Movie/released/{year:int:length(4)}/{month:int:range(1,12)?}",
    defaults: new
    {
        controller = "Movie",
        action = "ByRelease"
    }
);


app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<IdentitySeed>().InitializeAsync();
}

app.Run();
