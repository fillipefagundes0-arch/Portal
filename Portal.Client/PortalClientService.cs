using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Components.Forms;

namespace Portal.Client;

public sealed class PortalClientService(HttpClient http) {
 string? requestToken;

 public async Task<PortalUser?> Current() {
  var session = await Read<PortalSession>(await http.GetAsync("api/session"));
  requestToken = session.RequestToken;
  return session.User;
 }
 public async Task<List<Instrument>> Search(string query) => await Read<List<Instrument>>(await http.GetAsync($"api/instruments?query={Uri.EscapeDataString(query)}"));
 public async Task<Instrument> Get(int id) => await Read<Instrument>(await http.GetAsync($"api/instruments/{id}"));
 public async Task<int> Save(Instrument item, bool alarmOnly = false) => await Write<int>(alarmOnly ? "api/instruments/alarms" : "api/instruments", JsonContent.Create(item));
 public async Task<List<PortalUser>> Users() => await Read<List<PortalUser>>(await http.GetAsync("api/users"));
 public async Task SaveUser(PortalUser user) => await Write<bool>("api/users", JsonContent.Create(user));
 public async Task<List<AuditEntry>> History() => await Read<List<AuditEntry>>(await http.GetAsync("api/history"));

 public async Task Upload(int id, IBrowserFile file) {
  if (file.Size > 20 * 1024 * 1024) throw new ValidationException("O arquivo deve ter até 20 MB.");
  await using var stream = file.OpenReadStream(20 * 1024 * 1024);
  using var form = new MultipartFormDataContent();
  form.Add(new StreamContent(stream), "file", file.Name);
  await Write<bool>($"api/instruments/{id}/attachments", form);
 }

 async Task<T> Write<T>(string path, HttpContent content) {
  if (requestToken is null) await Current();
  using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = content };
  request.Headers.Add("X-CSRF-TOKEN", requestToken);
  return await Read<T>(await http.SendAsync(request));
 }

 static async Task<T> Read<T>(HttpResponseMessage response) {
  using (response) {
   if (!response.IsSuccessStatusCode) {
    var message = "Não foi possível concluir a operação. Tente novamente.";
    try { message = (await response.Content.ReadFromJsonAsync<ApiError>())?.Detail ?? message; } catch (System.Text.Json.JsonException) { }
    if (response.StatusCode == HttpStatusCode.Forbidden) throw new UnauthorizedAccessException(message);
    throw new ValidationException(message);
   }
   return (await response.Content.ReadFromJsonAsync<T>())!;
  }
 }
}
