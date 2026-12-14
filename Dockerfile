FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props Portal.slnx ./
COPY InstrumentPortal.Shared/ InstrumentPortal.Shared/
COPY InstrumentPortal.Domain/ InstrumentPortal.Domain/
COPY InstrumentPortal.Application/ InstrumentPortal.Application/
COPY InstrumentPortal.Infrastructure/ InstrumentPortal.Infrastructure/
COPY InstrumentPortal.Client/ InstrumentPortal.Client/
COPY InstrumentPortal.Api/ InstrumentPortal.Api/
RUN dotnet publish InstrumentPortal.Api -c Release -o /out
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
ENV ASPNETCORE_HTTP_PORTS=8080 DataPath=/data
RUN mkdir -p /data && chown $APP_UID:$APP_UID /data
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "InstrumentPortal.Api.dll"]
