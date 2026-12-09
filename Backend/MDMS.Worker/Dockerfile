FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Backend/MDMS.Domain/MDMS.Domain.csproj Backend/MDMS.Domain/
COPY Backend/MDMS.Application/MDMS.Application.csproj Backend/MDMS.Application/
COPY Backend/MDMS.Infrastructure/MDMS.Infrastructure.csproj Backend/MDMS.Infrastructure/
COPY Backend/MDMS.Worker/MDMS.Worker.csproj Backend/MDMS.Worker/
RUN dotnet restore Backend/MDMS.Worker/MDMS.Worker.csproj

COPY Backend/MDMS.Domain/ Backend/MDMS.Domain/
COPY Backend/MDMS.Application/ Backend/MDMS.Application/
COPY Backend/MDMS.Infrastructure/ Backend/MDMS.Infrastructure/
COPY Backend/MDMS.Worker/ Backend/MDMS.Worker/
RUN dotnet publish Backend/MDMS.Worker/MDMS.Worker.csproj -c Release --no-restore -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
USER $APP_UID
ENTRYPOINT ["dotnet", "MDMS.Worker.dll"]
