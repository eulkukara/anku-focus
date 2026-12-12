using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using AnkuFocus.Data;
using AnkuFocus.Models;
// 7. HAFTA EKLENTİSİ: Canlı çalışma odası servisini kullanmak için
using AnkuFocus.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));


builder.Services.AddIdentity<User, IdentityRole<int>>(options =>
{
   
    options.Password.RequireDigit = false;
    options.Password.RequireLowercase = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequiredLength = 6;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();


builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
});

// 6. HAFTA: Web API uç noktalarında giriş yapılmamışsa HTML login sayfasına yönlendirmek yerine 401/403 HTTP durum kodu döndürür
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Events.OnRedirectToLogin = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }
        context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }
        context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
});

builder.Services.AddControllersWithViews();

// 6. HAFTA: Web API uç noktalarını keşfetmek ve OpenAPI/Swagger ile test etmek için eklendi
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// 7. HAFTA EKLENTİSİ: Tüm kullanıcıların aynı oda durumunu paylaşması için Singleton servis kaydı
builder.Services.AddSingleton<StudyRoomLiveService>();

var app = builder.Build();

// 6. HAFTA: Geliştirme ortamında tarayıcıdan (/swagger) API uç noktalarını görsel olarak test etme arayüzünü açar
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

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

// 6. HAFTA: [Route("api/[controller]")] niteliğine sahip Web API controller rotalarını aktif eder
app.MapControllers();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();