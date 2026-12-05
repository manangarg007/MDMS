using System.Net.Http.Headers;
using MDMS.Web.Services.Authentication;
using MDMS.Web.Services.Localization;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.Resources;
using System.Globalization;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");
builder.Services.AddControllersWithViews()
    .AddViewLocalization()
    .AddDataAnnotationsLocalization(options =>
        options.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(SharedResource)));
builder.Services.AddHttpContextAccessor();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSingleton<ITicketStore, DistributedCacheTicketStore>();
builder.Services.AddTransient<BearerTokenHandler>();

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "mdms.web.auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.LoginPath = "/login";
        options.AccessDeniedPath = "/access-denied";
        options.ExpireTimeSpan = TimeSpan.FromMinutes(60);
        options.SlidingExpiration = false;
        options.Events.OnRedirectToLogin = context =>
        {
            var returnUrl = context.Request.PathBase + context.Request.Path + context.Request.QueryString;
            context.Response.Redirect($"/login?returnUrl={Uri.EscapeDataString(returnUrl)}");
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.Redirect("/access-denied");
            return Task.CompletedTask;
        };
    });
builder.Services
    .AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
    .Configure<ITicketStore>((options, ticketStore) => options.SessionStore = ticketStore);
builder.Services.AddAuthorization();

var apiBaseUrl = builder.Configuration["ApiSettings:BaseUrl"];
if (string.IsNullOrWhiteSpace(apiBaseUrl) ||
    !Uri.TryCreate(apiBaseUrl.TrimEnd('/') + "/", UriKind.Absolute, out var parsedApiBaseUri))
{
    throw new InvalidOperationException(
        "Missing or invalid configuration 'ApiSettings:BaseUrl'. Set a valid absolute URL in " +
        "appsettings.Development.json or through the ApiSettings__BaseUrl environment variable.");
}

void ConfigureMdmsApiClient(HttpClient client)
{
    client.BaseAddress = parsedApiBaseUri;
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    client.DefaultRequestHeaders.TryAddWithoutValidation("X-MDMS-Frontend", "Razor");
}

builder.Services.AddHttpClient<IAuthApiClient, AuthApiClient>(ConfigureMdmsApiClient);

builder.Services.AddHttpClient<IMdmsApiClient, MdmsApiClient>("MDMS.API", ConfigureMdmsApiClient)
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddHttpClient<IDashboardApiClient, DashboardApiClient>(ConfigureMdmsApiClient)
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddHttpClient<IBillsApiClient, BillsApiClient>(ConfigureMdmsApiClient)
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddHttpClient<IMeterDataApiClient, MeterDataApiClient>(ConfigureMdmsApiClient)
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddHttpClient<INotificationsApiClient, NotificationsApiClient>(ConfigureMdmsApiClient)
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddHttpClient<IUserProfileApiClient, UserProfileApiClient>(ConfigureMdmsApiClient)
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddHttpClient<IUserPreferencesApiClient, UserPreferencesApiClient>(ConfigureMdmsApiClient)
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddHttpClient<IZonesApiClient, ZonesApiClient>(ConfigureMdmsApiClient)
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddHttpClient<ICustomersApiClient, CustomersApiClient>(ConfigureMdmsApiClient)
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddHttpClient<IMetersApiClient, MetersApiClient>(ConfigureMdmsApiClient)
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddHttpClient<IZoneOperationsApiClient, ZoneOperationsApiClient>(ConfigureMdmsApiClient)
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddHttpClient<IEnterpriseOperationsApiClient, EnterpriseOperationsApiClient>(ConfigureMdmsApiClient)
    .AddHttpMessageHandler<BearerTokenHandler>();

var app = builder.Build();

var supportedCultures = new[] { new CultureInfo("en"), new CultureInfo("hi") };
var localizationOptions = new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture("en"),
    SupportedCultures = supportedCultures,
    SupportedUICultures = supportedCultures,
    FallBackToParentCultures = false,
    FallBackToParentUICultures = false
};
localizationOptions.RequestCultureProviders.Insert(0,
    new SavedPreferenceRequestCultureProvider(app.Services.GetRequiredService<IUserPreferencesApiClient>()));

app.UseExceptionHandler("/utility/server-error");

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStatusCodePagesWithReExecute("/utility/not-found");
app.UseRouting();

app.UseAuthentication();
app.UseRequestLocalization(localizationOptions);
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
