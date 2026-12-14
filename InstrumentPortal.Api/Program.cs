using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Threading.RateLimiting;
using InstrumentPortal.Application;
using InstrumentPortal.Domain;
using InstrumentPortal.Infrastructure;
using InstrumentPortal.Shared;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.RateLimiting;
using Neo4j.Driver;

var builder=WebApplication.CreateBuilder(args);
builder.WebHost.UseStaticWebAssets();
builder.Services.AddOpenApi();
builder.Services.AddSingleton<FirstRun>();
builder.Services.Configure<FormOptions>(o=>o.MultipartBodyLengthLimit=21*1024*1024);
builder.WebHost.ConfigureKestrel(o=>o.Limits.MaxRequestBodySize=21*1024*1024);
var dataPath=Path.GetFullPath(builder.Configuration["DataPath"]??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"InstrumentPortal","Dados"),builder.Environment.ContentRootPath);
Directory.CreateDirectory(dataPath);
var protection=builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(dataPath,"keys"))).SetApplicationName("InstrumentPortal");
if(OperatingSystem.IsWindows()) protection.ProtectKeysWithDpapi();
var storageProvider=builder.Configuration["Storage:Provider"]??"SQLite";
if(storageProvider.Equals("Neo4j",StringComparison.OrdinalIgnoreCase)) {
var neoUri=builder.Configuration["Neo4j:Uri"]??"bolt://127.0.0.1:7687";
var neoPassword=builder.Configuration["Neo4j:Password"]??throw new InvalidOperationException("Configure Neo4j__Password por variável de ambiente.");
builder.Services.AddSingleton(GraphDatabase.Driver(neoUri,AuthTokens.Basic(builder.Configuration["Neo4j:User"]??"neo4j",neoPassword),c=>c.WithConnectionTimeout(TimeSpan.FromSeconds(10)).WithMaxConnectionPoolSize(30)));
builder.Services.AddSingleton<Neo4jGraphRepository>(s=>new Neo4jGraphRepository(s.GetRequiredService<IDriver>(),builder.Configuration["Neo4j:Database"]??"neo4j"));
builder.Services.AddSingleton<IGraphRepository>(s=>s.GetRequiredService<Neo4jGraphRepository>());
builder.Services.AddSingleton<ISecurityRepository>(s=>s.GetRequiredService<Neo4jGraphRepository>());
builder.Services.AddSingleton<ISimplePortalStore>(s=>new SimplePortalStore(s.GetRequiredService<IDriver>(),builder.Configuration["Neo4j:Database"]??"neo4j"));
builder.Services.AddSingleton<IAttachmentStore>(s=>new Neo4jAttachmentStore(s.GetRequiredService<IDriver>(),builder.Configuration["Neo4j:Database"]??"neo4j"));
} else if(storageProvider.Equals("SQLite",StringComparison.OrdinalIgnoreCase)) {
 builder.Services.AddSingleton(new SqlitePortalDatabase(Path.Combine(dataPath,"portal.db")));
 builder.Services.AddSingleton<ISecurityRepository,SqliteSecurityRepository>();
 builder.Services.AddSingleton<ISimplePortalStore,SqliteSimplePortalStore>();
 builder.Services.AddSingleton<IAttachmentStore,SqliteAttachmentStore>();
} else throw new InvalidOperationException("Storage:Provider deve ser SQLite ou Neo4j.");
builder.Services.AddSingleton<IFileStorageService>(new LocalFileStorageService(Path.Combine(dataPath,"files")));
builder.Services.AddSingleton<IReportService,ReportService>();
builder.Services.AddSingleton<IImageInspector,ImageInspector>();
builder.Services.AddScoped<SimplePortalService>();builder.Services.AddScoped<RegistrationFiles>();builder.Services.AddScoped<SecurityService>();
var localHttp=builder.Configuration.GetValue<bool>("Portal:LocalHttp");
var addresses=(builder.Configuration["urls"]??"http://localhost:5000").Split(';').Concat(builder.Configuration.GetSection("Kestrel:Endpoints").GetChildren().Select(endpoint=>endpoint["Url"]).OfType<string>());
if((localHttp||!builder.Environment.IsDevelopment())&&addresses.Any(value=>!Uri.TryCreate(value,UriKind.Absolute,out var address)||(address.Scheme!="https"&&!address.IsLoopback)))throw new InvalidOperationException("HTTP permite somente endereços de loopback. Configure HTTPS para acesso pela rede, inclusive nos endpoints Kestrel.");
var cookiePolicy=builder.Environment.IsDevelopment()||localHttp?CookieSecurePolicy.SameAsRequest:CookieSecurePolicy.Always;
builder.Services.AddAntiforgery(o=>{o.HeaderName="X-CSRF-TOKEN";o.Cookie.Name="InstrumentPortal.Csrf";o.Cookie.SameSite=SameSiteMode.Strict;o.Cookie.SecurePolicy=cookiePolicy;});
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o=>{
 o.Cookie.Name="InstrumentPortal.Session";o.Cookie.HttpOnly=true;o.Cookie.SameSite=SameSiteMode.Strict;o.Cookie.SecurePolicy=cookiePolicy;
 o.ExpireTimeSpan=TimeSpan.FromHours(8);o.SlidingExpiration=false;
 o.Events.OnRedirectToLogin=c=>{c.Response.StatusCode=401;return Task.CompletedTask;};
 o.Events.OnRedirectToAccessDenied=c=>{c.Response.StatusCode=403;return Task.CompletedTask;};
 o.Events.OnValidatePrincipal=async c=>{
  if(!Guid.TryParse(c.Principal?.FindFirstValue("sid"),out var sid)) {c.RejectPrincipal();return;}
  var user=await c.HttpContext.RequestServices.GetRequiredService<SecurityService>().ValidateSession(sid,c.HttpContext.RequestAborted);
  if(user is null) c.RejectPrincipal();
  else c.ReplacePrincipal(ApiIdentity.Principal(user,sid));
 };
});
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(o=>{
 o.RejectionStatusCode=429;
 o.AddPolicy("login",context=>RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString()??"unknown",_=>new(){PermitLimit=15,Window=TimeSpan.FromMinutes(1),QueueLimit=0}));
});
var app=builder.Build();
app.Use(async(context,next)=>{
 try {await next();}
 catch(Exception ex) when(!context.Response.HasStarted) {
  var status=ex switch {
   ValidationException or AntiforgeryValidationException or InvalidDataException or BadHttpRequestException=>400,
   AccessDeniedException=>context.Request.Path.StartsWithSegments("/api/auth/login")?401:403,
   KeyNotFoundException or FileNotFoundException=>404,
   ConflictException or ClientException=>409,
   OperationCanceledException=>499,
   _=>500
  };
  if(status>=500) app.Logger.LogError(ex,"Erro {TraceId} em {Path}",context.TraceIdentifier,context.Request.Path);
  context.Response.StatusCode=status;
  var detail=status>=500?"Não foi possível concluir. Consulte o administrador com o código da solicitação.":ex is ClientException?"Conflito de integridade no grafo. Verifique TAGs e referências.":ex.Message;
  await context.Response.WriteAsJsonAsync(new ProblemDto(detail,context.TraceIdentifier));
 }
});
if(!app.Environment.IsDevelopment()) app.UseHsts();
app.UseBlazorFrameworkFiles();app.UseStaticFiles();app.UseRouting();app.UseRateLimiter();app.UseAuthentication();app.UseAuthorization();
app.MapPortalEndpoints();
app.MapOpenApi().RequireAuthorization();
app.UseSwaggerUI(o=>{o.SwaggerEndpoint("/openapi/v1.json","Instrument Portal API v1");o.RoutePrefix="swagger";});
app.MapGet("/health/live",()=>Results.Ok(new{status="running"}));
app.MapGet("/health/ready",async(IServiceProvider services,CancellationToken ct)=>{
 var ready=storageProvider.Equals("SQLite",StringComparison.OrdinalIgnoreCase)?await services.GetRequiredService<SqlitePortalDatabase>().Healthy(ct):await services.GetRequiredService<IGraphRepository>().Healthy(ct);
 return ready?Results.Ok(new{status="ready",database=storageProvider,instanceId=builder.Configuration["Portal:InstanceId"],setupRequired=services.GetRequiredService<FirstRun>().Required}):Results.StatusCode(503);
});
app.MapFallbackToFile("index.html");
using(var scope=app.Services.CreateScope()) {
 if(storageProvider.Equals("SQLite",StringComparison.OrdinalIgnoreCase))await scope.ServiceProvider.GetRequiredService<SqlitePortalDatabase>().Initialize();
 else await scope.ServiceProvider.GetRequiredService<IGraphRepository>().Initialize();
 var security=scope.ServiceProvider.GetRequiredService<SecurityService>();
 var repository=scope.ServiceProvider.GetRequiredService<ISecurityRepository>();
 if(!await repository.Read(async tx=>(await tx.Users()).Count>0)) {
  var bootstrap=builder.Configuration["Bootstrap:Password"];
  var setupToken=builder.Configuration["Portal:SetupToken"];
  if(string.IsNullOrEmpty(bootstrap) && storageProvider.Equals("SQLite",StringComparison.OrdinalIgnoreCase) && localHttp && setupToken?.Length>=64) {
   scope.ServiceProvider.GetRequiredService<FirstRun>().Enable(setupToken);
   app.Logger.LogInformation("Primeiro acesso: crie a senha do administrador no navegador aberto pelo Portal.exe.");
  } else {
   if(string.IsNullOrEmpty(bootstrap))bootstrap=FirstRun.ReadAdminPassword();
   await security.Bootstrap(builder.Configuration["Bootstrap:Login"]??"admin",bootstrap);
  }
 }
}
app.Run();
public partial class Program { }

public static class ApiIdentity {
 public static ClaimsPrincipal Principal(CurrentUser user,Guid sessionId)=>new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier,user.Id.ToString()),new(ClaimTypes.Name,user.Login),new("displayName",user.Name),new(ClaimTypes.Role,user.Role.ToString()),new("sid",sessionId.ToString()),new("mustChange",user.MustChangePassword.ToString())],CookieAuthenticationDefaults.AuthenticationScheme));
 public static CurrentUser Actor(HttpContext context)=>new(Guid.Parse(context.User.FindFirstValue(ClaimTypes.NameIdentifier)!),context.User.Identity!.Name!,context.User.FindFirstValue("displayName")!,Enum.Parse<PortalRole>(context.User.FindFirstValue(ClaimTypes.Role)!),true,bool.Parse(context.User.FindFirstValue("mustChange")??"false"));
}
