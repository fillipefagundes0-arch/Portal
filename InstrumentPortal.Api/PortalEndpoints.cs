using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using InstrumentPortal.Application;
using InstrumentPortal.Domain;
using InstrumentPortal.Infrastructure;
using InstrumentPortal.Shared;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

public static class PortalEndpoints {
 public static void MapPortalEndpoints(this WebApplication app) {
  var api=app.MapGroup("/api");
  api.AddEndpointFilter(async(context,next)=>{
   if(!HttpMethods.IsGet(context.HttpContext.Request.Method)) await context.HttpContext.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context.HttpContext);
   return await next(context);
  });
  api.MapGet("/auth/session",(HttpContext http,IAntiforgery csrf,FirstRun setup)=>new SessionDto(http.User.Identity?.IsAuthenticated==true?ApiIdentity.Actor(http):null,csrf.GetAndStoreTokens(http).RequestToken!,setup.Required));
  api.MapPost("/auth/setup",async(FirstRunRequest request,FirstRun setup,SecurityService security,HttpContext http)=>{
   if(!setup.Accepts(http,request.Token))return Results.StatusCode(403);
   if(string.IsNullOrEmpty(request.Password))throw new ValidationException("Informe a senha do administrador.");
   if(request.Password!=request.Confirmation)throw new ValidationException("As senhas não coincidem.");
   if(!await security.Bootstrap("admin",request.Password,http.RequestAborted))return Results.Conflict(new ProblemDto("O administrador já foi criado. Entre com a conta existente."));
   setup.Complete();return Results.Ok(true);
  }).RequireRateLimiting("login");
  api.MapPost("/auth/login",async(LoginRequest request,SecurityService security,HttpContext http)=>{
   var (user,session)=await security.Login(request,http.RequestAborted);
   await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,ApiIdentity.Principal(user,session.Id),new AuthenticationProperties{IsPersistent=false,ExpiresUtc=session.ExpiresAt});return user;
  }).RequireRateLimiting("login");
  api.MapPost("/auth/reset",async(PasswordResetRequest request,SecurityService security,HttpContext http)=>{await security.ResetPassword(request,http.RequestAborted);return true;}).RequireRateLimiting("login");
  var secure=api.MapGroup("").RequireAuthorization();
  secure.AddEndpointFilter(async(context,next)=>{
   if(context.HttpContext.User.FindFirstValue("mustChange")=="True" && !context.HttpContext.Request.Path.StartsWithSegments("/api/auth")) throw new AccessDeniedException("Altere a senha inicial antes de utilizar o portal.");
   return await next(context);
  });
  secure.MapPost("/auth/logout",async(SecurityService security,HttpContext http)=>{await security.Logout(Guid.Parse(http.User.FindFirstValue("sid")!),ApiIdentity.Actor(http),http.RequestAborted);await http.SignOutAsync();return true;});
  secure.MapPost("/auth/password",async(PasswordChangeRequest request,SecurityService security,HttpContext http)=>{await security.ChangePassword(request,ApiIdentity.Actor(http),http.RequestAborted);await http.SignOutAsync();return true;});
  secure.MapPost("/users/update",(UserUpdate request,SecurityService security,HttpContext http)=>security.UpdateUser(request,ApiIdentity.Actor(http),http.RequestAborted));
  secure.MapPost("/users/{id:guid}/delete",(Guid id,SecurityService security,HttpContext http)=>security.DeleteUser(id,ApiIdentity.Actor(http),http.RequestAborted));
  secure.MapGet("/users",(SecurityService security,HttpContext http)=>security.Users(ApiIdentity.Actor(http),http.RequestAborted));
  secure.MapPost("/users",(UserCreate request,SecurityService security,HttpContext http)=>security.CreateUser(request,ApiIdentity.Actor(http),http.RequestAborted));
  secure.MapGet("/action-catalog",(SimplePortalService portal,CancellationToken ct)=>portal.ActionCatalog(ct));
  secure.MapPost("/action-catalog",(ActionOption option,SimplePortalService portal,HttpContext http)=>portal.AddActionOption(option,ApiIdentity.Actor(http),http.RequestAborted));
  secure.MapGet("/equipment",(SimplePortalService portal,CancellationToken ct)=>portal.Equipment(ct));
  secure.MapPost("/equipment",(PortalEquipment equipment,SimplePortalService portal,HttpContext http)=>portal.SaveEquipment(equipment,ApiIdentity.Actor(http),http.RequestAborted));
  secure.MapGet("/units",(SimplePortalService portal,CancellationToken ct)=>portal.Units(ct));
  secure.MapPost("/units",(PortalUnit unit,SimplePortalService portal,HttpContext http)=>portal.SaveUnit(unit,ApiIdentity.Actor(http),http.RequestAborted));
  secure.MapGet("/records",(string? query,int? page,SimplePortalService portal,CancellationToken ct)=>portal.Search(query,page??1,ct));
  secure.MapGet("/records/{id:guid}",(Guid id,SimplePortalService portal,CancellationToken ct)=>portal.Get(id,ct));
  secure.MapPost("/records",async(PortalRecord record,SimplePortalService portal,RegistrationFiles files,HttpContext http)=>{await files.Validate(record,http.RequestAborted);return await portal.Save(record,ApiIdentity.Actor(http),http.RequestAborted);});
  secure.MapPost("/registration-files",async(HttpContext http,RegistrationFiles files)=>{
   var form=await http.Request.ReadFormAsync(http.RequestAborted);var file=form.Files.GetFile("file")??throw new ValidationException("Selecione um arquivo.");
   await using var stream=file.OpenReadStream();return await files.Upload(file.FileName,form["photo"]=="true",stream,ApiIdentity.Actor(http),http.RequestAborted);
  });
  secure.MapGet("/registration-files/{key}",async(string key,bool? preview,RegistrationFiles files,HttpContext http)=>{var opened=await files.Open(key,http.RequestAborted);http.Response.Headers["X-Content-Type-Options"]="nosniff";if(preview==true&&(opened.File.ContentType.StartsWith("image/")||opened.File.ContentType=="application/pdf"||opened.File.ContentType=="text/plain")){http.Response.Headers["Content-Security-Policy"]="sandbox; default-src 'none'";return Results.File(opened.Stream,opened.File.ContentType);}return Results.File(opened.Stream,opened.File.ContentType,opened.File.Name);});
  secure.MapGet("/matrix",(string? unit,string? equipment,string? tag,string? cause,string? effect,bool? relatedCauses,bool? relatedEffects,bool? relatedCells,SimplePortalService portal,CancellationToken ct)=>portal.Matrix(new(unit??"",equipment??"",tag??"",cause??"",effect??"",relatedCauses??false,relatedEffects??false,relatedCells??false),ct));
  api.MapFallback(()=>Results.NotFound(new ProblemDto("Recurso não encontrado.")));
 }
}
