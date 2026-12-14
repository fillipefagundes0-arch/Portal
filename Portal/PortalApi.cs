using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.EntityFrameworkCore;

namespace Portal;

public static class PortalApi {
 public static void MapPortalApi(this WebApplication app) {
  var api = app.MapGroup("/api");
  api.AddEndpointFilter(async (context, next) => {
   try {
    // Windows credentials are sent automatically by browsers. Validate every mutation.
    if (!HttpMethods.IsGet(context.HttpContext.Request.Method))
     await context.HttpContext.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context.HttpContext);
    return await next(context);
   } catch (AntiforgeryValidationException) {
    return Results.Json(new ApiError("Sessão expirada. Recarregue a página."), statusCode: 400);
   } catch (UnauthorizedAccessException ex) {
    return Results.Json(new ApiError(ex.Message), statusCode: 403);
   } catch (ValidationException ex) {
    return Results.Json(new ApiError(ex.Message), statusCode: 400);
   } catch (DbUpdateConcurrencyException) {
    return Results.Json(new ApiError("O cadastro mudou. Reabra a ficha antes de salvar."), statusCode: 409);
   } catch (InvalidDataException) {
    return Results.Json(new ApiError("Arquivo inválido ou maior que o limite de 20 MB."), statusCode: 400);
   } catch (BadHttpRequestException ex) {
    return Results.Json(new ApiError("Solicitação inválida. Verifique os dados enviados."), statusCode: ex.StatusCode);
   } catch (Exception ex) {
    context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("PortalApi").LogError(ex, "Falha na API do portal");
    return Results.Json(new ApiError("Não foi possível concluir. Contate o administrador."), statusCode: 500);
   }
  });

  api.MapGet("/session", async (PortalService service, HttpContext context, IAntiforgery antiforgery) => {
   return new PortalSession(await service.Current(), antiforgery.GetAndStoreTokens(context).RequestToken!);
  });
  api.MapGet("/instruments", (string? query, PortalService service) => service.Search(query ?? ""));
  api.MapGet("/instruments/{id:int}", async (int id, PortalService service) => {
   try { return Results.Ok(await service.Get(id)); }
   catch (InvalidOperationException) { return Results.NotFound(new ApiError("Instrumento não encontrado.")); }
  });
  api.MapPost("/instruments", (Instrument input, PortalService service) => service.Save(input));
  api.MapPost("/instruments/alarms", (Instrument input, PortalService service) => service.Save(input, true));
  api.MapGet("/users", (PortalService service) => service.Users());
  api.MapPost("/users", async (PortalUser input, PortalService service) => { await service.SaveUser(input); return true; });
  api.MapGet("/history", (PortalService service) => service.History());
  api.MapPost("/instruments/{id:int}/attachments", async (int id, HttpRequest request, PortalService service) => {
   var form = await request.ReadFormAsync();
   if (form.Files.Count != 1 || form.Files.GetFile("file") is not { } file)
    throw new ValidationException("Selecione um arquivo para anexar.");
   await service.Upload(id, new UploadedFile(file));
   return true;
  });
  // Never return the application shell for a mistyped API route.
  api.MapFallback(() => Results.NotFound(new ApiError("Recurso não encontrado.")));
 }

 sealed class UploadedFile(IFormFile file) : IBrowserFile {
  public string Name => file.FileName;
  public DateTimeOffset LastModified => DateTimeOffset.UtcNow;
  public long Size => file.Length;
  public string ContentType => file.ContentType;
  public Stream OpenReadStream(long maxAllowedSize = 512000, CancellationToken cancellationToken = default) {
   if (Size > maxAllowedSize) throw new ValidationException("O arquivo deve ter até 20 MB.");
   return file.OpenReadStream();
  }
 }
}
