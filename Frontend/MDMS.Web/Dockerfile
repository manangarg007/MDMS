FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Frontend/MDMS.Web/MDMS.Web.csproj Frontend/MDMS.Web/
RUN dotnet restore Frontend/MDMS.Web/MDMS.Web.csproj

COPY Frontend/MDMS.Web/ Frontend/MDMS.Web/
RUN dotnet publish Frontend/MDMS.Web/MDMS.Web.csproj -c Release --no-restore -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "MDMS.Web.dll"]
