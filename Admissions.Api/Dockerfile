FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY Admissions.sln ./
COPY Admissions.Domain/Admissions.Domain.csproj Admissions.Domain/
COPY Admissions.Application/Admissions.Application.csproj Admissions.Application/
COPY Admissions.Infrastructure/Admissions.Infrastructure.csproj Admissions.Infrastructure/
COPY Admissions.Api/Admissions.Api.csproj Admissions.Api/
RUN dotnet restore Admissions.Api/Admissions.Api.csproj
COPY . .
RUN dotnet publish Admissions.Api/Admissions.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
RUN apt-get update && apt-get install -y --no-install-recommends tesseract-ocr tesseract-ocr-rus tesseract-ocr-eng && rm -rf /var/lib/apt/lists/*
COPY --from=build /app/publish .
RUN mkdir -p /app/uploads
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "Admissions.Api.dll"]
