using System.Net.Http.Headers;
using MDMS.Web.Services.ApiClient;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<MDMS.Web.Services.DevContext.IDevContext, MDMS.Web.Services.DevContext.DevContext>();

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
}

builder.Services.AddHttpClient<IMdmsApiClient, MdmsApiClient>("MDMS.API", ConfigureMdmsApiClient);
builder.Services.AddHttpClient<IDashboardApiClient, DashboardApiClient>(ConfigureMdmsApiClient);
builder.Services.AddHttpClient<IBillsApiClient, BillsApiClient>(ConfigureMdmsApiClient);
builder.Services.AddHttpClient<IMeterDataApiClient, MeterDataApiClient>(ConfigureMdmsApiClient);
builder.Services.AddHttpClient<INotificationsApiClient, NotificationsApiClient>(ConfigureMdmsApiClient);
builder.Services.AddHttpClient<IUserProfileApiClient, UserProfileApiClient>(ConfigureMdmsApiClient);
builder.Services.AddHttpClient<IZonesApiClient, ZonesApiClient>(ConfigureMdmsApiClient);
builder.Services.AddHttpClient<ICustomersApiClient, CustomersApiClient>(ConfigureMdmsApiClient);
builder.Services.AddHttpClient<IMetersApiClient, MetersApiClient>(ConfigureMdmsApiClient);
builder.Services.AddHttpClient<IZoneOperationsApiClient, ZoneOperationsApiClient>(ConfigureMdmsApiClient);
builder.Services.AddHttpClient<IEnterpriseOperationsApiClient, EnterpriseOperationsApiClient>(ConfigureMdmsApiClient);

var app = builder.Build();

app.UseExceptionHandler("/utility/server-error");

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStatusCodePagesWithReExecute("/utility/not-found");
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
