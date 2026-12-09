FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Backend/MDMS.Domain/MDMS.Domain.csproj Backend/MDMS.Domain/
COPY Backend/MDMS.Documents/MDMS.Documents.csproj Backend/MDMS.Documents/
COPY Backend/MDMS.Application/MDMS.Application.csproj Backend/MDMS.Application/
COPY Backend/MDMS.Infrastructure/MDMS.Infrastructure.csproj Backend/MDMS.Infrastructure/
COPY Backend/MDMS.API/MDMS.API.csproj Backend/MDMS.API/
RUN dotnet restore Backend/MDMS.API/MDMS.API.csproj

COPY Backend/MDMS.Domain/ Backend/MDMS.Domain/
COPY Backend/MDMS.Documents/ Backend/MDMS.Documents/
COPY Backend/MDMS.Application/ Backend/MDMS.Application/
COPY Backend/MDMS.Infrastructure/ Backend/MDMS.Infrastructure/
COPY Backend/MDMS.API/ Backend/MDMS.API/
RUN dotnet publish Backend/MDMS.API/MDMS.API.csproj -c Release --no-restore -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "MDMS.API.dll"]
