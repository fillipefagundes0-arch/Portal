extern alias PortalHost;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Portal;

static class ApiChecks {
 public static async Task Run() {
  var root = Path.Combine(Path.GetTempPath(), "portal-api-" + Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(root);
  try {
   await using var factory = new PortalFactory(root);
   using var admin = factory.CreateClient();
   admin.DefaultRequestHeaders.Add("X-Test-Identity", "LOCAL\\dev");
   var session = await admin.GetFromJsonAsync<PortalSession>("/api/session") ?? throw new Exception("Missing session");
   Check(session.User is { Administrator: true }, "HTTP request identity resolves local administrator");
   var item = new Instrument { Tag = "http-101", Description = "Instrumento via API" };
   Check((await admin.PostAsJsonAsync("/api/instruments", item)).StatusCode == HttpStatusCode.BadRequest, "CSRF token required on writes");
   admin.DefaultRequestHeaders.Add("X-CSRF-TOKEN", session.RequestToken);
   var save = await admin.PostAsJsonAsync("/api/instruments", item);
   save.EnsureSuccessStatusCode();
   var id = await save.Content.ReadFromJsonAsync<int>();
   var saved = await admin.GetFromJsonAsync<Instrument>($"/api/instruments/{id}") ?? throw new Exception();
   Check(saved.Tag == "HTTP-101", "HTTP creation persists and normalizes instrument");
   Check((await admin.GetFromJsonAsync<List<Instrument>>("/api/instruments?query=HTTP-101"))?.Count == 1, "HTTP search returns saved instrument");
   Check((await admin.PostAsJsonAsync("/api/instruments", item)).StatusCode == HttpStatusCode.BadRequest, "HTTP duplicate tag rejected");
   saved.Alarms.Add(new() { Code = "PAHH", Description = "Pressão alta" });
   (await admin.PostAsJsonAsync("/api/instruments/alarms", saved)).EnsureSuccessStatusCode();
   var alarmSaved = await admin.GetFromJsonAsync<Instrument>($"/api/instruments/{id}") ?? throw new Exception();
   Check(alarmSaved.Alarms.Single().Code == "PAHH", "HTTP alarm list persists");
   Check((await admin.PostAsJsonAsync("/api/instruments", saved)).StatusCode == HttpStatusCode.BadRequest, "HTTP stale update rejected");
   using var form = new MultipartFormDataContent();
   form.Add(new StringContent("manual de teste"), "file", "manual.txt");
   (await admin.PostAsync($"/api/instruments/{id}/attachments", form)).EnsureSuccessStatusCode();
   saved = await admin.GetFromJsonAsync<Instrument>($"/api/instruments/{id}") ?? throw new Exception();
   var attachment = saved.Attachments.Single();
   Check(await admin.GetStringAsync($"/anexos/{attachment.Id}") == "manual de teste", "HTTP upload and authorized download preserve bytes");
   using var invalidForm = new MultipartFormDataContent();
   invalidForm.Add(new StringContent("binary"), "file", "bad.exe");
   Check((await admin.PostAsync($"/api/instruments/{id}/attachments", invalidForm)).StatusCode == HttpStatusCode.BadRequest, "HTTP executable upload rejected");
   (await admin.PostAsJsonAsync("/api/users", new PortalUser { Key = "TEST\\VIEW", Profile = AccessProfile.Visualizacao })).EnsureSuccessStatusCode();
   using var viewer = factory.CreateClient();
   viewer.DefaultRequestHeaders.Add("X-Test-Identity", "TEST\\VIEW");
   var viewerSession = await viewer.GetFromJsonAsync<PortalSession>("/api/session") ?? throw new Exception();
   viewer.DefaultRequestHeaders.Add("X-CSRF-TOKEN", viewerSession.RequestToken);
   Check((await viewer.GetAsync("/api/instruments")).StatusCode == HttpStatusCode.OK, "HTTP viewer may query");
   Check((await viewer.PostAsJsonAsync("/api/instruments", new Instrument { Tag = "DENIED", Description = "Denied" })).StatusCode == HttpStatusCode.Forbidden, "HTTP viewer cannot write even with valid CSRF token");
   Check((await viewer.GetAsync("/api/users")).StatusCode == HttpStatusCode.Forbidden, "HTTP viewer cannot manage users");
   using var anonymous = factory.CreateClient();
   Check((await anonymous.GetAsync("/api/instruments")).StatusCode == HttpStatusCode.Forbidden, "HTTP anonymous query denied");
   Check((await anonymous.GetAsync($"/anexos/{attachment.Id}")).StatusCode == HttpStatusCode.Forbidden, "HTTP anonymous attachment download denied");
   Check((await admin.GetAsync("/api/instruments/99999")).StatusCode == HttpStatusCode.NotFound, "HTTP missing instrument returns 404");
   Check((await admin.GetAsync("/api/missing")).StatusCode == HttpStatusCode.NotFound, "HTTP unknown API route does not return app shell");
   Check((await admin.GetStringAsync("/instrumento/1")).Contains("blazor.webassembly.js"), "Deep links return WebAssembly shell");
   var negotiate = await admin.PostAsync("/_blazor/negotiate", new StringContent(""));
   Check(negotiate.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed, "No Blazor Server circuit endpoint");
   Check((await admin.GetAsync("/app.css")).StatusCode == HttpStatusCode.OK, "Client stylesheet served by host");
   Console.WriteLine("19 HTTP checks passed, 0 failed");
  } finally {
   Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
   Directory.Delete(root, true);
  }
 }
 static void Check(bool condition, string name) { if (!condition) throw new Exception(name); Console.WriteLine("PASS " + name); }

 sealed class PortalFactory(string root) : WebApplicationFactory<PortalHost::Program> {
  protected override void ConfigureWebHost(IWebHostBuilder builder) {
   builder.UseEnvironment("Development");
   builder.ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Error));
   builder.UseSetting("DatabaseProvider", "Sqlite");
   builder.UseSetting("ConnectionStrings:Portal", $"Data Source={Path.Combine(root, "portal.db")}");
   builder.UseSetting("StoragePath", root);
   builder.UseSetting("BootstrapAdmin", "LOCAL\\dev");
   builder.UseSetting("LocalDevelopmentIdentity", "false");
   builder.UseSetting("Logging:LogLevel:Default", "Error");
   builder.ConfigureServices(services => services.AddTransient<IStartupFilter, TestIdentityFilter>());
  }
 }
 sealed class TestIdentityFilter : IStartupFilter {
  public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app => {
   app.Use((context, continuation) => {
    if (context.Request.Headers.TryGetValue("X-Test-Identity", out var key))
     context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, key.ToString())], "Test"));
    return continuation(context);
   });
   next(app);
  };
 }
}
