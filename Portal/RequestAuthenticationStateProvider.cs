using Microsoft.AspNetCore.Components.Authorization;

namespace Portal;

// Resolve Windows/local identity from each HTTP request; no Blazor Server circuit is used.
public sealed class RequestAuthenticationStateProvider(IHttpContextAccessor accessor) : AuthenticationStateProvider {
 public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
  Task.FromResult(new AuthenticationState(accessor.HttpContext!.User));
}
