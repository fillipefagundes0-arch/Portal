namespace Portal;

public record PortalSession(PortalUser? User, string RequestToken);
public record ApiError(string Detail);
